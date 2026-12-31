import json
import sqlite3

import httpx
import pytest
from fastapi.testclient import TestClient

from mochi_gateway.app import create_app, load_tokens
from mochi_gateway.ledger import Ledger, QuotaExceeded
from mochi_gateway.providers import Model

TOKEN = "t" * 24
AUTH = {"Authorization": f"Bearer {TOKEN}"}
MAIN = Model("main", "https://main.test", "MAIN_KEY", 1, 2)
SPARE = Model("spare", "https://spare.test", "SPARE_KEY", 1, 2)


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
        app = create_app([MAIN, SPARE], {"an": TOKEN}, ledger, 25_000, httpx.MockTransport(handle))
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
    assert ledger.remaining("an") == 9995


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
