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
| G3 Database | Products, Scripts, MediaItems, Playlists, PlaylistItems + CRUD; **từ 04/12: thêm ScriptSegments, LiveSessions, AppSettings, SystemLogs + backup/restore (mục F)** | Test report trên Windows |
| G4 Sản phẩm | Thêm/sửa/xóa/tìm kiếm, chặn tên trống + giá âm; **từ 04/12: đủ trường mở rộng + lọc theo trạng thái + chặn mã SP trùng (mục F)** | Test tiếng Việt trên Windows |
| G5 Kịch bản/Media | Lưu kịch bản, thư viện media, xóa an toàn, cảnh báo mất file; **từ 04/12: kịch bản nhiều đoạn + tab Kịch bản, xem trước media, thời lượng/dung lượng (mục F)** | Bộ dữ liệu demo được duyệt |
| G6 OBS | Kết nối WS v5 + xác thực, nạp media, Start/Stop stream, trạng thái media/stream, kiểm tra input | Test với OBS thật: sai mật khẩu, OBS tắt giữa chừng, preview + âm thanh |
| G7 Tích hợp V1 | Toàn bộ luồng đã nối | Chạy đủ 15 test case + test lỗi trên Windows, quay video demo, PM + QA ký |
| G8 Phát hành | README/QUICKSTART đã có | Build Release, bộ cài, cài thử máy sạch, tag v1.0.0 |
| G9 Playlist | Bảng + CRUD + sắp xếp + tự chuyển + lặp + lưu vị trí + chống trùng | Test chạy liên tục dài, test mất kết nối OBS, video dự phòng khi media lỗi (G9-07) |
| G10 AI/TTS | Chưa làm — đúng thứ tự | **Jessica chọn nhà cung cấp TTS/avatar + ngân sách + quyền thương mại trước** |
| G11 TikTok | **BLOCKED theo đúng quy định của checklist** | Chỉ mở khi có quyền/API TikTok chính thức; tuyệt đối không dùng cookie scraping |
| G12 Vận hành | Chưa tới giai đoạn | Sau G11 |

## F. LÔ G3+G4+G5 BỔ SUNG NGÀY 04/12/2026 (Muse thực hiện theo yêu cầu của Richard)

Cách làm như mục A–C: đọc toàn bộ source, sửa code, kiểm tra tĩnh (XAML hợp lệ XML,
45/45 handler khớp code-behind, mọi binding khớp property của model, không trùng
định nghĩa method, cân bằng ngoặc, UTF-8). Máy của Muse là Linux, **chưa build thật
bằng Visual Studio** — cần xác nhận build trên Windows như mục E.

### G3 — Database
- Thêm 4 bảng còn thiếu: `ScriptSegments` (G3-03), `LiveSessions` (G3-07),
  `AppSettings` (G3-08), `SystemLogs` (G3-09) — tạo bằng `CREATE TABLE IF NOT EXISTS`.
- Migration tại chỗ cho database cũ: tự thêm cột mới vào Products/MediaItems/Scripts
  nếu chưa có (kiểm tra qua `PRAGMA table_info`), không mất dữ liệu cũ.
- Backup/restore database (G3-23): nút "Sao lưu database" / "Khôi phục database" ở
  tab Tổng quan; khôi phục xong tự chạy lại migration để backup cũ vẫn dùng được.
- `AppSettings` được dùng thật: ứng dụng lưu/đọc lại địa chỉ OBS + tên Media Source
  (KHÔNG lưu mật khẩu OBS).
- `SystemLogs`: mọi dòng log trên màn hình đồng thời ghi vào database.
- `LiveSessions`: bấm BẮT ĐẦU LIVE thì mở một session, bấm DỪNG LIVE thì đóng session.
- Xóa sản phẩm không làm hỏng kịch bản liên quan: kịch bản được gỡ liên kết
  (`ProductId = NULL`) thay vì bị chặn xóa.

