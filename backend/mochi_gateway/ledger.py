"""Sổ chi phí. Chỉ lưu số token và số tiền, không lưu nội dung hội thoại."""

import sqlite3
import threading
from datetime import datetime, timedelta, timezone

VIETNAM = timezone(timedelta(hours=7))


class QuotaExceeded(Exception):
    pass


class Ledger:
    def __init__(self, path: str, user_limit: float, total_limit: float):
        self.user_limit = user_limit
        self.total_limit = total_limit
        self._lock = threading.Lock()
        self._db = sqlite3.connect(path, check_same_thread=False, isolation_level=None)
        self._db.execute(
            """CREATE TABLE IF NOT EXISTS calls (
                 id INTEGER PRIMARY KEY, user TEXT NOT NULL, month TEXT NOT NULL, created TEXT NOT NULL,
                 vnd REAL NOT NULL, status TEXT NOT NULL,
                 model TEXT, tokens_in INTEGER, tokens_out INTEGER)"""
        )
        self._db.execute("CREATE INDEX IF NOT EXISTS calls_month ON calls (month, user)")

    def _spent(self, user: str | None = None) -> float:
        month = datetime.now(VIETNAM).strftime("%Y-%m")
        query, args = "SELECT COALESCE(SUM(vnd), 0) FROM calls WHERE month = ?", [month]
        if user is not None:
            query, args = query + " AND user = ?", [month, user]
        return self._db.execute(query, args).fetchone()[0]

    def remaining(self, user: str) -> float:
        with self._lock:
            return max(0.0, self.user_limit - self._spent(user))

    def reserve(self, user: str, vnd: float) -> int:
        """Giữ trước chi phí tối đa, nên nhiều yêu cầu cùng lúc cũng không thể vượt hạn mức."""
        now = datetime.now(VIETNAM)
        with self._lock:
            self._db.execute("BEGIN IMMEDIATE")
            try:
                if self._spent(user) + vnd > self.user_limit or self._spent() + vnd > self.total_limit:
                    raise QuotaExceeded
                row = self._db.execute(
                    "INSERT INTO calls (user, month, created, vnd, status) VALUES (?, ?, ?, ?, 'reserved')",
                    (user, now.strftime("%Y-%m"), now.isoformat(timespec="seconds"), vnd),
                ).lastrowid
                self._db.execute("COMMIT")
                return row
            except BaseException:
                self._db.execute("ROLLBACK")
                raise

    def settle(self, row: int, vnd: float, status: str, model: str | None, tokens_in: int, tokens_out: int) -> None:
        with self._lock:
            self._db.execute(
                "UPDATE calls SET vnd = ?, status = ?, model = ?, tokens_in = ?, tokens_out = ? WHERE id = ?",
                (vnd, status, model, tokens_in, tokens_out, row),
            )
