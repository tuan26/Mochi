# Phase 0 – phạm vi đã chốt (31/12/2026)

Rút gọn từ PRD v0.1. Mã yêu cầu theo PRD.

| Hạng mục | Yêu cầu | Trạng thái |
|---|---|---|
| Dạy từng bước trên Excel | EDU-04, 05, 06, SCR-08 | Đã có code, **chưa thử với Excel thật** |
| Nhân vật nổi | DES-01 đến DES-07 | Đã có code |
| Phím tắt Ctrl+Alt+M, mở cùng Windows | DES-08, 09 | Đã có code |
| Giải thích lý do từng bước, cảnh báo dữ liệu nhạy cảm | EDU-07, 13 | Đã có code |
| Chat tiếng Việt | CHT-01, 02, 03, 06, 07, 08 | Đã có code, chưa thử với model thật |
| AI Gateway | MDL-01, 02, 05 đến 09, SEC-07, SEC-10 | Đã có code, chưa thử với model thật |
| Đọc và sửa Excel | OFF-06, 08, 09, FIL-09, SEC-05 | Đã có code, **chưa thử với Excel thật** |

**Hoãn sang Phase 1:** ảnh chụp màn hình, giọng nói, lưu lịch sử hội thoại.
**Hoãn sang Phase 2:** điều khiển chuột và bàn phím, làm cùng nút dừng khẩn cấp và audit log.

## Điều kiện qua Phase 1

- Khoanh đúng ít nhất 18/20 tình huống.
- Sửa Excel đúng ít nhất 18/20 tác vụ, không làm hỏng file gốc lần nào.
- Đo được chi phí thật của mỗi câu hỏi, đủ để giữ trong trần đã chọn.

## Cách thử sửa Excel

Bấm **Mở file Excel luyện tập**, hoặc dùng một file **bản sao**. Bật **Làm giúp tôi**, thử từng việc và ghi đúng/sai:

1. Tính tổng, trung bình, số lớn nhất, số nhỏ nhất: gọi tên cột, rồi thử lại bằng cách bấm vào cột.
2. Cột có ô trống ở giữa; cột đã có tổng; trang có nhiều cột số mà không nói rõ cột nào.
3. Bảng dạng Table: chỉ ô đã xem trước được sửa, không lan ra cả cột.
4. Hoàn tác ngay; hoàn tác sau khi tự sửa ô kết quả (Kemigo phải từ chối).
5. Sửa ô trong lúc đang xem trước, rồi bấm Đồng ý (Kemigo phải từ chối).
6. Trang đang khóa, ô gộp, ô định dạng Text (Kemigo phải từ chối hoặc trả lại như cũ).
7. Đang nhập dở một ô thì gửi yêu cầu (Kemigo phải báo Excel đang bận).
8. Mở bản sao lưu và so với file trước khi sửa. Đóng file gốc không lưu: file phải y nguyên.

## Cách chấm AI

Khi có API key, chạy Gateway rồi chạy `python evals/excel_plan.py` trong thư mục `backend` (cần `KEMIGO_URL`, `KEMIGO_TOKEN`). Bộ chấm gửi 20 yêu cầu, in số đạt và chi phí trung bình. Chạy riêng từng model bằng cách chỉ đặt key của model đó.

## Lựa chọn tạm cho Phase 0

- Người thử dùng mã truy cập do quản trị cấp; tài khoản (ACC) làm sau.
- Gateway ghi chi phí bằng SQLite. Chuyển sang PostgreSQL khi chạy nhiều máy chủ.
- Gateway hỗ trợ DeepSeek, OpenAI, Gemini, Qwen (API kiểu OpenAI) và Claude (SDK chính thức), xếp theo giá. Chưa phân loại câu hỏi để chọn model (MDL-03, 04).
- Chưa cần LiteLLM hay OpenRouter.
