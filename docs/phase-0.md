# Phase 0 – phạm vi đã chốt (31/12/2026)

Rút gọn từ PRD v0.1. Mã yêu cầu theo PRD.

| Hạng mục | Yêu cầu | Trạng thái |
|---|---|---|
| Dạy từng bước trên Excel | EDU-04, 05, 06, SCR-08 | Đã có code, **chưa thử với Excel thật** |
| Nhân vật nổi | DES-01 đến DES-07 | Đã có code |
| Chat tiếng Việt | CHT-01, 02, 03, 06, 07, 08 | Đã có code, chưa thử với model thật |
| AI Gateway | MDL-01, 02, 05 đến 09, SEC-07, SEC-10 | Đã có code, chưa thử với model thật |
| Đọc và sửa Excel | OFF-06, 08, 09, FIL-09, SEC-05 | Chưa làm; chờ kết quả thử lớp đọc Excel |

**Hoãn sang Phase 1:** ảnh chụp màn hình, giọng nói, lưu lịch sử hội thoại.
**Hoãn sang Phase 2:** điều khiển chuột và bàn phím, làm cùng nút dừng khẩn cấp và audit log.

## Điều kiện qua Phase 1

- Khoanh đúng ít nhất 18/20 tình huống.
- Sửa Excel đúng ít nhất 18/20 tác vụ, không làm hỏng file gốc lần nào.
- Đo được chi phí thật của mỗi câu hỏi, đủ để giữ trong trần đã chọn.

## Lựa chọn tạm cho Phase 0

- Người thử dùng mã truy cập do quản trị cấp; tài khoản (ACC) làm sau.
- Gateway ghi chi phí bằng SQLite. Chuyển sang PostgreSQL khi chạy nhiều máy chủ.
- Gateway hỗ trợ DeepSeek, OpenAI, Gemini, Qwen (API kiểu OpenAI) và Claude (SDK chính thức), xếp theo giá. Chưa phân loại câu hỏi để chọn model (MDL-03, 04).
- Chưa cần LiteLLM hay OpenRouter.