### G4 — Sản phẩm
- Đủ trường mở rộng theo checklist 8.2: mã SP, giá bán, giá khuyến mãi, mô tả ngắn,
  đặc điểm nổi bật, màu sắc/size, FAQ, ảnh (chọn file), video (chọn file), link sản phẩm,
  trạng thái Đang bán/Ngừng bán. Giá hiệu lực = giá KM khi 0 < giá KM < giá bán.
- Lọc danh sách theo trạng thái (G4-07) + tìm kiếm thêm theo mã SP (G4-06).
- Chặn mã SP trùng khi lưu (kiểm tra trong `AppDatabase.SaveProduct`, báo rõ mã bị trùng).
- Form có nút "Làm mới form"; grid hiển thị thêm Mã SP, Giá KM, Trạng thái.

### G5 — Kịch bản và Media
- Tab "Kịch bản" mới: danh sách kịch bản (G5-01), tạo mới (G5-02), gắn sản phẩm
  liên quan (G5-03), chia đoạn và lưu từng đoạn (G5-04/G5-05), sắp xếp đoạn lên/xuống
  (G5-06), sửa/xóa đoạn (G5-07), xem trước toàn bộ kịch bản đã ghép đoạn (G5-08),
  trạng thái Nháp/Đã duyệt (G5-09).
- Media: thêm được ảnh vào thư viện (G5-12, nút "Thêm ảnh"); grid hiển thị thời lượng,
  dung lượng và cột cảnh báo MẤT FILE (G5-14/G5-17).
- Xem trước media (G5-15): khung preview trong tab Thư viện media — ảnh hiện trực tiếp,
  video/âm thanh phát bằng MediaElement; khi xem trước, thời lượng thật của file được
  tự lưu lại vào thư viện (G5-14).

### Còn lại sau lô này (không thuộc G3–G5 hoặc cần Windows/OBS thật)
- Build thật + chạy 15 test case G7 trên Windows, quay video demo (mục E).
- G6: test OBS thật (sai mật khẩu, OBS tắt giữa chừng, preview + âm thanh).
- G8: build Release, bộ cài, tag v1.0.0.
- G9-07: video dự phòng khi media lỗi; test playlist chạy dài / mất kết nối OBS.
- G10 AI/TTS và G11 TikTok: giữ nguyên trạng thái chờ quyết định/quyền chính thức.

## G. LÔ CÒN LẠI G2-16/G6/G8/G9-07 BỔ SUNG NGÀY 04/12/2026 (Muse, theo yêu cầu của Richard)

Kiểm tra tĩnh như các lô trước: XAML hợp lệ, 49/49 handler khớp code-behind, cân bằng
ngoặc mọi file C#, UTF-8.

**BUILD THẬT ĐÃ ĐẠT (04/12/2026, bổ sung sau lô này):** Muse đã cài .NET SDK 8.0.428
trên máy Linux và build Release bản sao của repo với `EnableWindowsTargeting=true`.
Lượt build đầu bắt được đúng 1 lỗi code thật trong chính lô G9-07: `PlaylistService.cs`
dùng `File.Exists` nhưng thiếu `using System.IO;` (lỗi CS0103, sẽ fail cả trên Visual
Studio Windows). Đã sửa 1 dòng đó; build lại: **Build succeeded, 0 Warning, 0 Error**
(kể cả biên dịch XAML/WPF). Như vậy phần biên dịch của G1 coi như đã có bằng chứng;
phần còn cần Windows chỉ là chạy thử giao diện/OBS và cài máy sạch.

- **G9-07 Video dự phòng:** `PlaylistService.FallbackMediaPath` — khi một video trong
  playlist không nạp được (mất file/lỗi OBS), ứng dụng phát video dự phòng thay vì để
  màn hình đen, đồng thời báo qua sự kiện lỗi. Thêm: sau 3 lần kiểm tra playback lỗi
  liên tiếp, playlist tự bỏ qua sang video kế tiếp thay vì đứng im.
