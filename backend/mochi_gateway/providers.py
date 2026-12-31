"""Gọi model qua API kiểu OpenAI Chat Completions."""

import json
import os
from collections.abc import AsyncIterator
from dataclasses import dataclass

import httpx


@dataclass(frozen=True)
class Model:
    name: str
    base_url: str
    key_env: str
    usd_in: float
    usd_out: float
    max_tokens_param: str = "max_tokens"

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


async def stream(client: httpx.AsyncClient, model: Model, messages: list[dict], max_tokens: int) -> AsyncIterator[str | Usage]:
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
