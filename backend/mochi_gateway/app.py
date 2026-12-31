"""Mochi AI Gateway: giữ API key, chọn model, đo chi phí và chặn khi hết hạn mức."""

import hmac
import json
import logging
import os
from contextlib import asynccontextmanager
from pathlib import Path
from typing import Literal

import anthropic
import httpx
from fastapi import Depends, FastAPI, HTTPException, Request
from fastapi.responses import StreamingResponse
from pydantic import BaseModel, Field

from .ledger import Ledger, QuotaExceeded
from .providers import Clients, Model, ProviderError, Usage, stream

log = logging.getLogger("mochi")

MAX_OUTPUT_TOKENS = 1500  # gồm cả phần model suy nghĩ
MAX_ATTEMPTS = 3
TYPICAL_IN, TYPICAL_OUT = 800, 500  # một câu hỏi thường, dùng để xếp model theo giá
MAX_TOTAL_CHARS = 12_000
MIN_TOKEN_LENGTH = 24

SYSTEM_PROMPT = """Bạn là Mochi, trợ lý máy tính cho người Việt chưa quen dùng AI.
- Trả lời bằng tiếng Việt đơn giản, ngắn gọn, thân thiện. Giải thích từ chuyên môn nếu buộc phải dùng.
- Khi hướng dẫn thao tác, chia thành các bước đánh số, mỗi bước một việc.
- Viết chữ thường, không dùng Markdown.
- Bạn không nhìn thấy màn hình và không thao tác được trên máy. Đừng nói như thể bạn đã làm việc đó.
- Không chắc thì nói là không chắc. Với sức khỏe, pháp luật, tiền bạc, nhắc người dùng kiểm tra lại với người có chuyên môn.
- Không hỏi mật khẩu, mã OTP, số thẻ. Nếu người dùng gửi, khuyên họ đừng chia sẻ."""


class Message(BaseModel):
    role: Literal["user", "assistant"]
    content: str = Field(min_length=1, max_length=8000)


class ChatRequest(BaseModel):
    messages: list[Message] = Field(min_length=1, max_length=20)


def load_models(path: Path) -> list[Model]:
    models = [Model(**m) for m in json.loads(path.read_text("utf-8"))["models"]]
    return [m for m in models if os.environ.get(m.key_env)]


def load_tokens(value: str) -> dict[str, str]:
    """MOCHI_TOKENS có dạng: an=<mã>,binh=<mã>"""
    tokens = dict(pair.strip().split("=", 1) for pair in value.split(",") if pair.strip())
    if any(len(t) < MIN_TOKEN_LENGTH for t in tokens.values()):
        raise RuntimeError(f"Mỗi mã truy cập phải dài ít nhất {MIN_TOKEN_LENGTH} ký tự")
    return tokens


