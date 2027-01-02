import json
import sqlite3
from pathlib import Path

import anthropic
import httpx
import httpx2
import pytest
from fastapi.testclient import TestClient

from kemigo_gateway.app import create_app, load_models, load_tokens
from kemigo_gateway.ledger import Ledger, QuotaExceeded
from kemigo_gateway.providers import Model

TOKEN = "t" * 24
AUTH = {"Authorization": f"Bearer {TOKEN}"}
MAIN = Model("openai", "main", "MAIN_KEY", 1, 2, "https://main.test")
SPARE = Model("openai", "spare", "SPARE_KEY", 1, 3, "https://spare.test")


def reply(*texts, usage=True, done=True):
    lines = [{"choices": [{"delta": {"content": t}}]} for t in texts]
    if usage:
        lines.append({"choices": [], "usage": {"prompt_tokens": 100, "completion_tokens": 50}})
    body = "".join(f"data: {json.dumps(x)}\n\n" for x in lines) + ("data: [DONE]\n\n" if done else "")
    return httpx.Response(200, text=body)


def refuse(_):
    raise httpx.ConnectError("down")


@pytest.fixture
def run(tmp_path, monkeypatch):
    monkeypatch.setenv("MAIN_KEY", "secret-main")
    monkeypatch.setenv("SPARE_KEY", "secret-spare")

    def start(handlers, limit=10_000, total=100_000, content="Xin chào"):
        calls = []

        def handle(request):
            calls.append(request)
            return handlers[request.url.host](request)

        ledger = Ledger(str(tmp_path / "db"), limit, total)
        app = create_app([SPARE, MAIN], {"an": TOKEN}, ledger, 25_000, httpx.MockTransport(handle))
        with TestClient(app) as client:
            response = client.post("/v1/chat", headers=AUTH, json={"messages": [{"role": "user", "content": content}]})
        events = [json.loads(x[6:]) for x in response.text.split("\n\n") if x.startswith("data: ")]
        return response, events, ledger, calls

    return start


def test_streams_and_charges_real_usage(run):
    response, events, ledger, calls = run({"main.test": lambda _: reply("Chào ", "bạn")})
    assert "".join(e["text"] for e in events if e["type"] == "delta") == "Chào bạn"
    # (100*1 + 50*2) / 1e6 USD * 25.000
    assert events[-1] == {"type": "done", "cost_vnd": 5.0, "remaining_vnd": 9995.0}
    assert len(calls) == 1 and "secret" not in response.text


@pytest.mark.parametrize("broken", [lambda _: httpx.Response(500), refuse])
def test_falls_back_without_charging_for_refusals(run, broken):
    _, events, ledger, calls = run({"main.test": broken, "spare.test": lambda _: reply("ok")})
    assert [e["type"] for e in events] == ["delta", "done"]
    assert ledger.remaining("an") == 9993.75  # (100*1 + 50*3) / 1e6 * 25.000


def test_does_not_mix_two_models_after_text_was_shown(run):
    _, events, ledger, calls = run({"main.test": lambda _: reply("nửa câu", usage=False, done=False)})
    assert [e["type"] for e in events] == ["delta", "error"]
    assert len(calls) == 1
    assert ledger.remaining("an") < 9995  # không rõ đã tốn bao nhiêu nên tính mức tối đa


def test_all_models_down(run):
    _, events, ledger, _ = run({"main.test": refuse, "spare.test": refuse})
    assert [e["type"] for e in events] == ["error"]
    assert ledger.remaining("an") == 10_000


@pytest.mark.parametrize("limits", [{"limit": 50}, {"total": 50}])
def test_no_provider_call_when_over_quota(run, limits):
    response, _, _, calls = run({}, **limits)
    assert response.status_code == 402 and calls == []


def test_rejects_long_or_unauthenticated_requests(run, tmp_path):
    assert run({}, content="a" * 8001)[0].status_code == 422
    app = create_app([MAIN], {"an": TOKEN}, Ledger(str(tmp_path / "x"), 1, 1), 1)
    with TestClient(app) as client:
        for headers in ({}, {"Authorization": "Bearer "}, {"Authorization": "Bearer sai"}):
            assert client.get("/v1/usage", headers=headers).status_code == 401
            assert client.post("/v1/chat", headers=headers, json={"messages": [{"role": "user", "content": "a"}]}).status_code == 401


def test_reservations_hold_the_limit(tmp_path):
    ledger = Ledger(str(tmp_path / "db"), 100, 1000)
    row = ledger.reserve("an", 60)
    with pytest.raises(QuotaExceeded):
        ledger.reserve("an", 60)
    ledger.settle(row, 10, "ok", "m", 1, 1)
    ledger.reserve("an", 60)


def test_ledger_never_stores_the_conversation(run, tmp_path):
    run({"main.test": lambda _: reply("trả lời riêng tư")}, content="nội dung riêng tư")
    rows = sqlite3.connect(tmp_path / "db").execute("SELECT * FROM calls").fetchall()
    assert len(rows) == 1 and "riêng tư" not in str(rows)


