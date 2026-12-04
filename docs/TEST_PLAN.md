# AUTO LIVE STUDIO V1 — TEST PLAN (G7)

Chạy trên Windows 10/11 + Visual Studio 2022 / .NET 8 SDK + OBS Studio 28+.
Mỗi test ghi: Đạt / Không đạt + ảnh hoặc video bằng chứng + người test + ngày.
Chỉ khi 15/15 test bắt buộc và 10/10 test lỗi đạt mới ký Gate G7.

## A. Luồng bắt buộc (G7-01..G7-15)

| # | Test | Các bước | Kỳ vọng |
|---|------|----------|---------|
| 1 | G7-01 Mở ứng dụng | Chạy AutoLiveStudioV1.exe | Cửa sổ mở, log "đã khởi động", không crash |
| 2 | G7-02 Tạo sản phẩm demo | Tab Sản phẩm: nhập mã SP, tên, giá, giá KM, trạng thái → Thêm/Lưu | Sản phẩm hiện trong grid đúng mọi trường |
| 3 | G7-03 Tạo kịch bản demo | Tab Kịch bản: tạo kịch bản, gắn sản phẩm, thêm 3 đoạn, xem trước | Preview ghép đúng thứ tự đoạn |
| 4 | G7-04 Thêm video avatar MP4 | Tab Thư viện media → Thêm video/âm thanh | Media hiện trong grid, đúng dung lượng |
| 5 | G7-05 Gắn media vào playlist | Tab Danh sách phát: tạo playlist, thêm media | Playlist hiện đúng số video |
| 6 | G7-06 Kết nối OBS | OBS bật WebSocket 4455 → tab Tổng quan → Kết nối OBS | Trạng thái "Đã kết nối OBS"; sai mật khẩu phải báo lỗi rõ (test lỗi 7) |
| 7 | G7-07 Nạp video vào OBS | Chọn video avatar → Nạp video vào OBS | OBS Media Source `AutoLiveMedia` nhận đúng file |
| 8 | G7-08 Xem Preview | Nhìn OBS Preview | Hình ảnh đúng video đã nạp |
| 9 | G7-09 Kiểm tra âm thanh | Nghe Audio Mixer của OBS | Có tiếng, không rè/vỡ |
| 10 | G7-10 Record cục bộ | OBS Start Recording 30 giây rồi dừng | File ghi hình phát lại được, có hình + tiếng |
| 11 | G7-11 Phát thử đầu ra | Chỉ khi tài khoản TikTok có quyền phát hợp lệ → BẮT ĐẦU LIVE | OBS báo đang stream; tab Cấu hình báo "ĐANG PHÁT (theo OBS)" |
| 12 | G7-12 Dừng phát | Bấm DỪNG LIVE | OBS dừng stream; LiveSessions có EndedAt |
| 13 | G7-13 Kiểm tra log | Xem khung Nhật ký + bảng SystemLogs + file log theo ngày | Đủ dòng cho các thao tác đã làm, không có mật khẩu OBS trong log |
| 14 | G7-14 Đóng và mở lại | Đóng app, mở lại | Mở bình thường, cấu hình OBS tự nạp (trừ mật khẩu) |
| 15 | G7-15 Dữ liệu còn nguyên | Kiểm tra sản phẩm/kịch bản/media/playlist sau khi mở lại | Không mất, không trùng dữ liệu |

## B. Kiểm thử lỗi (mục 11.2 Master Checklist)

| # | Tình huống | Kỳ vọng |
|---|-----------|---------|
| 1 | Không có video nào rồi bấm BẮT ĐẦU LIVE | Báo "Chưa chọn video avatar hợp lệ", không crash |
| 2 | Xóa file video trên ổ cứng rồi phát playlist chứa nó | Phát video dự phòng (nếu đã cấu hình ở tab Cấu hình) hoặc báo lỗi rõ; grid media hiện "MẤT FILE" |
| 3 | Chọn file video bị hỏng | Báo lỗi nạp media, app không treo |
| 4 | Ngắt kết nối OBS giữa chừng (đóng OBS) | Trong ~5 giây thanh trạng thái báo "Mất kết nối OBS", UI không treo |
| 5 | Sai mật khẩu OBS | Báo lỗi kết nối rõ ràng |
| 6 | Đóng OBS khi đang thao tác nạp media | Báo lỗi thân thiện, app vẫn dùng được |
| 7 | Database bị khóa/không truy cập được | Lỗi được ghi log, thông báo rõ (không mất dữ liệu cũ) |
| 8 | Bấm BẮT ĐẦU LIVE nhiều lần liên tiếp | Chỉ gửi 1 yêu cầu Start (cờ chống bấm trùng) |
| 9 | Bấm DỪNG LIVE khi chưa phát | Báo lỗi rõ, không đổi trạng thái sai |
| 10 | Đóng ứng dụng khi đang live | App đóng an toàn; lần mở sau dữ liệu nguyên vẹn (session live có thể thiếu EndedAt — ghi nhận) |

## C. Test riêng cho lô G3+G4+G5+G6/G9 (04/12/2026)

| # | Test | Kỳ vọng |
|---|------|---------|
| 1 | Tạo 2 sản phẩm cùng mã SP | Sản phẩm thứ hai bị chặn, báo "Mã sản phẩm đã tồn tại" |
| 2 | Lọc sản phẩm theo trạng thái Ngừng bán | Grid chỉ hiện sản phẩm ngừng bán |
| 3 | Sao lưu database → xóa 1 sản phẩm → khôi phục | Sản phẩm quay lại sau khôi phục |
| 4 | Mở database cũ (tạo bởi bản trước 04/12) | App tự migration thêm cột, dữ liệu cũ nguyên vẹn |
| 5 | Xem trước video trong tab Thư viện media | Video phát trong khung preview; thời lượng thật xuất hiện ở grid |
| 6 | Thêm ảnh vào thư viện + xem trước | Ảnh hiện trong khung preview |
| 7 | Sắp xếp đoạn kịch bản lên/xuống rồi mở lại app | Thứ tự đoạn được giữ nguyên |
| 8 | Tab Cấu hình → Danh sách Scene OBS | Liệt kê đúng scene; cảnh báo nếu thiếu `AutoLiveScene` |
| 9 | Playlist có 1 video bị xóa file + đã đặt video dự phòng | Khi phát tới video lỗi, video dự phòng được phát thay |
| 10 | Để playlist chạy liên tục 2 giờ (G9) | Tự chuyển video đúng nhịp, không treo, không chuyển trùng |

## D. Mẫu biên bản nghiệm thu

```text
GATE G7 — V1
Ngày nghiệm thu: _______________
Người nghiệm thu (PM): _______________  QA: _______________
Test bắt buộc đạt: ____ / 15    Test lỗi đạt: ____ / 10    Test lô mới đạt: ____ / 10
Lỗi còn tồn tại: _________________
Bằng chứng (link ảnh/video): _________________
Kết luận: PASS / FAIL
```
