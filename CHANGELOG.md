# CHANGELOG — Auto Live Studio

## 04/12/2026 — V2.5.0 (bản code, chờ kiểm thử vận hành trên Windows)
Theo yêu cầu của chủ dự án: tích hợp Shopee API giống TikTok Shop.
- **Tab "Shopee":** client Shopee Open Platform API v2 (`ShopeeClient`) viết
  theo đặc tả chính thức: host partner.shopeemobile.com; ký HMAC-SHA256
  (partner_key) trên chuỗi partner_id + path + timestamp (+ access_token +
  shop_id với API cấp shop), ký local trong app. Có đủ: **đổi mã ủy quyền
  (code) lấy token** (`/api/v2/auth/token/get`), **làm mới access token**
  (hạn 4 giờ, `/api/v2/auth/access_token/get`), **kiểm tra kết nối**
  (get_shop_info), **lấy đơn 7 ngày gần nhất** (get_order_list +
  get_order_detail; chống trùng bằng ExternalRef "SP-<order_sn>", ánh xạ
  trạng thái Shopee → app), **đăng sản phẩm** (upload_image → add_item; cần
  Category ID + Logistic ID của shop, giá hiệu lực, VND).
- Thông tin Shopee được mã hóa DPAPI như TikTok Shop (`ShopeeCredentialStore`).
  Partner Key hạn 180 ngày theo quy định Shopee — hết hạn phải reset ở Console.
- Khác biệt cần biết: token Shopee chỉ sống 4 giờ (TikTok 7 ngày) nên app có
  sẵn nút làm mới; đăng SP Shopee bắt buộc kênh vận chuyển (Logistic ID).
- Build Release: **0 Warning, 0 Error**; handler XAML khớp đủ. Chưa kiểm thử
  bằng tài khoản Shopee thật (cần Partner ID/Key + shop đã ủy quyền).

## 04/12/2026 — V2.4.0 (bản code, chờ kiểm thử vận hành trên Windows)
Theo yêu cầu của chủ dự án: dùng VIDEO người mẫu làm nguồn nhân vật khớp khẩu hình.
- `LipSyncService.Generate` nhận nguồn là **ảnh hoặc video**: nguồn video được
  SadTalker tái diễn — nhân vật giữ nguyên cử động đầu/biểu cảm của video gốc,
  chỉ thay khẩu hình theo giọng đọc mới. Cờ `--still` chỉ áp cho ảnh tĩnh.
- Video nguồn ngắn hơn đoạn đọc sẽ được **tự lặp bằng ffmpeg** cho đủ độ dài
  audio (độ dài WAV đọc từ header file); bản lặp lưu ngoài thư mục kết quả để
  không lẫn với file SadTalker xuất ra. Không có ffmpeg thì dùng video gốc.
- UI mục Avatar thêm ô "Video người mẫu làm nguồn nhân vật" + nút chọn video;
  thứ tự ưu tiên nguồn: video chọn tay → video của sản phẩm (VideoPath) → ảnh
  chân dung → ảnh sản phẩm. Nguồn video mà chưa cài SadTalker thì fallback
  ghép ffmpeg như trước (không khớp môi, có ghi rõ trong nhật ký).
- Build Release: **0 Warning, 0 Error**; handler XAML khớp đủ. Chưa kiểm thử
  SadTalker với video nguồn thật trên Windows (cần cài SadTalker + máy có
  GPU/CPU đủ mạnh; video nguồn nên rõ mặt, nhìn gần thẳng).

## 04/12/2026 — V2.3.0 (bản code, chờ kiểm thử vận hành trên Windows)
Theo sơ đồ quy trình của chủ dự án + ảnh mẫu giao diện giám sát live Hàn Quốc:
- **Pipeline trả lời 6 bước** (`ReplyPipelineService`): Nhận bình luận → Phân
  loại câu hỏi (giá/tồn kho/phân loại/ship/cách đặt hàng/thông tin SP/chào hỏi;
  spam + từ cấm dừng ở cổng) → Tra cứu dữ liệu sản phẩm (SP nhắc tên/mã trong
  bình luận, không có thì theo SP đang ghim trên live) → Tạo câu trả lời chỉ từ
  dữ liệu SP → **Kiểm tra độ tin cậy** chấm 0–100 kèm lý do + dữ kiện đã dùng
  (khớp tên SP +35, ghim +20, có giá +25, có phân loại +25, có FAQ +20; trả lời
  dạng hỏi-lại bị chặn trần 40; ship chỉ +5 vì chưa có dữ liệu theo khu vực) →
  Phản hồi theo dải: **Cao ≥70%** được tự đọc lên live; **Trung bình 45–69%**
  hiện chờ duyệt; **Thấp <45%** vào hàng đợi trả lời tay kèm lý do.
  Bộ lọc hàng loạt và luồng live đều chạy qua pipeline này; chi tiết độ tin cậy
  hiện trong tab Bình luận.
- **Tab "Giám sát Live"** (đổi tên từ Live Comment, bố cục 3 cột theo ảnh mẫu):
  cột trái kết nối + quy trình; cột giữa feed bình luận trực tiếp và **kho bình
  luận đã lưu** (xóa/đánh dấu đã trả lời ngay trong tab, thêm
  `AppDatabase.DeleteChatMessage`); cột phải **sản phẩm trên live** (ghim 1 SP
  đang giới thiệu + bảng giá/trạng thái) và **Insert**: chọn media trong thư
  viện → chiếu ngay lên Media Source của OBS (SetMediaFile + Play).
- Build Release: **0 Warning, 0 Error**; toàn bộ handler XAML khớp code-behind.
  Chưa kiểm thử với phòng live/OBS thật trên Windows.