def test_short_tokens_are_refused():
    with pytest.raises(RuntimeError):
        load_tokens("an=ngan")


def ask_claude(tmp_path, body, status=200):
    sent = []

    def handle(request):
        sent.append(json.loads(request.content))
        return httpx2.Response(status, text=body, headers={"content-type": "text/event-stream" if status == 200 else "application/json"})

    claude = anthropic.AsyncAnthropic(api_key="k", max_retries=0, http_client=anthropic.DefaultAsyncHttpxClient(transport=httpx2.MockTransport(handle)))
    ledger = Ledger(str(tmp_path / "db"), 10_000, 10_000)
    model = Model("anthropic", "claude-haiku-5-5", "K", 1, 2)
    with TestClient(create_app([model], {"an": TOKEN}, ledger, 25_000, claude=claude)) as client:
        text = client.post("/v1/chat", headers=AUTH, json={"messages": [{"role": "user", "content": "hi"}]}).text
    return [json.loads(x[6:]) for x in text.split("\n\n") if x], ledger, sent


def claude_stream(text, stop):
    events = [{"type": "message_start", "message": {"id": "m", "type": "message", "role": "assistant", "model": "claude-haiku-5-5",
               "content": [], "stop_reason": None, "stop_sequence": None, "usage": {"input_tokens": 100, "output_tokens": 1}}}]
    if text:
        events += [{"type": "content_block_start", "index": 0, "content_block": {"type": "text", "text": ""}},
                   {"type": "content_block_delta", "index": 0, "delta": {"type": "text_delta", "text": text}},
                   {"type": "content_block_stop", "index": 0}]
    events += [{"type": "message_delta", "delta": {"stop_reason": stop, "stop_sequence": None}, "usage": {"output_tokens": 50}},
               {"type": "message_stop"}]
    return "".join(f"event: {e['type']}\ndata: {json.dumps(e)}\n\n" for e in events)


def test_claude_streams_and_charges(tmp_path):
    events, _, sent = ask_claude(tmp_path, claude_stream("Chào bạn", "end_turn"))
    assert events == [{"type": "delta", "text": "Chào bạn"}, {"type": "done", "cost_vnd": 5.0, "remaining_vnd": 9995.0}]
    assert "Kemigo" in sent[0]["system"] and [m["role"] for m in sent[0]["messages"]] == ["user"]


def test_claude_refusal_and_http_errors(tmp_path):
    events, ledger, _ = ask_claude(tmp_path, claude_stream("", "refusal"))
    assert events[-1]["type"] == "error" and ledger.remaining("an") == 9995
    events, ledger, _ = ask_claude(tmp_path, '{"type":"error","error":{"type":"overloaded_error","message":"x"}}', 529)
    assert events[-1]["type"] == "error" and ledger.remaining("an") == 9995  # không tính thêm


def test_model_file_loads_only_models_with_keys(monkeypatch):
    for name in ("DEEPSEEK", "OPENAI", "GEMINI", "DASHSCOPE", "ANTHROPIC"):
        monkeypatch.delenv(f"{name}_API_KEY", raising=False)
    path = Path(__file__).parent.parent / "models.json"
    assert load_models(path) == []
    monkeypatch.setenv("DEEPSEEK_API_KEY", "x")
    monkeypatch.setenv("ANTHROPIC_API_KEY", "x")
    assert {m.name for m in load_models(path)} == {"deepseek-flash", "claude-haiku-5-5"}


@pytest.mark.parametrize("answer, status, expected", [
    ('{"summary":"Nhân","edits":[{"range":"D2","content":"=B2*C2"}]}', 200, "D2"),
    ('```json\n{"question":"Cột nào?"}\n```', 200, "Cột nào?"),
    ("Tôi không biết", 502, "nói rõ hơn"),
    ('{"edits":[]}', 502, "nói rõ hơn"),
    ('{"edits":[{"range":5}]}', 502, "nói rõ hơn"),
])
def test_excel_plan(tmp_path, monkeypatch, answer, status, expected):
    monkeypatch.setenv("MAIN_KEY", "k")
    sent = []

    def handle(request):
        sent.append(json.loads(request.content))
        return reply(answer[:9], answer[9:])

    ledger = Ledger(str(tmp_path / "db"), 10_000, 10_000)
    with TestClient(create_app([MAIN], {"an": TOKEN}, ledger, 25_000, httpx.MockTransport(handle))) as client:
        body = {"request": "nhân B với C", "sheet": "B2: 1 | C2: 2"}
        assert client.post("/v1/excel-plan", json=body).status_code == 401
        response = client.post("/v1/excel-plan", headers=AUTH, json=body)
    assert response.status_code == status and expected in response.text
    assert "B2: 1" in sent[0]["messages"][1]["content"] and "JSON" in sent[0]["messages"][0]["content"]
    assert ledger.remaining("an") == 9995