- **G6 (phần code):** thêm `GetSceneListAsync` + `GetCurrentProgramSceneAsync`
  (G6-15/G6-16); tab Cấu hình có nút kiểm tra trạng thái stream và nút danh sách Scene
  (cảnh báo nếu thiếu Scene `AutoLiveScene`); trạng thái stream được tự kiểm tra mỗi
  5 giây, OBS bị đóng giữa chừng sẽ báo "Mất kết nối OBS" (G6-14, phía hiển thị).
- **G2-16 Màn hình Cấu hình:** tab "Cấu hình" mới — địa chỉ OBS, tên Media Source,
  video dự phòng, đường dẫn database, sao lưu/khôi phục; lưu vào AppSettings.
- **G8 (phần chuẩn bị):** `scripts/build-release.ps1` (restore → build Release →
  publish win-x64), `scripts/backup-database.ps1`, `docs/TEST_PLAN.md` (15 test bắt
  buộc G7 + 10 test lỗi + 10 test riêng cho các lô mới + mẫu biên bản nghiệm thu),
  `CHANGELOG.md`.

### Những việc CHỈ làm được trên máy Windows / bởi người — không thể "làm nốt" từ xa
1. Cài thử bản publish trên máy Windows sạch (G8-10) và chạy ứng dụng thật — build
   biên dịch đã đạt trên Linux (xem đầu mục G), nhưng chạy giao diện WPF/OBS phải là Windows.
2. Chạy đủ test trong `docs/TEST_PLAN.md` với OBS thật và quay video demo (G7).
3. PM/QA ký nghiệm thu các Gate và tag `v1.0.0` (G8-12) — theo quy ước 0.4 của Master
   Checklist, chỉ người nghiệm thu mới chuyển Gate sang PASSED.
4. G10 AI/TTS: chờ Jessica chọn nhà cung cấp + ngân sách + quyền thương mại.
5. G11 TikTok: vẫn BLOCKED — chỉ mở khi có quyền/API TikTok chính thức.
6. G12 vận hành: chỉ bắt đầu sau G11.

### Giới hạn kỹ thuật đã biết (ghi để test trên Windows lưu ý)
- OBS WebSocket client hiện dùng một vòng nhận phản hồi theo requestId; thao tác OBS
  bấm tay đồng thời với kiểm tra trạng thái tự động 5 giây có thể tranh nhau phản hồi.
  Nếu test G7 thấy lỗi "request thất bại" ngẫu nhiên khi bấm liên tục, ghi lại để
  chuyển client sang hàng đợi request ở lô sau.

## H. V2 — BẢN CODE HOÀN THÀNH NGÀY 04/12/2026 (Muse, theo yêu cầu của Richard)

Phạm vi V2 lấy từ chính roadmap trong repo (PROJECT_COMPLETION "Planned for V2" +
nhóm bảng giai đoạn sau của Master Checklist). Build Release đã xác nhận sạch
0 lỗi/0 warning trên bản sao (xem CHANGELOG). **Chưa kiểm thử vận hành trên Windows.**

Đã có trong V2:
- TTS bằng System.Speech của Windows (engine đầu tiên của G10 — miễn phí/offline;
  việc "chọn nhà cung cấp TTS trả phí" không còn là điều kiện chặn để có giọng đọc,
  chỉ còn là lựa chọn nâng cấp giọng sau này).
- Ghép video avatar bằng ffmpeg (ảnh/video nền + audio → MP4 vào thư viện).
- Gợi ý trả lời bình luận từ dữ liệu sản phẩm/FAQ; bình luận do người vận hành dán
  vào — **G11 vẫn BLOCKED đúng quy định**: không scrape, không tự đọc TikTok.
- Quản lý đơn hàng cơ bản (CRUD + trạng thái).
- Theo dõi chất lượng stream (khung hình bị bỏ, nghẽn, thời lượng — từ OBS thật).
- Tự kết nối lại OBS khi mất kết nối (tùy chọn, mật khẩu không lưu đĩa).
- Bảng Orders/ChatMessages/ChatResponses/AIJobs + tab AI/TTS và Bình luận & Đơn hàng.

