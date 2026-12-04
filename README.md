# Auto Live Studio V2

## V2.5 thêm gì? (04/12/2026)
- **Shopee Open Platform**: tab Shopee — đổi mã ủy quyền lấy token, làm mới token (4 giờ), kiểm tra kết nối, lấy đơn 7 ngày gần nhất về app (chống trùng), đăng sản phẩm (tải ảnh + tạo item, cần Category ID + Logistic ID của shop). Ký HMAC-SHA256 trong app theo đặc tả Shopee v2; thông tin mã hóa DPAPI như TikTok Shop.

## V2.2 thêm gì? (04/12/2026)
- **Đọc comment + trả lời trực tiếp trên livestream**: tab Live Comment — app nghe bình luận TikTok LIVE theo thời gian thực (script `tools/live_comment_reader.py`, thư viện TikTokLive, luồng chat công khai), tự lọc spam/từ cấm, tự soạn trả lời cho câu hỏi mua hàng từ dữ liệu sản phẩm và **đọc câu trả lời lên live bằng giọng TTS** (kiểu host AI). Cần Python + `pip install TikTokLive` trên máy; Euler Stream API key miễn phí nếu TikTok yêu cầu chữ ký kết nối. Lưu ý: đây không phải API chính thức của TikTok và app không tự đăng bình luận chữ dưới tên tài khoản.

## V2.1 thêm gì? (04/12/2026)
- **Avatar AI khớp khẩu hình từ sản phẩm**: chọn sản phẩm → app tự viết kịch bản giới thiệu → đọc TTS → khớp khẩu hình bằng SadTalker cài trên máy (miễn phí, local); chưa cài SadTalker thì ghép ffmpeg thường.
- **Lọc bình luận hàng loạt**: dán/nhập file bình luận → tự ẩn spam + từ cấm, xếp câu hỏi mua hàng lên đầu kèm gợi ý trả lời từ dữ liệu sản phẩm.
- **TikTok Shop API chính thức**: tab TikTok Shop — kiểm tra kết nối, làm mới token, lấy đơn hàng về app (chống trùng), đăng sản phẩm lên shop (tải ảnh + tạo sản phẩm). Thông tin API được mã hóa DPAPI trên máy; app tự ký HMAC-SHA256 từng request theo đặc tả TikTok.

## V2 thêm gì so với V1?
- **Tạo giọng đọc (TTS)** từ kịch bản bằng giọng nói có sẵn trong Windows — miễn phí, offline, không cần API key (cài voice tiếng Việt trong Windows Settings > Speech để đọc tiếng Việt). File WAV tự vào thư viện media.
- **Ghép video avatar**: hình/video nền + file giọng đọc → MP4 hoàn chỉnh bằng ffmpeg, dùng ngay trong playlist/OBS.
- **Bình luận & đơn hàng**: dán bình luận khán giả vào để nhận gợi ý trả lời từ dữ liệu sản phẩm của shop (ứng dụng không tự đọc TikTok), lưu lịch sử trả lời; quản lý đơn hàng theo trạng thái.
- **Chất lượng stream**: xem thời lượng phát, % khung hình bị bỏ, % nghẽn ngay trong tab Cấu hình.
- **Tự kết nối lại OBS** khi mất kết nối (tùy chọn ở tab Cấu hình).

Ứng dụng Windows WPF (.NET 8) để quản lý sản phẩm, kịch bản, thư viện media và điều khiển OBS Studio qua OBS WebSocket v5.

## V1 làm được gì?
- Tạo/sửa/xóa/tìm kiếm sản phẩm và lưu SQLite: mã SP (không trùng), giá bán, giá khuyến mãi, đặc điểm nổi bật, màu/size, ảnh, video, link, trạng thái đang bán/ngừng bán + lọc theo trạng thái.
- Lưu kịch bản livestream, chia kịch bản thành nhiều đoạn có thứ tự, gắn sản phẩm liên quan, trạng thái nháp/đã duyệt, xem trước toàn bộ kịch bản.
- Lưu danh sách file video/âm thanh/ảnh, hiển thị thời lượng + dung lượng, cảnh báo file bị di chuyển/mất, xem trước media ngay trong ứng dụng.
- Chọn video avatar MP4, nạp vào OBS Media Source.
- Kết nối OBS WebSocket v5 và gửi lệnh StartStream/StopStream; mỗi lần live được ghi thành một LiveSession trong database.
- Sao lưu / khôi phục database từ tab Tổng quan hoặc tab Cấu hình.
- Tab Cấu hình: địa chỉ OBS, tên Media Source, video dự phòng khi media lỗi (playlist tự phát video này thay vì để màn hình đen), kiểm tra trạng thái stream và danh sách Scene của OBS; trạng thái stream tự kiểm tra mỗi 5 giây, mất kết nối OBS được báo ngay.
- Ghi log tại `%LOCALAPPDATA%\AutoLiveStudio\Logs` và trong bảng SystemLogs; cấu hình OBS (trừ mật khẩu) được lưu trong bảng AppSettings.
- Đóng gói: chạy `scripts\build-release.ps1` trên Windows để build Release + publish; kế hoạch kiểm thử đầy đủ ở `docs\TEST_PLAN.md`.

