# Đối thủ: học gì, tránh gì (31/12/2026)

Dựa trên trang công khai; chưa cài đặt hay đo thử sản phẩm nào. "Không thấy nêu" không có nghĩa là không có.

## Định vị

**Người kèm Excel bằng tiếng Việt, chỉ đúng chỗ cần bấm và sửa giúp mà không làm hỏng file.** Nhân vật dễ thương và nhiều model là điều kiện để dễ dùng, không phải lý do để mua.

## Hai sản phẩm giống nhất

| | Mellow | Coopanion | Kemigo hiện tại |
|---|---|---|---|
| Mức quan tâm trên GitHub | 23 sao | 4.400 sao | – |
| Bản mới nhất | 1.6.1 (03/12) | 0.2.31 (26/12) | bản thử nghiệm |
| Tiếng Việt | Không thấy nêu | Không có trong 11 ngôn ngữ | Mặc định |
| Tìm chỗ cần bấm | Ảnh màn hình + model nhìn ảnh | Cần model nhìn ảnh | Tên nút qua UI Automation, không cần AI |
| Word / Excel riêng | Không thấy nêu | Không thấy nêu | Excel; chưa thử với Excel thật |
| Dùng khi chưa có AI | Chỉ làm thú nuôi, hoặc tự cài model | Cần API key hoặc tài khoản ChatGPT trả phí | 5 bài học và 4 phép tính theo cột |
| Hoàn tác / sao lưu khi thao tác | Không thấy nêu | Không thấy nêu | Có, cho Excel |
| Giọng nói | Có | Có | Chưa |
| Điều khiển ứng dụng bất kỳ | Có (thử nghiệm, tối đa 25 bước) | Có | Chưa |
| Bộ cài có chữ ký số | Chưa | Chưa | Chưa |