## 04/12/2026 — V2.2.0 (bản code, chờ kiểm thử vận hành trên Windows)
Theo yêu cầu của chủ dự án: "Đọc comment tự sinh trả lời TRỰC TIẾP trên livestream".
- **Tab "Live Comment":** đọc bình luận TikTok LIVE theo thời gian thực bằng
  script đi kèm `tools/live_comment_reader.py` (thư viện TikTokLive, nghe luồng
  chat công khai của phòng live — cơ chế các tool đọc chat cho streamer vẫn
  dùng; chỉ đọc, không đăng nhập, không cookie). App quản lý tiến trình script,
  nhận từng bình luận qua JSON lines (`LiveCommentService`).
- Mỗi bình luận về tới app được **lọc ngay** (spam/từ cấm → ẩn khỏi hàng đợi)
  và **tự sinh câu trả lời** từ dữ liệu sản phẩm nếu là câu hỏi mua hàng; câu
  hỏi được tự lưu vào danh sách bình luận. Nếu bật "Tự đọc câu trả lời", app
  **đọc câu trả lời lên live bằng TTS theo hàng đợi** (kiểu host AI trả lời
  trực tiếp trên sóng) — dùng `TtsService.SpeakLive` mới.
- Euler Stream API key (ký kết nối webcast, miễn phí) nhập trong tab, lưu mã
  hóa DPAPI như thông tin TikTok Shop.
- **Giới hạn nói thẳng:** đây KHÔNG phải API chính thức của TikTok (TikTok
  không cấp API comment live cho tài khoản thường) — TikTok đổi cơ chế là có
  thể gãy, cần cập nhật thư viện. App KHÔNG tự đăng bình luận chữ dưới tên tài
  khoản (cần tự động hóa phiên đăng nhập — rủi ro khóa tài khoản); "trả lời
  trực tiếp" ở đây là trả lời bằng GIỌNG ĐỌC trên live + hiển thị để người
  vận hành gửi nếu muốn.
- Build Release: **0 Warning, 0 Error**; script Python đã kiểm tra cú pháp và
  hành vi báo lỗi khi thiếu thư viện. Chưa kiểm thử với phòng live thật (cần
  Windows + Python + TikTokLive + một phiên live đang phát).

## 04/12/2026 — V2.1.0 (bản code, chờ kiểm thử vận hành trên Windows)
Theo yêu cầu của chủ dự án ngày 04/12/2026 — làm nốt 3 mục "chưa có" của V1:
- **Avatar AI khớp khẩu hình từ sản phẩm:** chọn sản phẩm → app TỰ VIẾT kịch bản
  giới thiệu từ dữ liệu sản phẩm (điểm nổi bật theo thông tin người bán, giá kèm
  ghi chú "giá tại thời điểm giới thiệu", phân loại, CTA) và lưu vào tab Kịch bản
  → đọc bằng TTS → khớp khẩu hình bằng SadTalker cài local trên máy (miễn phí,
  mã nguồn mở; app gọi inference.py như cách gọi ffmpeg). Chưa cài SadTalker thì
  tự fallback ghép ffmpeg (không khớp môi) để vẫn có video. Ảnh chân dung: chọn
  riêng hoặc dùng ảnh sản phẩm.
- **Lọc bình luận + gợi ý trả lời hàng loạt:** dán/nhập file danh sách bình luận →
  tự phân loại: spam (link/số điện thoại/từ khóa spam/lặp ký tự) và từ cấm (danh
  sách người dùng tự đặt) bị xếp cuối để ẩn; câu hỏi mua hàng (giá/còn hàng/size/
  ship/đặt hàng...) xếp đầu kèm gợi ý trả lời từ dữ liệu sản phẩm; lưu các câu hỏi
  vào danh sách bình luận để trả lời dần. Vẫn đúng G11: KHÔNG scrape TikTok —
  bình luận được đưa vào app bằng dán tay/file; TikTok chưa có API đọc comment
  live chính thức cho tài khoản thường.
- **TikTok Shop API chính thức (mở khóa phần Shop của G11):** tab "TikTok Shop" —
  client Open API 202309 viết theo tài liệu chính thức của TikTok: ký
  HMAC-SHA256 từng request (ký local trong app), access token ở header
  x-tts-access-token, shop_cipher theo shop. Có: kiểm tra kết nối (Get Authorized
  Shops), làm mới access token bằng refresh token, LẤY ĐƠN về app (chống trùng
  bằng Orders.ExternalRef "TT-<id>", ánh xạ trạng thái TikTok → trạng thái app),
  ĐĂNG SẢN PHẨM (tải ảnh lên trước rồi tạo sản phẩm, giá hiệu lực, VND, category
  ID + warehouse ID do người dùng nhập). Thông tin API được MÃ HÓA bằng Windows
  DPAPI (CurrentUser) khi lưu — không lưu chữ thường, không ghi log.
  Lưu ý: tính năng Muse-side connector KHÔNG dùng được cho TikTok Shop vì API
  này ký từng request (signed request) — việc ký phải làm trong app trên máy
  người dùng, đúng kiến trúc đã triển khai.
- Thêm cột Orders.ExternalRef (migration tại chỗ), gói NuGet
  System.Security.Cryptography.ProtectedData 8.0.0. Version 2.1.0.
- Build Release xác nhận: **0 Warning, 0 Error** (.NET SDK 8.0.428,
  EnableWindowsTargeting); toàn bộ handler XAML khớp code-behind.
- Chưa kiểm thử vận hành: cần Windows + SadTalker thật cho khớp khẩu hình, và
  thông tin API TikTok Shop thật (app key/secret/token/shop cipher) để gọi thử.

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
