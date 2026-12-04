# CHANGELOG — Auto Live Studio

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
