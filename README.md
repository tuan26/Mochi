# Kemigo – Phase 0

Trợ lý trên Windows cho người Việt chưa quen dùng AI: chú mèo Mướp nổi trên màn hình, dạy Excel từng bước và trò chuyện bằng tiếng Việt. Phạm vi và trạng thái: [docs/phase-0.md](docs/phase-0.md).

- **Dạy Excel:** 5 bài chạy hoàn toàn trên máy. Kemigo khoanh chỗ cần bấm; người dùng tự bấm.
- **Làm giúp trên Excel:** Kemigo cho xem trước phần sẽ sửa, chờ đồng ý, sao lưu, rồi mới sửa; có nút Hoàn tác và không tự lưu file. Tổng, trung bình, lớn nhất, nhỏ nhất của một cột làm ngay trên máy, không cần AI. Việc khác cần AI, và Kemigo hỏi trước khi gửi phần trích của bảng.
- **Chat:** câu hỏi không có bài sẵn được gửi tới Kemigo Gateway, rồi tới nhà cung cấp AI. Khi chat, chỉ gửi chữ người dùng gõ và các lượt gần nhất.

## Chạy thử (Windows 10/11, Excel bản desktop)

Tải `Kemigo-win-x64` trong tab **Actions** của lần build mới nhất, giải nén rồi mở `Kemigo.exe`. Hoặc chạy từ mã nguồn với .NET 10 SDK:

```bash
dotnet run --project src/Kemigo.App
```

Khi học bài, ở mỗi bước bấm **✓ Chỉ đúng** hoặc **✗ Chỉ sai**. Kết quả lưu tại `%LOCALAPPDATA%\Kemigo\ket-qua.csv`. Mốc đạt là đúng 18/20 tình huống.

Nếu Kemigo không tìm thấy nút, bấm chuột phải vào nhân vật, chọn **Xuất tên nút của Excel**, rồi thêm tên đúng vào `src/Kemigo.Core/lessons.json`. Các tên nút trong file này, nhất là tên tiếng Việt, chưa được đối chiếu với Excel thật.

Chưa có file để thử thì bấm **Mở file Excel luyện tập**; mỗi lần là một bản mới với dữ liệu bịa.

Bấm nhân vật hoặc nhấn Ctrl+Alt+M để mở chat, kéo để di chuyển, chuột phải để đổi nhân vật, đặt tên, thu nhỏ hoặc ẩn.

## Chạy AI Gateway

Cần Python 3.13 và API key của ít nhất một nhà cung cấp. Trong thư mục `backend`:

```bash
pip install -r requirements.txt
```

Đặt các biến môi trường:

| Biến | Ý nghĩa | Mặc định |
|---|---|---|
| `DEEPSEEK_API_KEY`, `OPENAI_API_KEY`, `ANTHROPIC_API_KEY`, `GEMINI_API_KEY`, `DASHSCOPE_API_KEY` (Qwen) | Đặt key nào thì dùng nhà cung cấp đó; cần ít nhất một | – |
| `KEMIGO_TOKENS` | Mã truy cập từng người, dạng `an=<mã>,binh=<mã>`, mỗi mã từ 24 ký tự | bắt buộc |
| `KEMIGO_USER_VND` | Trần chi phí AI mỗi người mỗi tháng | 8000 |
| `KEMIGO_TOTAL_VND` | Trần chi phí AI toàn hệ thống mỗi tháng | 200000 |
| `KEMIGO_VND_PER_USD` | Tỷ giá dùng để tính chi phí | 27000 |
| `KEMIGO_DB` | File ghi chi phí | `kemigo.db` |

```bash
python -m uvicorn --factory kemigo_gateway.app:from_env --port 8000
```

Trong Kemigo, bấm chuột phải vào nhân vật, chọn **Kết nối AI…**, nhập `http://localhost:8000` và mã truy cập. Nếu Gateway ở máy khác thì bắt buộc dùng HTTPS.

Với mỗi câu hỏi, Gateway gọi model rẻ nhất trước, lỗi thì chuyển sang model rẻ kế tiếp, tối đa 3 model.

Model và giá nằm trong `backend/models.json`. **Hãy đối chiếu tên và giá với trang chính thức trước khi dùng thật**, vì hạn mức được tính từ giá này.

## Nguyên tắc chi phí

1. Câu hỏi khớp bài có sẵn được xử lý trên máy: 0đ tiền AI.
2. Chỉ câu hỏi lạ mới gọi AI, gửi chữ thay vì ảnh màn hình. Gateway giữ trước chi phí tối đa của mỗi câu, nên không vượt hạn mức.
3. Câu lạ được hỏi nhiều sẽ thành bài có sẵn, nên lần sau lại là 0đ.

## Cấu trúc

- `backend`: AI Gateway (FastAPI).
- `src/Kemigo.Core`: bài học, tìm bài, theo dõi bước, gọi Gateway. Chạy và test được trên mọi hệ điều hành.
- `src/Kemigo.App`: nhân vật nổi, khung chat, đọc Excel qua COM, tìm nút qua UI Automation, khung highlight.
- `tests/Kemigo.Core.Tests`: test cho phần lõi.
