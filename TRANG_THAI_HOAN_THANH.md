# TRẠNG THÁI HOÀN THÀNH — AUTO LIVE STUDIO

**Ngày rà soát và sửa code:** 03/12/2026 (Muse thực hiện theo Master Checklist)
**Cách rà soát:** đọc toàn bộ source + đối chiếu Master Checklist. Lưu ý: máy của Muse là Linux,
**không build được WPF** — mọi sửa đổi đã kiểm tra tĩnh (trùng lặp định nghĩa, handler XAML ↔
code-behind, tên control, encoding). Build thật phải xác nhận bằng Visual Studio trên Windows.

---

## A. LỖI BLOCKER ĐÃ SỬA (trước khi sửa, project KHÔNG build được)

1. **File `Playlist.cs` ở thư mục gốc trùng định nghĩa với `Models/Playlist.cs`**
   (Playlist, PlaylistItem, PlaylistRepeatMode khai báo 2 lần) và còn chứa đoạn code test
   lạc ở cuối file (`var db = new AppDatabase(); ... Assert(...)` — `Assert` không tồn tại,
   thiếu `using`). → **Đã xóa file gốc**, giữ bản chuẩn trong `Models/`.
2. **`MainWindow.xaml.cs` định nghĩa `RefreshPlaylists()` hai lần** → lỗi trùng phương thức.
   → Đã xóa bản trùng.
3. **`Services/PlaylistService.cs` lưu bằng bảng mã Windows-1258** thay vì UTF-8, nhiều chuỗi
   tiếng Việt đã hỏng dấu vĩnh viễn (ký tự bị thay bằng `?`). → Đã chuyển sang UTF-8 và
   viết lại các chuỗi tiếng Việt đúng chính tả.

## B. LỖI CHỨC NĂNG ĐÃ SỬA

4. **Playlist không bao giờ phát được:** `StartPlaylistAsync` kiểm tra `Items.Count` nhưng
   không ai nạp items cho playlist (`GetPlaylists()` không kèm items) → luôn báo
   "Danh sách phát không có media". → Đã nạp items + media trong service.
5. **Tự chuyển video sai hoàn toàn:** bộ đếm thời gian dùng "ước lượng 60 giây" cho mọi video
   và khi chuyển bài lại truyền **tiêu đề video** vào vị trí tên Media Source của OBS.
   → Nay theo dõi trạng thái thật của OBS (`GetMediaInputStatus`), chuyển bài đúng khi OBS
   báo `OBS_MEDIA_STATE_ENDED`, có khóa chống chuyển trùng (đạt ý G9-05, G9-08).
6. **RepeatOne hoạt động sai** (chỉ lặp khi đang ở cuối danh sách). → Nay lặp đúng video
   hiện tại (G9-06).
7. **Nút Tạm dừng không dừng video trong OBS** (chỉ dừng bộ đếm giờ). → Nay gửi lệnh
   Pause/Play thật tới OBS, nút Tạm dừng đổi thành Tiếp tục khi đang dừng; Dừng phát nay
   cũng dừng media trong OBS.
8. **Xóa playlist/media để lại dòng mồ côi** trong `PlaylistItems` (SQLite không tự chạy
   cascade). → Đã xóa dòng con tường minh trước khi xóa dòng cha.
9. **Danh sách media trong playlist chỉ hiện "Item 1, Item 2..."** → nay hiện tên video.

## C. TÍNH NĂNG V1 CÒN THIẾU ĐÃ BỔ SUNG THEO CHECKLIST

- **G4-04 Sửa sản phẩm:** nút "Sửa sản phẩm chọn" nạp dữ liệu vào form, lưu lại đúng bản ghi.
- **G4-06 Tìm kiếm sản phẩm:** ô tìm theo tên, lọc trực tiếp khi gõ.
- **G5-16 Xóa media khỏi thư viện:** có xác nhận, **không xóa file gốc**, đồng thời gỡ khỏi
  mọi playlist.
