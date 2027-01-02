"""Tạo file Excel luyện tập đi kèm ứng dụng. Dữ liệu bịa hoàn toàn. Cần: pip install openpyxl"""

from datetime import date, timedelta
from pathlib import Path

from openpyxl import Workbook

NOTES = ["Giao buổi sáng, gọi trước khi đến 15 phút", "Khách quen, giảm giá lần sau", "Đổi hàng nếu bị móp hộp", "Đã thanh toán đủ, không cần thu thêm"]
ITEMS = [("Gạo 5kg", 95_000), ("Nước mắm", 42_000), ("Dầu ăn", 58_000), ("Đường 1kg", 24_000), ("Sữa hộp", 31_000)]

book = Workbook()
sheet = book.active
sheet.title = "Bán hàng"
# Cột Ghi chú nằm giữa để chữ bị ô bên cạnh che: dùng cho bài "Hiện hết chữ bị che".
sheet.append(["Ngày", "Khách hàng", "Sản phẩm", "Ghi chú", "Số lượng", "Đơn giá", "Thành tiền"])
for i in range(40):
    item, price = ITEMS[i * 3 % 5]
    quantity = i * 7 % 9 + 1
    sheet.append([date(2026, 11, 1) + timedelta(days=i // 2), f"Khách {i % 8 + 1:02}", item, NOTES[i % 4], quantity, price, quantity * price])
    sheet.cell(i + 2, 1).number_format = "dd/mm/yyyy"
    for column in (6, 7):
        sheet.cell(i + 2, column).number_format = "#,##0"
for column, width in zip("ABCDEFG", (12, 13, 13, 18, 10, 11, 13)):
    sheet.column_dimensions[column].width = width
book.save(Path(__file__).parent.parent / "src/Kemigo.App/Assets/luyen-tap.xlsx")
