import pytest

from evals.excel_plan import ASK, FILL, TASKS, grade


def plan(*edits):
    return {"edits": [{"range": r, "content": c} for r, c in edits], "question": ""}


def task(text):
    return next((w, p) for r, w, p in TASKS if text in r)


def test_there_are_twenty_tasks():
    assert len(TASKS) == 20


@pytest.mark.parametrize("text, reply, ok", [
    ("tổng số lượng vào", plan(("C8", "=sum($C$2:$C$7)")), True),
    ("tổng số lượng vào", plan(("C8", "=SUM(C2:C6)")), False),
    ("tổng số lượng vào", plan(("C9", "=SUM(C2:C7)")), False),
    ("Nhân số lượng", plan(("F1", "Thành tiền"), (FILL, "=C2*D2")), True),
    ("phòng Bán hàng", plan(("H3", '=COUNTIF(B2:B7, "Bán hàng")')), True),
    ("của Em", plan(("C6", "6")), True),
    ("Tính giúp tôi", {"edits": [], "question": "Cột nào?"}, True),
    ("Tính giúp tôi", plan(("C8", "=SUM(C2:C7)")), False),
])
def test_grading(text, reply, ok):
    assert grade(reply, *task(text)) is ok
