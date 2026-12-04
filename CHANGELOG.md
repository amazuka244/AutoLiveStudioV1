# CHANGELOG — Auto Live Studio

## 04/12/2026 — V2.0.0 (bản code, chờ kiểm thử vận hành trên Windows)
- **TTS (G10, engine đầu tiên):** tab "AI / TTS (V2)" — tạo giọng đọc WAV từ kịch bản
  (tóm tắt + mọi đoạn) bằng giọng nói có sẵn trong Windows (System.Speech): miễn phí,
  offline, không API key. Chọn được giọng/tốc độ/âm lượng; file tạo xong tự vào thư
  viện media + ghi AIJobs. Kiến trúc tách service để sau này thay engine cloud mà
  không sửa UI. Giọng tiếng Việt cần cài voice tiếng Việt trong Windows.
- **Ghép video avatar:** ghép hình/video nền + audio thành MP4 bằng ffmpeg (khi máy
  có ffmpeg), sản phẩm vào thẳng thư viện media/playlist/OBS.
- **Bình luận (không vi phạm G11):** tab "Bình luận & Đơn hàng" — người vận hành dán
  bình luận vào, hệ thống gợi ý câu trả lời CHỈ từ dữ liệu sản phẩm/FAQ của shop,
  lưu lịch sử + đánh dấu đã trả lời. Không tự đọc/scrape TikTok.
- **Đơn hàng:** CRUD đơn (khách, sản phẩm, số lượng, tổng tiền tự tính theo giá hiệu
  lực, trạng thái Mới/Xác nhận/Đang giao/Hoàn thành/Hủy).
- **Chất lượng stream (V2):** trạng thái stream hiển thị thời lượng, % khung hình bị
  bỏ, % nghẽn (số liệu thật từ OBS GetStreamStatus).
- **Tự kết nối lại OBS (V2):** tùy chọn ở tab Cấu hình — mất kết nối thì tự thử lại
  mỗi 5 giây (mật khẩu chỉ đọc từ ô nhập trên màn hình, không lưu xuống đĩa).
- Dữ liệu mới: bảng Orders, ChatMessages, ChatResponses, AIJobs (đúng nhóm bảng
  "giai đoạn sau" G3-10..G3-13 của Master Checklist).
- Version assembly đặt 2.0.0; tiêu đề ứng dụng đổi sang V2.
- Build Release xác nhận trên .NET SDK 8.0.428 (EnableWindowsTargeting):
  **0 Warning, 0 Error**, 62/62 handler khớp.

## 04/12/2026 — Sửa lỗi build thật + xác nhận build sạch
- Sửa `Services/PlaylistService.cs` thiếu `using System.IO;` (lỗi CS0103 do
  `File.Exists` trong logic video dự phòng) — lỗi này do build thật bắt được.
- Xác nhận: .NET SDK 8.0.428, `dotnet build -c Release -p:EnableWindowsTargeting=true`
  → **Build succeeded, 0 Warning, 0 Error** (biên dịch cả XAML/WPF).

## Unreleased (sau 04/12/2026) — Lô G6/G8/G9-07 + tab Cấu hình
- G9-07: video dự phòng khi media lỗi (cấu hình ở tab Cấu hình); playlist tự bỏ qua
  sau 3 lần kiểm tra playback lỗi liên tiếp.
- G6: lấy danh sách Scene OBS + scene đang phát (G6-15/G6-16), nút kiểm tra trạng
  thái stream, tự kiểm tra trạng thái mỗi 5 giây và báo mất kết nối OBS giữa chừng (G6-14).
- G2-16: tab "Cấu hình" mới (OBS, video dự phòng, đường dẫn database, sao lưu/khôi phục).
- G8: thêm `scripts/build-release.ps1`, `scripts/backup-database.ps1`,
  `docs/TEST_PLAN.md` (15 test G7 + 10 test lỗi + 10 test lô mới).
- Trạng thái chi tiết: mục G trong `TRANG_THAI_HOAN_THANH.md`.

## 04/12/2026 — Lô G3+G4+G5 (commit 402062c)
- G3: bảng ScriptSegments, LiveSessions, AppSettings, SystemLogs; migration cột tại
  chỗ cho DB cũ; backup/restore database; log ghi vào DB; LiveSession khi Start/Stop live.
- G4: sản phẩm đủ trường (mã SP chặn trùng, giá KM, đặc điểm nổi bật, màu/size, ảnh,
  video, link, trạng thái) + lọc theo trạng thái.
- G5: tab Kịch bản nhiều đoạn (gắn sản phẩm, sắp xếp, xem trước, Nháp/Đã duyệt);
  media thêm ảnh, xem trước trong app, tự lưu thời lượng, cột dung lượng/MẤT FILE.
- Trạng thái chi tiết: mục F trong `TRANG_THAI_HOAN_THANH.md`.

## 03/12/2026 — Rà soát + sửa blocker (commit 1229ce4, c4d720d)
- Xóa `Playlist.cs` trùng ở thư mục gốc; xóa `RefreshPlaylists()` trùng.
- Sửa PlaylistService lưu UTF-8 (trước là Windows-1258 làm hỏng tiếng Việt).
- Playlist phát được thật: nạp items, tự chuyển theo trạng thái OBS thật
  (OBS_MEDIA_STATE_ENDED), RepeatOne đúng, Pause/Resume/Dừng điều khiển OBS thật.
- Bổ sung: sửa + tìm kiếm sản phẩm, xóa media an toàn, cảnh báo mất file,
  kiểm tra Media Source khi kết nối OBS, API GetStreamStatus.
- Trạng thái chi tiết: mục A–E trong `TRANG_THAI_HOAN_THANH.md`.