## Chưa có / giới hạn hiện tại
- Đã có ở V2/V2.1: giọng nói TTS, avatar khớp khẩu hình (SadTalker local), lọc + gợi ý trả lời bình luận, đăng sản phẩm + lấy đơn qua TikTok Shop API chính thức.
- Chưa tự ĐỌC bình luận trực tiếp từ live TikTok và chưa tự GỬI trả lời lên TikTok: TikTok không cấp API bình luận live chính thức cho tài khoản thường; app chỉ lọc/gợi ý để người vận hành trả lời (không scraping).
- Chưa tự cấp quyền RTMP/Stream Key cho TikTok. Những quyền này phải do TikTok cấp cho tài khoản.

## Yêu cầu
- Windows 10/11 64-bit.
- .NET 8 SDK (hoặc Visual Studio 2022 với workload .NET desktop development).
- OBS Studio phiên bản có OBS WebSocket v5 (OBS 28 trở lên thường tích hợp sẵn).

## Cài đặt và chạy
1. Cài Visual Studio 2022, chọn workload **.NET desktop development** và .NET 8 SDK.
2. Cài OBS Studio.
3. Mở OBS -> Tools -> WebSocket Server Settings.
4. Bật **Enable WebSocket server**, đặt port `4455`, đặt mật khẩu và lưu lại.
5. Trong OBS tạo một Scene, thêm **Media Source**, đặt tên chính xác `AutoLiveMedia`.
6. Trong thuộc tính Media Source, có thể bỏ chọn Loop nếu muốn video chỉ phát một lần; ứng dụng sẽ gửi cài đặt video lặp.
7. Cấu hình đầu ra livestream trong OBS theo phương thức TikTok cấp cho tài khoản. Nếu chưa có quyền RTMP/LIVE Studio, chỉ chạy thử preview cục bộ, không thể phát công khai.
8. Mở `AutoLiveStudioV1.sln` hoặc `AutoLiveStudioV1.csproj` bằng Visual Studio.
9. Chọn Build -> Restore NuGet Packages, sau đó nhấn F5.
10. Trong ứng dụng, nhập `ws://127.0.0.1:4455`, mật khẩu WebSocket, tên input `AutoLiveMedia`, bấm Kết nối OBS.
11. Chọn video avatar MP4, bấm **Nạp video vào OBS**, kiểm tra preview và âm thanh.
12. Chỉ bấm **BẮT ĐẦU LIVE** sau khi đã cấu hình đúng đầu ra và được TikTok cấp quyền phát.

## Chạy bằng CLI
Mở PowerShell tại thư mục dự án:

```powershell
dotnet restore
dotnet build -c Release
dotnet run
```

## Cấu hình TikTok
- Không có quyền phát RTMP thì không thể dùng OBS để phát RTMP lên TikTok chỉ bằng phần mềm này.
- Nếu tài khoản được cấp TikTok LIVE Studio nhưng không có Stream Key, cần kiểm tra khả năng phát qua quy trình LIVE Studio được TikTok hỗ trợ; V1 hiện điều khiển OBS, không tự động điều khiển giao diện LIVE Studio.
- Không dùng cookie/session scraping hoặc công cụ không chính thức để vượt quyền nền tảng.

## Cấu trúc
- `MainWindow.xaml`: giao diện.
- `MainWindow.xaml.cs`: xử lý thao tác giao diện.
- `Data/AppDatabase.cs`: SQLite.
- `Services/ObsWebSocketClient.cs`: OBS WebSocket v5.
- `Models/`: model sản phẩm và media.

## Ghi chú kỹ thuật
V1 là bản nền tảng có thể chạy để kiểm tra pipeline OBS và dữ liệu. Trước khi dùng thương mại cần bổ sung kiểm thử mất mạng, kiểm tra trạng thái stream bằng GetStreamStatus định kỳ, hàng đợi media, quản lý lỗi, mã hóa thông tin nhạy cảm và kiểm soát thao tác dừng khẩn cấp.