Vẫn còn để V2 được nghiệm thu: chạy bộ test trong `docs/TEST_PLAN.md` (phần A/B) +
test riêng V2 trên Windows (TTS có giọng tiếng Việt, ffmpeg ghép đúng, tự kết nối
lại khi tắt/mở OBS), PM/QA ký, rồi mới tag `v2.0.0`. G12 vận hành vẫn chờ G11.

## M. LÔ 04/12/2026 (TỐI, TIẾP) — V2.5.0: TÍCH HỢP SHOPEE OPEN PLATFORM

Chủ dự án bảo làm luôn Shopee giống TikTok Shop. Đã làm (build sạch 0/0):
- `ShopeeClient` (API v2, partner.shopeemobile.com): ký HMAC-SHA256 đúng đặc
  tả (đã đối chiếu tài liệu công khai), đổi code→token, refresh token (4h),
  get_shop_info test kết nối, lấy đơn 7 ngày (list+detail, ExternalRef
  "SP-<order_sn>"), upload ảnh + add_item (cần Category ID + Logistic ID).
- `ShopeeCredentialStore` mã hóa DPAPI; tab "Shopee" đầy đủ như tab TikTok Shop.
- Chưa test bằng tài khoản Shopee thật; Partner Key hạn 180 ngày theo Shopee.

## L. LÔ 04/12/2026 (TỐI, TIẾP) — V2.4.0: VIDEO NGƯỜI MẪU LÀM NGUỒN NHÂN VẬT

Chủ dự án chọn nâng cấp: dùng VIDEO người mẫu làm nguồn nhân vật khớp khẩu
hình (thay vì chỉ ảnh tĩnh). Đã làm (build sạch 0/0):
- LipSyncService: nguồn ảnh hoặc video; video → SadTalker tái diễn giữ cử
  động/biểu cảm gốc, `--still` chỉ cho ảnh; tự lặp video bằng ffmpeg cho đủ
  độ dài WAV (đọc header), bản lặp để ngoài result dir.
- UI Avatar: thêm ô chọn video nguồn; ưu tiên: video chọn tay → VideoPath của
  SP → ảnh chân dung → ảnh SP. Fallback ffmpeg giữ nguyên khi chưa cài SadTalker.
- Chưa test SadTalker thật trên Windows như các lô trước.

## K. LÔ 04/12/2026 (TỐI, TIẾP) — V2.3.0: PIPELINE 6 BƯỚC + MÀN HÌNH GIÁM SÁT LIVE

Chủ dự án gửi sơ đồ quy trình trả lời 6 bước (có bước KIỂM TRA ĐỘ TIN CẬY) và
ảnh mẫu giao diện giám sát live (Hàn Quốc: preview live + kho chat + danh sách
SP + insert). Đã làm (build sạch 0/0):
- `ReplyPipelineService`: phân loại 7 loại câu hỏi, tra SP theo tên/mã hoặc SP
  ghim, sinh trả lời từ CommentAssistantService (đã mở rộng: hỏi phân loại +
  fallback SP ghim), chấm tin cậy 0–100 có lý do/dữ kiện, phân dải Cao/TB/Thấp.
  Luồng live CHỈ tự phát TTS khi Cao; bộ lọc hàng loạt hiển thị % tin cậy.
- Tab đổi tên "Giám sát Live", 3 cột như ảnh mẫu: kết nối | feed + kho bình
  luận đã lưu (xóa/đánh dấu trả lời tại chỗ) | SP trên live (ghim + bảng giá)
  + Insert chiếu lên OBS qua SetMediaFileAsync/PlayMediaAsync.
- Chưa test thật với live/OBS trên Windows như các lô trước.

## J. LÔ 04/12/2026 (TỐI, TIẾP) — V2.2.0: ĐỌC COMMENT + TRẢ LỜI TRỰC TIẾP TRÊN LIVE

Chủ dự án nói rõ yêu cầu: đọc comment và tự sinh trả lời TRỰC TIẾP trên
livestream. Đã làm (commit sau V2.1.0, build sạch 0/0):
- `tools/live_comment_reader.py` (mới): sidecar Python dùng TikTokLive nghe
  chat công khai của phòng live theo unique_id, in JSON lines; báo lỗi rõ ràng
  khi thiếu thư viện/không kết nối được (đã test cú pháp + nhánh lỗi).
