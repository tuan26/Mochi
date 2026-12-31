# Mochi – PoC "Dạy tôi" trên Excel

Mochi đọc trạng thái Excel, khoanh đúng chỗ cần bấm và tự nhận ra khi bạn làm xong từng bước. Người dùng luôn là người bấm; Mochi không sửa file.

**Phạm vi:** 5 bài (tính tổng, lọc, cố định tiêu đề, in đậm tiêu đề, ngắt dòng). Chưa có AI, giọng nói hay nhân vật nổi. Ứng dụng không gửi dữ liệu nào qua mạng.

## Chạy thử (Windows 10/11, Excel bản desktop)

Tải `Mochi-win-x64` trong tab **Actions** của lần build mới nhất, giải nén rồi mở `Mochi.exe`. Hoặc chạy từ mã nguồn với .NET 10 SDK:

```bash
dotnet run --project src/Mochi.App
```

Ở mỗi bước, bấm **✓ Chỉ đúng** hoặc **✗ Chỉ sai**. Kết quả lưu tại `%LOCALAPPDATA%\Mochi\ket-qua.csv`. Mốc đạt là đúng 18/20 tình huống.

Nếu Mochi không tìm thấy nút, bấm **Xuất tên nút của Excel**, rồi thêm tên đúng vào `src/Mochi.Core/lessons.json`. Các tên nút trong file này, nhất là tên tiếng Việt, chưa được đối chiếu với Excel thật.

## Nguyên tắc chi phí

1. Câu hỏi khớp bài có sẵn được xử lý trên máy: 0đ tiền AI.
2. Chỉ câu hỏi lạ mới gọi AI (tuần 2), gửi text thay vì ảnh màn hình.
3. Câu lạ được hỏi nhiều sẽ thành bài có sẵn, nên lần sau lại là 0đ.

## Cấu trúc

- `src/Mochi.Core`: bài học, tìm bài, theo dõi bước. Chạy và test được trên mọi hệ điều hành.
- `src/Mochi.App`: giao diện WPF, đọc Excel qua COM, tìm nút qua UI Automation, khung highlight.
- `tests/Mochi.Core.Tests`: test cho phần lõi.