def create_app(models: list[Model], tokens: dict[str, str], ledger: Ledger, vnd_per_usd: float,
               transport: httpx.AsyncBaseTransport | None = None,
               claude: anthropic.AsyncAnthropic | None = None) -> FastAPI:
    # Rẻ nhất trước. Giới hạn số lần thử để một câu hỏi không tốn quá nhiều.
    models = sorted(models, key=lambda m: m.usd(TYPICAL_IN, TYPICAL_OUT))[:MAX_ATTEMPTS]

    @asynccontextmanager
    async def lifespan(app: FastAPI):
        async with httpx.AsyncClient(transport=transport, timeout=httpx.Timeout(30, connect=5)) as client:
            app.state.clients = Clients(client, claude)
            yield

    app = FastAPI(title="Mochi Gateway", lifespan=lifespan, docs_url=None, redoc_url=None, openapi_url=None)

    def current_user(request: Request) -> str:
        given = request.headers.get("authorization", "").removeprefix("Bearer ").encode()
        found = None
        for user, token in tokens.items():
            if hmac.compare_digest(given, token.encode()):
                found = user
        if found is None:
            raise HTTPException(401, "Mã truy cập không đúng.")
        return found

    @app.get("/healthz")
    def health():
        return {"ok": True, "models": [m.name for m in models]}

    @app.get("/v1/usage")
    def usage(user: str = Depends(current_user)):
        return {"limit_vnd": ledger.user_limit, "remaining_vnd": round(ledger.remaining(user), 1)}

    @app.post("/v1/chat")
    async def chat(body: ChatRequest, request: Request, user: str = Depends(current_user)):
        if body.messages[-1].role != "user":
            raise HTTPException(422, "Tin nhắn cuối phải là của người dùng.")
        if sum(len(m.content) for m in body.messages) > MAX_TOTAL_CHARS:
            raise HTTPException(413, "Hội thoại quá dài. Bạn hãy bắt đầu hội thoại mới.")
        if not models:
            raise HTTPException(503, "Máy chủ chưa được cấu hình AI.")

        messages = [{"role": "system", "content": SYSTEM_PROMPT}] + [m.model_dump() for m in body.messages]
        # Mỗi token ít nhất 1 byte, nên số byte là chặn trên của số token đầu vào.
        most_in = sum(len(m["content"].encode()) + 16 for m in messages)
        worst = {m.name: m.usd(most_in, MAX_OUTPUT_TOKENS) * vnd_per_usd for m in models}
        try:
            row = ledger.reserve(user, sum(worst.values()))
        except QuotaExceeded:
            raise HTTPException(402, "Bạn đã dùng hết hạn mức AI tháng này. Các bài học có sẵn vẫn miễn phí.") from None

        async def events():
            cost, status, used, tokens_seen = 0.0, "failed", None, Usage(0, 0)
            pending = 0.0  # chi phí tối đa của lần gọi đang dở, tính nếu bị ngắt giữa chừng
            try:
                for model in models:
                    started, real = False, None
                    used, pending = model.name, worst[model.name]
                    try:
                        async for part in stream(request.app.state.clients, model, messages, MAX_OUTPUT_TOKENS):
                            if isinstance(part, Usage):
                                real = part
                            else:
                                started = True
                                yield sse("delta", text=part)
                    except ProviderError as error:
                        log.warning("model=%s error=%s", model.name, error)
                        if real:
                            tokens_seen = real
                            cost += model.usd(real.tokens_in, real.tokens_out) * vnd_per_usd
                        elif error.may_be_billed:
                            cost += worst[model.name]
                        pending = 0
                        if started:
                            break  # đã hiện một phần câu trả lời, đổi model sẽ ghép hai câu khác nhau
                        continue
                    if real:
                        tokens_seen = real
                        cost += model.usd(real.tokens_in, real.tokens_out) * vnd_per_usd
                    else:
                        cost += worst[model.name]
                    pending = 0
                    if not started:
                        continue
                    status = "ok"
                    break
            finally:
                # Chạy cả khi người dùng bấm Dừng.
                ledger.settle(row, cost + pending, "stopped" if pending else status, used, tokens_seen.tokens_in, tokens_seen.tokens_out)
            if status == "ok":
                yield sse("done", cost_vnd=round(cost, 1), remaining_vnd=round(ledger.remaining(user), 1))
            else:
                yield sse("error", text="AI đang bận hoặc gặp lỗi. Bạn thử lại sau ít phút nhé.")

        return StreamingResponse(events(), media_type="text/event-stream", headers={"Cache-Control": "no-store"})

    return app


def sse(kind: str, **data) -> str:
    return f"data: {json.dumps({'type': kind, **data}, ensure_ascii=False)}\n\n"


def from_env() -> FastAPI:
    env = os.environ
    models = load_models(Path(env.get("MOCHI_MODELS", Path(__file__).parent.parent / "models.json")))
    for m in models:
        if not m.checked:
            log.warning("%s: tên và giá chưa được đối chiếu với trang chính thức", m.name)
    claude_key = next((env[m.key_env] for m in models if m.provider == "anthropic"), None)
    return create_app(
        models=models,
        # Không tự thử lại: Gateway đã có model dự phòng, và thử lại có thể bị tính tiền hai lần.
        claude=claude_key and anthropic.AsyncAnthropic(api_key=claude_key, max_retries=0, timeout=30),
        tokens=load_tokens(env["MOCHI_TOKENS"]),
        ledger=Ledger(env.get("MOCHI_DB", "mochi.db"),
                      user_limit=float(env.get("MOCHI_USER_VND", 8_000)),
                      total_limit=float(env.get("MOCHI_TOTAL_VND", 200_000))),
        vnd_per_usd=float(env.get("MOCHI_VND_PER_USD", 27_000)),
    )