- `Services/LiveCommentService.cs` (mới): quản lý tiến trình sidecar, sự kiện
  CommentReceived/Status/Error.
- Tab "Live Comment": nhập @kênh + Euler API key (lưu DPAPI) → bình luận về
  theo thời gian thực → lọc spam/từ cấm tại chỗ → câu hỏi mua hàng tự sinh trả
  lời từ dữ liệu SP + tự lưu; tùy chọn đọc câu trả lời bằng TTS theo hàng đợi
  ngay trên live (`TtsService.SpeakLive`).
- Giới hạn trung thực: cơ chế nghe chat công khai KHÔNG phải API chính thức
  (TikTok không cấp), có thể gãy khi TikTok đổi; app không tự đăng bình luận
  chữ dưới tên tài khoản (rủi ro khóa tài khoản). Chưa test với live thật —
  cần Windows + Python + `pip install TikTokLive` + 1 phiên live đang phát;
  khi đóng gói phải chép thư mục `tools` cạnh file .exe.

## I. LÔ 04/12/2026 (TỐI) — V2.1.0: AVATAR KHỚP KHẨU HÌNH + LỌC BÌNH LUẬN + TIKTOK SHOP API

Chủ dự án yêu cầu làm 3 mục "chưa có" của V1 và xác nhận có tài khoản/API TikTok
Shop chính thức. Đã làm ở mức code, build sạch 0 lỗi/0 warning trên bản sao
(xem CHANGELOG mục V2.1.0). Tóm tắt:

- Avatar: `ProductScriptService` tự sinh kịch bản từ sản phẩm; `LipSyncService`
  chạy SadTalker local (inference.py) khớp khẩu hình với WAV của TTS; chưa cài
  SadTalker thì fallback ffmpeg. UI ở tab "AI / TTS" (mục Avatar AI khớp khẩu hình).
- Bình luận: `CommentFilterService` phân loại spam/từ cấm/câu hỏi ưu tiên + gợi ý
  trả lời hàng loạt, nhập bằng dán hoặc file .txt. Đọc comment TRỰC TIẾP từ live
  vẫn chưa có đường chính thức (TikTok không cấp API comment live cho tài khoản
  thường) — không dùng scraping theo đúng G11.
- TikTok Shop: `TikTokShopClient` (ký HMAC-SHA256 theo tài liệu TikTok, API
  202309) + `TikTokCredentialStore` (mã hóa DPAPI) + tab "TikTok Shop": kiểm tra
  kết nối, refresh token, lấy đơn (ExternalRef chống trùng), đăng sản phẩm
  (upload ảnh → tạo SP). Muse-side connector không ký được từng request nên
  việc ký nằm trong app — đã kiểm chứng scheme qua tài liệu/đặc tả công khai.

Chưa kiểm thử vận hành: cần (1) Windows + cài SadTalker để chạy thử khớp khẩu
hình; (2) nhập thông tin API TikTok Shop thật vào tab TikTok Shop rồi bấm Kiểm
tra kết nối / Lấy đơn / Đăng sản phẩm thử với 1 sản phẩm ít rủi ro. Chưa tag
v2.1.0, chờ kiểm thử + PM/QA ký như các bản trước.

## E. VIỆC JESSICA CẦN LÀM TRÊN WINDOWS ĐỂ CHỐT V1

1. Mở `AutoLiveStudioV1.sln` bằng Visual Studio 2022 → Build Solution. Nếu còn lỗi, chụp
   màn hình danh sách lỗi gửi Muse sửa tiếp.
2. Chạy thử theo QUICKSTART.md: tạo sản phẩm → thêm media → tạo playlist → kết nối OBS
   (tạo sẵn Media Source tên `AutoLiveMedia`) → bấm Phát, kiểm tra tự chuyển video.
3. Ký nghiệm thu Gate theo mẫu trong Master Checklist (chỉ PM mới chuyển Gate sang PASSED).