- **G5-17 Cảnh báo file media bị di chuyển/mất** khi làm mới thư viện và khi nạp vào OBS.
- **G6-17 Kiểm tra Media Source khi kết nối OBS:** cảnh báo ngay nếu OBS chưa có input đúng
  tên đã cấu hình.
- **G6-23** Đã có API đọc trạng thái stream (`GetStreamStatusAsync`) trong OBS service.
- Vi phạm quy ước 3.1 (`catch { }` rỗng trong hàm ghi log) đã được sửa.

## D. TRẠNG THÁI THEO GATE (chỉ tính phần code)

| Gate | Phần code | Còn thiếu để PASS |
|---|---|---|
| G0 Khởi tạo | Repo Git đã có, tài liệu kiến trúc đã có | PM ký duyệt phạm vi, chỉ định Owner |
| G1 Móng nhà | Project .NET 8 WPF hoàn chỉnh, hết lỗi build tĩnh | **Build thật trên Visual Studio (Windows)** + ảnh bằng chứng |
| G2 Kiến trúc | ARCHITECTURE.md đã có, luồng UI → Service → DB/OBS đúng quy ước | Duyệt sơ đồ, chốt màn hình Cấu hình (chưa có) |
| G3 Database | Products, Scripts, MediaItems, Playlists, PlaylistItems + CRUD | Bảng ScriptSegments, LiveSessions, AppSettings, SystemLogs; backup/restore; test report |
| G4 Sản phẩm | Thêm/sửa/xóa/tìm kiếm, chặn tên trống + giá âm | Các trường mở rộng (mã SP, giá KM, ảnh, trạng thái); lọc theo trạng thái; test tiếng Việt |
| G5 Kịch bản/Media | Lưu kịch bản, thư viện media, xóa an toàn, cảnh báo mất file | Kịch bản nhiều đoạn (ScriptSegments), xem trước video, hiển thị thời lượng |
| G6 OBS | Kết nối WS v5 + xác thực, nạp media, Start/Stop stream, trạng thái media/stream, kiểm tra input | Test với OBS thật: sai mật khẩu, OBS tắt giữa chừng, preview + âm thanh |
| G7 Tích hợp V1 | Toàn bộ luồng đã nối | Chạy đủ 15 test case + test lỗi trên Windows, quay video demo, PM + QA ký |
| G8 Phát hành | README/QUICKSTART đã có | Build Release, bộ cài, cài thử máy sạch, tag v1.0.0 |
| G9 Playlist | Bảng + CRUD + sắp xếp + tự chuyển + lặp + lưu vị trí + chống trùng | Test chạy liên tục dài, test mất kết nối OBS, video dự phòng khi media lỗi (G9-07) |
| G10 AI/TTS | Chưa làm — đúng thứ tự | **Jessica chọn nhà cung cấp TTS/avatar + ngân sách + quyền thương mại trước** |
| G11 TikTok | **BLOCKED theo đúng quy định của checklist** | Chỉ mở khi có quyền/API TikTok chính thức; tuyệt đối không dùng cookie scraping |
| G12 Vận hành | Chưa tới giai đoạn | Sau G11 |

## E. VIỆC JESSICA CẦN LÀM TRÊN WINDOWS ĐỂ CHỐT V1

1. Mở `AutoLiveStudioV1.sln` bằng Visual Studio 2022 → Build Solution. Nếu còn lỗi, chụp
   màn hình danh sách lỗi gửi Muse sửa tiếp.
2. Chạy thử theo QUICKSTART.md: tạo sản phẩm → thêm media → tạo playlist → kết nối OBS
   (tạo sẵn Media Source tên `AutoLiveMedia`) → bấm Phát, kiểm tra tự chuyển video.
3. Ký nghiệm thu Gate theo mẫu trong Master Checklist (chỉ PM mới chuyển Gate sang PASSED).
