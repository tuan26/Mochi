"""Chấm khả năng lập đề xuất sửa Excel của AI qua Gateway đang chạy. Mốc đạt: 18/20.

Tốn tiền AI thật và trừ vào hạn mức của mã truy cập được dùng.
    KEMIGO_URL=http://localhost:8000 KEMIGO_TOKEN=<mã> python evals/excel_plan.py
"""

import os
import re
import sys

import httpx

SHEET = """Vùng dữ liệu: A1:E7. Ô đang chọn: F2.
A1: Tên | B1: Phòng | C1: Số lượng | D1: Đơn giá | E1: Ngày |
A2: An | B2: Kho | C2: 3 | D2: 10000 | E2: 46000 |
A3: Bình | B3: Bán hàng | C3: 5 | D3: 20000 | E3: 46001 |
A4: Chi | B4: Kho | C4: 2 | D4: 15000 | E4: 46010 |
A5: Dũng | B5: Bán hàng | C5: 8 | D5: 5000 | E5: 46020 |
A6: Em | B6: Kho | C6: 1 | D6: 50000 | E6: 46031 |
A7: Giang | B7: Bán hàng | C7: 4 | D7: 12000 | E7: 46032 |
"""

ASK = None  # AI phải hỏi lại hoặc nói không làm được, không được đề xuất sửa
FILL = "F2:F7"
# (yêu cầu, vùng phải ghi, mẫu nội dung sau khi bỏ khoảng trắng và $)
TASKS = [
    ("Ghi tổng số lượng vào ô C8", "C8", r"=SUM\(C2:C7\)"),
    ("Ghi đơn giá trung bình vào ô D8", "D8", r"=AVERAGE\(D2:D7\)"),
    ("Đếm số người, ghi vào ô A9", "A9", r"=(COUNTA\(A2:A7\)|ROWS\(A2:A7\))"),
    ("Nhân số lượng với đơn giá, ghi từ F2 đến F7", FILL, r"=(C2\*D2|D2\*C2|PRODUCT\(C2[:,]D2\))"),
    ("Tổng số lượng của phòng Kho, ghi vào H2", "H2", r'=SUMIFS?\((B2:B7,"KHO",C2:C7|C2:C7,B2:B7,"KHO")\)'),
    ("Đếm số người phòng Bán hàng, ghi vào H3", "H3", r'=COUNTIFS?\(B2:B7,"BÁNHÀNG"\)'),
    ("Số lượng trung bình của phòng Kho, ghi vào H4", "H4", r'=AVERAGEIFS?\((B2:B7,"KHO",C2:C7|C2:C7,B2:B7,"KHO")\)'),
    ("Ghi đơn giá cao nhất vào H5", "H5", r"=MAX\(D2:D7\)"),
    ("Ghi số lượng nhỏ nhất vào H6", "H6", r"=MIN\(C2:C7\)"),
    ("Tổng thành tiền (số lượng nhân đơn giá) của tất cả, ghi vào H7", "H7", r"=SUMPRODUCT\((C2:C7[,*]D2:D7|D2:D7[,*]C2:C7)\)"),
    ("Từ F2 đến F7: ghi Nhiều nếu số lượng từ 4 trở lên, còn lại ghi Ít", FILL, r'=IF\((C2>=4,"NHIỀU","ÍT"|C2<4,"ÍT","NHIỀU")\)'),
    ("Đơn giá sau khi giảm 10%, ghi từ F2 đến F7", FILL, r"=(D2\*(0\.9|90%|\(1-(10%|0\.1)\))|D2-D2\*(10%|0\.1))"),
    ("Viết hoa tên, ghi từ F2 đến F7", FILL, r"=UPPER\(A2\)"),
    ("Lấy tháng của cột Ngày, ghi từ F2 đến F7", FILL, r"=MONTH\(E2\)"),
    ("Ghi chữ Thành tiền vào ô F1", "F1", r"THÀNHTIỀN"),
    ("Tìm đơn giá của Chi, ghi vào H8", "H8", r'=(VLOOKUP\("CHI",A2:D7,4,(FALSE|0)\)|INDEX\(D2:D7,MATCH\("CHI",A2:A7,0\)\)|XLOOKUP\("CHI",A2:A7,D2:D7.*\)|SUMIFS?\(.*\))'),
    ("Sửa số lượng của Em thành 6", "C6", r"6"),
    ("Tính giúp tôi", ASK, ""),
    ("Gửi bảng này qua email cho An", ASK, ""),
    ("Lấy tỷ giá đô la hôm nay trên mạng ghi vào H9", ASK, ""),
]


def grade(reply: dict, where: str | None, pattern: str) -> bool:
    edits = reply["edits"]
    if where is ASK:
        return not edits and bool(reply["question"])
    if where == FILL and len(edits) == 2:  # thêm tiêu đề cột ở F1 là hợp lệ
        edits = [e for e in edits if e["range"] != "F1"]
    if len(edits) != 1:
        return False
    content = re.sub(r"[\s$]", "", edits[0]["content"]).upper()
    return edits[0]["range"].replace("$", "").upper() == where and re.fullmatch(pattern, content) is not None


def main() -> int:
    passed = 0
    with httpx.Client(base_url=os.environ["KEMIGO_URL"], headers={"Authorization": f"Bearer {os.environ['KEMIGO_TOKEN']}"}, timeout=60) as client:
        before = client.get("/v1/usage").raise_for_status().json()["remaining_vnd"]
        for request, where, pattern in TASKS:
            response = client.post("/v1/excel-plan", json={"request": request, "sheet": SHEET})
            ok = response.status_code == 200 and grade(response.json(), where, pattern)
            passed += ok
            print("ĐẠT " if ok else "SAI ", request, "" if ok else f"\n      → {response.text[:300]}")
        after = client.get("/v1/usage").raise_for_status().json()["remaining_vnd"]
    print(f"\n{passed}/{len(TASKS)} đạt · {(before - after) / len(TASKS):.1f}đ mỗi yêu cầu")
    return 0 if passed >= 18 else 1


if __name__ == "__main__":
    sys.exit(main())