Nguồn: [Mellow](https://github.com/Tarun-032/Mellow), [bản phát hành Mellow](https://github.com/Tarun-032/Mellow/releases), [Coopanion](https://github.com/Pal-AI-Lab/Coopanion), [lỗi đang mở của Coopanion](https://github.com/Pal-AI-Lab/Coopanion/issues).

### Không tái sử dụng mã nguồn

- Cả hai dùng **AGPL-3.0**. Lấy code vào Kemigo rồi phát hành thì phải mở mã nguồn Kemigo theo AGPL. Vẫn được bán, nhưng ai cũng có quyền sao chép.
- Mellow không cấp quyền dùng tên, logo và hình nhân vật. Một phần hình của Coopanion nằm ngoài AGPL.
- Công nghệ cũng khác (Tauri + Python; Electron), nên tiết kiệm được ít.
- Được phép: dùng thử, đọc tài liệu, học ý tưởng rồi tự viết. Hỏi luật sư nếu muốn dùng bất kỳ dòng code nào.

## Học điểm mạnh

| Điểm mạnh | Của ai | Kemigo làm gì | Khi nào |
|---|---|---|---|
| Phím tắt gọi trợ lý ở mọi nơi | Mellow, Coopanion | DES-09 | Ngay sau khi thử Excel |
| Nói thay vì gõ | Mellow, Coopanion | VOC-01 đến 04; tính cả tiền nhận giọng nói vào hạn mức | Phase 1 |
| Tự dừng khi người dùng chạm chuột, phím | Coopanion | Bắt buộc khi có điều khiển máy | Phase 2 |
| Bốn mức hỏi ý kiến trước khi làm | Coopanion | Chỉ lấy "hỏi mỗi lần"; không có mức "không bao giờ hỏi" | Phase 2 |
| Từ chối bấm vào cửa sổ quản trị, ô mật khẩu | Mellow | Đưa vào danh sách cấm SEC-15 | Phase 2 |
| Không cần cài hay đăng ký | Kiki Info | Mở lên là học được, không cần tài khoản | Đã có |

## Khoét điểm yếu

| Điểm yếu | Bằng chứng | Kemigo làm khác |
|---|---|---|
| Chỉ nhầm nút | Mellow ghi nhận lỗi này, nhất là với biểu tượng nhỏ | Khớp đúng tên nút; không chắc thì không chỉ |
| Gõ mất dòng, gộp đoạn | Coopanion #943, #960 | Ghi thẳng vào ô, đọc lại để kiểm tra |
| Nhân vật biến mất, thành khối trắng hay đen | Coopanion #994, #1006, #1012, #908 | Thử: đổi màn hình, ngủ máy, nhiều tỷ lệ hiển thị |
| Phiên dài chậm và tốn vì gửi lại mọi thứ | Coopanion #855 | Chỉ gửi lượt gần nhất và phần trích bảng |
| Phải tự lấy API key | Coopanion | Gateway giữ key; người dùng không cần biết key là gì |
| Windows cảnh báo khi cài | Cả hai | Mua chữ ký số trước khi mở Beta |

## Hãng lớn và giá

| Sản phẩm | Giá tham khảo | Khoảng trống |
|---|---|---|
| Microsoft 365 Personal có Copilot | [~210.000đ/tháng](https://bigocoding.com/bai-viet/cac-goi-microsoft-copilot/) | Đắt với người chỉ cần học vài việc; AI giới hạn theo tín dụng |
| Claude Cowork | [Chỉ có ở gói trả phí](https://www.ssdnodes.com/learn/is-claude-cowork-included-in-your-plan), từ khoảng 20 USD | Mạnh hơn hẳn về Agent, nhưng nhắm người đã biết giao việc cho AI |
| ChatGPT Go | [132.000đ/tháng](https://www.zemith.com/en/learn/chatgpt-price-vietnam) | Chưa đối chiếu khả năng kèm từng bước trên Excel |
| Kiki Info | [Miễn phí, trong Zalo](https://znews.vn/dau-la-nen-tang-ai-phu-hop-voi-nguoi-viet-nam-post1642498.html) | Không thấy nêu tính năng trên máy tính hay Excel |

**Microsoft là rủi ro lớn nhất.** [Copilot Vision](https://support.microsoft.com/en-us/microsoft-365-copilot/how-vision-microsoft-365-works) đã xem được màn hình qua chat giọng nói và Copilot hỗ trợ tiếng Việt. Không cạnh tranh bằng "AI nhìn được màn hình".

## Chương trình phổ cập AI: đối tác, không phải đối thủ

[TP.HCM đặt mục tiêu](https://vneconomy.vn/tp-ho-chi-minh-dat-muc-tieu-pho-cap-kien-thuc-ai-den-hon-2-trieu-nguoi.htm) đào tạo AI cho ít nhất 1% dân số năm 2026. Các lớp ở phường, khu dân cư cần công cụ thực hành. Đề nghị cho họ dùng bản miễn phí, đổi lại là người dùng thật và phản hồi.

## Điểm yếu của chính Kemigo

1. **Chưa chạy với Excel thật.** Mọi ưu thế ở trên là giả thuyết cho tới khi có kết quả.
2. **Tên nút tiếng Việt chưa đối chiếu.** Cách khớp tên chỉ đúng khi danh sách tên đúng.
3. **Quá ít bài.** 5 bài chưa đủ để quay lại mỗi tuần. Thư viện bài mới là thứ khó sao chép.
4. **Tên Kemigo chưa tra nhãn hiệu.** Đã bỏ tên Mochi vì dễ nhầm với họ ứng dụng MochiMochi ([MochiVocab](https://apps.apple.com/vn/app/id1484058499) có khoảng 44.000 đánh giá). Tìm nhanh trên web chỉ thấy [KemigoGames](https://www.appbrain.com/dev/KemigoGames/), một nhà làm game Android nhỏ. Vẫn cần tra ở Cục Sở hữu trí tuệ và WIPO (nhóm 9, 41, 42), tên miền và tên kênh.
5. **Chưa có chữ ký số**, giống hai đối thủ trên.

## Thứ tự làm

1. Thử 5 bài và "Làm giúp tôi" trên Excel thật; đạt 18/20.
2. Tra nhãn hiệu, tên miền, tên kênh cho Kemigo, rồi mới mở kênh.
3. Tăng lên 20–30 bài, chọn theo câu hỏi thật dưới video.
4. Phím tắt, giải thích "vì sao làm bước này" (EDU-07), chữ ký số.
5. Beta với một lớp học ở phường; hỏi mua gói 29.000đ và 49.000đ.
6. Giọng nói. Điều khiển máy để cuối, vì đó là chỗ các hãng lớn mạnh nhất.

**Đổi hướng nếu:** dưới 5/10 người tự quay lại sau một tuần, hoặc dưới 3/10 người chịu trả tiền.
