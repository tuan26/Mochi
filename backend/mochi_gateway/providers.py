"""Gọi các nhà cung cấp: Claude qua SDK chính thức, các hãng khác qua API kiểu OpenAI."""

import json
import os
from collections.abc import AsyncIterator
from dataclasses import dataclass

import anthropic
import httpx


@dataclass(frozen=True)
class Model:
    provider: str  # "openai" (mọi API kiểu OpenAI) hoặc "anthropic"
    name: str
    key_env: str
    usd_in: float
    usd_out: float
    base_url: str = ""
    max_tokens_param: str = "max_tokens"
    checked: bool = False

    def usd(self, tokens_in: int, tokens_out: int) -> float:
        return (tokens_in * self.usd_in + tokens_out * self.usd_out) / 1_000_000


@dataclass(frozen=True)
class Usage:
    tokens_in: int
    tokens_out: int


class ProviderError(Exception):
    def __init__(self, reason: str, may_be_billed: bool):
        super().__init__(reason)
        self.may_be_billed = may_be_billed


@dataclass(frozen=True)
class Clients:
    http: httpx.AsyncClient
    claude: anthropic.AsyncAnthropic | None


def stream(clients: Clients, model: Model, messages: list[dict], max_tokens: int) -> AsyncIterator[str | Usage]:
    if model.provider == "anthropic":
        return _claude(clients.claude, model, messages, max_tokens)
    return _openai_style(clients.http, model, messages, max_tokens)


async def _claude(client: anthropic.AsyncAnthropic, model: Model, messages: list[dict], max_tokens: int) -> AsyncIterator[str | Usage]:
    system, *turns = messages
    try:
        async with client.messages.stream(
            model=model.name, max_tokens=max_tokens, system=system["content"], messages=turns,
            output_config={"effort": "low"},  # hỏi đáp ngắn: suy nghĩ ít để nhanh và rẻ
        ) as response:
            async for text in response.text_stream:
                yield text
            final = await response.get_final_message()
        yield Usage(final.usage.input_tokens, final.usage.output_tokens)
        if final.stop_reason == "refusal":
            raise ProviderError("refusal", may_be_billed=True)
    except anthropic.APIStatusError as error:
        # Lỗi báo giữa luồng có mã 200: model có thể đã chạy một phần.
        raise ProviderError(f"HTTP {error.status_code}", may_be_billed=error.status_code == 200) from error
    except anthropic.APIError as error:
        raise ProviderError(type(error).__name__, may_be_billed=True) from error


async def _openai_style(client: httpx.AsyncClient, model: Model, messages: list[dict], max_tokens: int) -> AsyncIterator[str | Usage]:
    body = {
        "model": model.name, "messages": messages, "stream": True,
        "stream_options": {"include_usage": True}, model.max_tokens_param: max_tokens,
    }
    headers = {"Authorization": f"Bearer {os.environ[model.key_env]}"}
    try:
        async with client.stream("POST", f"{model.base_url}/chat/completions", json=body, headers=headers) as response:
            if response.status_code != 200:
                raise ProviderError(f"HTTP {response.status_code}", may_be_billed=False)
            done = False
            async for line in response.aiter_lines():
                if not line.startswith("data:"):
                    continue
                data = line[5:].strip()
                if data == "[DONE]":
                    done = True
                    break
                chunk = json.loads(data)
                if choices := chunk.get("choices"):
                    if text := (choices[0].get("delta") or {}).get("content"):
                        yield text
                if usage := chunk.get("usage"):
                    yield Usage(usage["prompt_tokens"], usage["completion_tokens"])
            if not done:
                raise ProviderError("stream ended early", may_be_billed=True)
    except (httpx.ConnectError, httpx.ConnectTimeout) as error:
        raise ProviderError(type(error).__name__, may_be_billed=False) from error
    except (httpx.HTTPError, ValueError, KeyError) as error:
        raise ProviderError(type(error).__name__, may_be_billed=True) from error
