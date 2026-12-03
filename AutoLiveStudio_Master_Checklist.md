# AUTO LIVE STUDIO --- MASTER CHECKLIST TRIỂN KHAI

**Phiên bản tài liệu:** 1.0\
**Ngày lập:** 03/12/2026\
**Mục tiêu:** Xây dựng Auto Live Studio cho **một tài khoản TikTok**,
chạy trên Windows, giao diện WPF/.NET 8, điều khiển OBS, phát video
avatar AI đã tạo sẵn và từng bước bổ sung AI/TTS/tương tác.

> **Nguyên tắc xây nhà:** Hoàn thành móng mới xây tầng 1; hoàn thành
> tầng 1 mới xây tầng 2. Không chuyển công đoạn khi chưa đạt tiêu chí
> nghiệm thu và chưa có người xác nhận. Mỗi công việc có một người chịu
> trách nhiệm chính, dù có nhiều người cùng tham gia.

------------------------------------------------------------------------

# 0. QUY ƯỚC QUẢN LÝ DỰ ÁN

## 0.1. Quy tắc trạng thái

Dùng đúng các trạng thái sau cho từng đầu việc:

-   `[ ] TODO` --- Chưa bắt đầu.
-   `[~] DOING` --- Đang thực hiện.
-   `[?] BLOCKED` --- Bị chặn, phải ghi rõ lý do và người cần hỗ trợ.
-   `[x] DONE` --- Đã hoàn thành và có bằng chứng.
-   `[!] REJECTED` --- Không đạt nghiệm thu, phải sửa.

**Không đánh dấu DONE chỉ vì đã viết code.** Chỉ đánh dấu DONE khi đã
chạy thử, đạt tiêu chí và lưu bằng chứng.

## 0.2. Quy tắc chia việc khi nhiều người cùng làm

1.  Mỗi task chỉ có **một Owner** chịu trách nhiệm cuối cùng.
2.  Có thể có nhiều người hỗ trợ, nhưng không được có hai Owner.
3.  Người làm phải ghi rõ file/thư mục được phép sửa.
4.  Không tự ý sửa cấu trúc database, tên API, model dùng chung hoặc cấu
    hình build nếu chưa báo người phụ trách kiến trúc.
5.  Trước khi sửa code phải cập nhật nhánh mới nhất.
6.  Mỗi thay đổi phải có commit riêng, nội dung commit dễ hiểu.
7.  Không commit mật khẩu OBS, API key, Stream Key, cookie hoặc dữ liệu
    tài khoản.
8.  Không ghi đè công việc của người khác. Nếu xung đột file, dừng và
    thống nhất trước.
9.  Mỗi task phải có: đầu vào, đầu ra, tiêu chí nghiệm thu, bằng chứng.
10. Chỉ Trưởng dự án hoặc người được ủy quyền mới được chuyển Gate sang
    PASSED.

## 0.3. Mẫu khai báo người thực hiện

Sao chép mẫu này cho từng task:

``` text
Task ID:
Tên công việc:
Owner:
Người hỗ trợ:
Ngày bắt đầu:
Ngày dự kiến xong:
Phụ thuộc Task:
File/thư mục được phép sửa:
Đầu vào:
Đầu ra cần bàn giao:
Cách kiểm thử:
Kết quả kiểm thử:
Link commit / ảnh / video bằng chứng:
Trạng thái: TODO / DOING / BLOCKED / DONE / REJECTED
Người nghiệm thu:
```

## 0.4. Cơ chế nghiệm thu Gate

Mỗi giai đoạn có một Gate. Muốn qua Gate phải:

-   Tất cả task bắt buộc đã DONE.
-   Không còn lỗi nghiêm trọng (Blocker/Critical).
-   Có hướng dẫn chạy lại từ máy sạch.
-   Có bằng chứng kiểm thử.
-   Người nghiệm thu ký xác nhận.

``` text
GATE: __________________________
Ngày nghiệm thu: _______________
Người nghiệm thu: ______________
Task bắt buộc đã DONE: ____ / ____
Lỗi còn tồn tại: _________________
Bằng chứng: _____________________
Kết luận: PASS / FAIL
Nếu FAIL, các task phải sửa: ______
```

------------------------------------------------------------------------

# 1. TỔNG QUAN PHẠM VI VÀ ĐÍCH ĐẾN

## 1.1. Phạm vi V1

V1 là phần mềm Windows để quản lý dữ liệu bán hàng cơ bản, thư viện
media và điều khiển OBS.

### V1 phải làm được

-   [ ] Mở được ứng dụng WPF trên Windows 10/11 64-bit.
-   [ ] Chạy trên .NET 8.
-   [ ] Tạo, sửa, xóa và lưu sản phẩm vào SQLite.
-   [ ] Tạo và lưu kịch bản livestream.
-   [ ] Quản lý đường dẫn video/âm thanh/hình ảnh.
-   [ ] Kết nối OBS qua OBS WebSocket v5.
-   [ ] Chọn video avatar MP4 và nạp vào Media Source của OBS.
-   [ ] Kiểm tra hình ảnh và âm thanh ở OBS Preview.
-   [ ] Gửi lệnh bắt đầu/dừng stream qua OBS khi OBS đã cấu hình đầu ra
    hợp lệ.
-   [ ] Ghi log và hiển thị lỗi cơ bản.
-   [ ] Có hướng dẫn cài đặt, cấu hình và chạy thử.

### Chưa thuộc V1

-   [ ] Tự tạo avatar AI từ văn bản.
-   [ ] Tự tạo giọng đọc TTS.
-   [ ] Tự động đồng bộ khẩu hình avatar.
-   [ ] Tự đọc và trả lời bình luận TikTok.
-   [ ] Tự lấy đơn hàng/doanh thu TikTok Shop.
-   [ ] Tự xin hoặc vượt quyền livestream/RTMP.
-   [ ] Tự động thao tác tài khoản bằng cookie/session không chính thức.

Các phần trên chỉ được triển khai ở giai đoạn sau, sau khi xác định
API/quyền truy cập hợp lệ và có Gate riêng.

## 1.2. Tiêu chí sản phẩm cuối của V1

Một người mới cài máy có thể làm theo tài liệu để:

1.  Cài ứng dụng và OBS.
2.  Tạo Scene và Media Source theo hướng dẫn.
3.  Kết nối ứng dụng với OBS.
4.  Chọn video avatar.
5.  Xem video và nghe âm thanh trong OBS.
6.  Thử phát cục bộ/recording.
7.  Nếu tài khoản TikTok có quyền và cấu hình phát hợp lệ, thực hiện
    buổi live thử có giám sát.
8.  Dừng phát an toàn và xem log.

**Lưu ý:** Có thể nghiệm thu phần mềm điều khiển OBS độc lập với quyền
TikTok. Không được tuyên bố phát TikTok thành công nếu tài khoản chưa
được cấp quyền hoặc chưa có phương thức phát được TikTok hỗ trợ.

------------------------------------------------------------------------

# 2. PHÂN VAI NHÂN SỰ

Có thể một người kiêm nhiều vai trò, nhưng phải chỉ định rõ Owner cho
từng nhóm.

  -----------------------------------------------------------------------
  Vai trò                 Trách nhiệm             Bàn giao
  ----------------------- ----------------------- -----------------------
  PM -- Trưởng dự án      Chia việc, quản lý tiến Bảng tiến độ, biên bản
                          độ, xử lý phụ thuộc,    Gate
                          duyệt Gate              

  SA -- Kiến trúc         Chốt kiến trúc, model,  Tài liệu thiết kế
                          luồng dữ liệu, quy ước  
                          code                    

  UI -- WPF               Màn hình, điều hướng,   XAML và
                          trạng thái giao diện    code-behind/ViewModel

  DB -- Database          SQLite, schema,         Database và script
                          migration, backup       

  OBS -- Tích hợp OBS     WebSocket, Media        OBS service và kiểm thử
                          Source, stream status   

  MEDIA -- Media          Chuẩn hóa video, âm     Bộ media mẫu và quy
                          thanh, playlist         chuẩn

  QA -- Kiểm thử          Test case, kiểm thử hồi Test report
                          quy, ghi lỗi            

  DEVOPS -- Đóng gói      Build Release, cấu      Bộ cài và hướng dẫn
                          hình, installer, tài    
                          liệu cài                
  -----------------------------------------------------------------------

## 2.1. Ma trận quyền sửa file

  Khu vực                 Owner chính   Người khác muốn sửa
  ----------------------- ------------- -----------------------------
  `Models/`               SA/DB         Phải thống nhất model trước
  `Data/`                 DB            Không sửa đồng thời
  `Services/Obs*`         OBS           Báo OBS Owner
  `MainWindow.xaml`       UI            Chỉ UI Owner merge
  `MainWindow.xaml.cs`    UI            Chỉ UI Owner merge
  `App.xaml`, `.csproj`   SA/DEVOPS     Phải thông báo toàn nhóm
  `Tests/`                QA            Dev được bổ sung test
  `README.md`, tài liệu   PM/DEVOPS     Dùng Pull Request

------------------------------------------------------------------------

# 3. CẤU TRÚC SOURCE CODE MỤC TIÊU

Cấu trúc dưới đây là cấu trúc mục tiêu để mở rộng. Không cần tạo tất cả
thư mục ngay ngày đầu; chỉ tạo khi Gate tương ứng yêu cầu.

``` text
AutoLiveStudio/
│
├── AutoLiveStudio.sln
├── README.md
├── CHANGELOG.md
├── .gitignore
│
├── src/
│   └── AutoLiveStudio.App/
│       ├── App.xaml
│       ├── MainWindow.xaml
│       ├── Views/
│       ├── ViewModels/
│       ├── Models/
│       ├── Services/
│       ├── Data/
│       ├── Controls/
│       └── Resources/
│
├── tests/
│   ├── AutoLiveStudio.UnitTests/
│   └── AutoLiveStudio.IntegrationTests/
│
├── docs/
│   ├── ARCHITECTURE.md
│   ├── DATABASE.md
│   ├── OBS_SETUP.md
│   ├── TEST_PLAN.md
│   └── RELEASE_NOTES.md
│
├── media-samples/
│   ├── video/
│   ├── audio/
│   └── images/
│
└── scripts/
    ├── build-release.ps1
    └── backup-database.ps1
```

## 3.1. Quy ước code

-   Namespace thống nhất: `AutoLiveStudio...`
-   Tên class/property/method bằng tiếng Anh, dễ tìm kiếm.
-   Giao diện hiển thị tiếng Việt.
-   Không đặt SQL trực tiếp trong XAML.
-   Không để API key/password trong source code.
-   Không dùng đường dẫn media cố định theo máy cá nhân.
-   Mọi thao tác OBS phải đi qua service, không gọi WebSocket trực tiếp
    rải rác trong giao diện.
-   Mọi tác vụ dài phải tránh khóa UI thread.
-   Mọi lỗi phải có log và thông báo thân thiện.
-   Không nuốt exception bằng `catch { }` rỗng.

------------------------------------------------------------------------

# 4. GIAI ĐOẠN 0 --- KHỞI TẠO DỰ ÁN VÀ KHÓA PHẠM VI

**Mục tiêu:** Cả nhóm hiểu giống nhau sẽ xây cái gì, dùng công nghệ gì,
ai phụ trách phần nào.

## 4.1. Checklist

-   [ ] G0-01 --- PM lập danh sách thành viên và vai trò.
-   [ ] G0-02 --- PM chỉ định một Owner cho từng module.
-   [ ] G0-03 --- SA xác nhận Windows 10/11 64-bit.
-   [ ] G0-04 --- SA xác nhận .NET 8 WPF.
-   [ ] G0-05 --- SA xác nhận SQLite cho V1.
-   [ ] G0-06 --- OBS Owner xác nhận OBS WebSocket v5.
-   [ ] G0-07 --- PM xác nhận phạm vi V1 và danh sách chưa làm.
-   [ ] G0-08 --- PM tạo Git repository dùng chung.
-   [ ] G0-09 --- PM tạo nhánh `main`, `develop`.
-   [ ] G0-10 --- PM thống nhất cách đặt tên branch:
    `feature/G0-xx-ten-task`.
-   [ ] G0-11 --- QA tạo nơi lưu test case và bug.
-   [ ] G0-12 --- Cả nhóm đọc tài liệu này và xác nhận hiểu quy tắc.

## 4.2. Đầu ra bắt buộc

-   [ ] Danh sách nhân sự/Owner.
-   [ ] Repository Git.
-   [ ] Bảng task.
-   [ ] Phạm vi V1 đã được PM ký duyệt.
-   [ ] Không còn tranh luận chưa giải quyết về công nghệ nền tảng.

## 4.3. Gate G0 --- Được phép dựng móng

**PASS khi:** có Owner, repository, phạm vi V1, công nghệ và quy trình
làm việc rõ ràng.

Người nghiệm thu: PM + SA.

------------------------------------------------------------------------

# 5. GIAI ĐOẠN 1 --- MÓNG NHÀ: MÔI TRƯỜNG VÀ PROJECT CHẠY ĐƯỢC

**Mục tiêu:** Tạo project sạch, tất cả thành viên build được cùng một
source.

## 5.1. Cài môi trường

-   [ ] G1-01 --- Cài Visual Studio 2022 phiên bản phù hợp.
-   [ ] G1-02 --- Cài workload `.NET desktop development`.
-   [ ] G1-03 --- Cài .NET 8 SDK.
-   [ ] G1-04 --- Cài Git.
-   [ ] G1-05 --- Cài OBS Studio.
-   [ ] G1-06 --- Kiểm tra `dotnet --info`.
-   [ ] G1-07 --- Kiểm tra OBS mở được.
-   [ ] G1-08 --- Tất cả thành viên clone được repository.

## 5.2. Dựng project

-   [ ] G1-09 --- Tạo solution WPF.
-   [ ] G1-10 --- Chốt Target Framework `net8.0-windows`.
-   [ ] G1-11 --- Bật WPF và Windows Targeting phù hợp trong `.csproj`.
-   [ ] G1-12 --- Tạo `App.xaml`.
-   [ ] G1-13 --- Tạo `MainWindow.xaml`.
-   [ ] G1-14 --- Tạo cấu trúc thư mục ban đầu.
-   [ ] G1-15 --- Tạo `.gitignore`.
-   [ ] G1-16 --- Tạo README hướng dẫn chạy.
-   [ ] G1-17 --- Build Debug thành công.
-   [ ] G1-18 --- Chạy được cửa sổ ứng dụng mẫu.
-   [ ] G1-19 --- Thành viên thứ hai clone repo và build thành công trên
    máy riêng.

## 5.3. Tiêu chí nghiệm thu G1

-   [ ] Không có lỗi build.
-   [ ] Không phụ thuộc đường dẫn máy của người viết.
-   [ ] Người khác clone repo có thể build bằng hướng dẫn.
-   [ ] Cửa sổ ứng dụng mở và đóng bình thường.
-   [ ] Có ảnh/video bằng chứng.

## 5.4. Gate G1 --- Móng nhà hoàn thành

**Không bắt đầu làm module sản phẩm/OBS nếu project nền chưa qua Gate
G1.**

Người nghiệm thu: SA + QA.

------------------------------------------------------------------------

# 6. GIAI ĐOẠN 2 --- KHUNG NHÀ: THIẾT KẾ KIẾN TRÚC VÀ GIAO DIỆN

**Mục tiêu:** Thống nhất luồng phần mềm trước khi chia người code song
song.

## 6.1. Thiết kế kiến trúc

-   [ ] G2-01 --- Vẽ sơ đồ module.
-   [ ] G2-02 --- Chốt luồng `UI → Service → Database`.
-   [ ] G2-03 --- Chốt luồng `UI → OBS Service → OBS WebSocket`.
-   [ ] G2-04 --- Chốt cách xử lý tác vụ bất đồng bộ.
-   [ ] G2-05 --- Chốt cách ghi log.
-   [ ] G2-06 --- Chốt cách lưu cấu hình.
-   [ ] G2-07 --- Chốt quy tắc xử lý lỗi và thông báo.
-   [ ] G2-08 --- Chốt quy tắc đường dẫn media.
-   [ ] G2-09 --- Viết `docs/ARCHITECTURE.md`.

## 6.2. Thiết kế màn hình

Các màn hình V1:

-   [ ] G2-10 --- Dashboard.
-   [ ] G2-11 --- Quản lý sản phẩm.
-   [ ] G2-12 --- Quản lý kịch bản.
-   [ ] G2-13 --- Thư viện media.
-   [ ] G2-14 --- Điều khiển OBS/Livestream.
-   [ ] G2-15 --- Nhật ký hệ thống.
-   [ ] G2-16 --- Cấu hình.

Mỗi màn hình phải có:

-   [ ] Mục đích.
-   [ ] Các trường dữ liệu.
-   [ ] Nút thao tác.
-   [ ] Trạng thái đang tải.
-   [ ] Trạng thái không có dữ liệu.
-   [ ] Trạng thái lỗi.
-   [ ] Quy tắc kiểm tra dữ liệu đầu vào.

## 6.3. Tiêu chí nghiệm thu G2

-   [ ] Có sơ đồ kiến trúc được duyệt.
-   [ ] Có bản phác thảo tất cả màn hình V1.
-   [ ] Tên model và service được thống nhất.
-   [ ] Các module có hợp đồng đầu vào/đầu ra.
-   [ ] Không có hai nhóm tự định nghĩa cùng một model khác nhau.

## 6.4. Gate G2 --- Khung nhà hoàn thành

Người nghiệm thu: SA + UI Owner + DB Owner + OBS Owner.

------------------------------------------------------------------------

# 7. GIAI ĐOẠN 3 --- HỆ THỐNG ĐIỆN NƯỚC: DATABASE VÀ MODEL

**Mục tiêu:** Có nơi lưu dữ liệu thống nhất, không để mỗi module tự lưu
một kiểu.

## 7.1. Thiết kế dữ liệu

Các bảng tối thiểu:

-   [ ] G3-01 --- `Products`.
-   [ ] G3-02 --- `Scripts`.
-   [ ] G3-03 --- `ScriptSegments`.
-   [ ] G3-04 --- `MediaFiles`.
-   [ ] G3-05 --- `Playlists`.
-   [ ] G3-06 --- `PlaylistItems`.
-   [ ] G3-07 --- `LiveSessions`.
-   [ ] G3-08 --- `AppSettings`.
-   [ ] G3-09 --- `SystemLogs`.

Các bảng dành cho giai đoạn sau, chưa bắt buộc trong V1:

-   [ ] G3-10 --- `ChatMessages`.
-   [ ] G3-11 --- `ChatResponses`.
-   [ ] G3-12 --- `Orders`.
-   [ ] G3-13 --- `AIJobs`.

## 7.2. Quy tắc dữ liệu

-   [ ] Có khóa chính cho từng bảng.
-   [ ] Có khóa ngoại khi cần.
-   [ ] Có CreatedAt/UpdatedAt phù hợp.
-   [ ] Giá sản phẩm lưu kiểu số, không lưu chuỗi có ký hiệu tiền.
-   [ ] Đường dẫn media lưu riêng, không nhúng file video vào SQLite.
-   [ ] Có kiểm tra dữ liệu bắt buộc.
-   [ ] Có xử lý sản phẩm bị xóa nhưng vẫn được tham chiếu bởi kịch bản.
-   [ ] Có chiến lược backup database.
-   [ ] Có tài liệu schema.

## 7.3. Lập trình và kiểm thử

-   [ ] G3-14 --- Tạo `AppDatabase`.
-   [ ] G3-15 --- Tạo database khi ứng dụng chạy lần đầu.
-   [ ] G3-16 --- Tạo bảng nếu chưa tồn tại.
-   [ ] G3-17 --- Tạo repository/service cho Products.
-   [ ] G3-18 --- Tạo repository/service cho Scripts.
-   [ ] G3-19 --- Tạo repository/service cho MediaFiles.
-   [ ] G3-20 --- Test thêm/sửa/xóa/đọc sản phẩm.
-   [ ] G3-21 --- Test đóng/mở ứng dụng dữ liệu vẫn còn.
-   [ ] G3-22 --- Test database không bị khóa khi hai thao tác liên
    tiếp.
-   [ ] G3-23 --- Test backup và khôi phục.

## 7.4. Tiêu chí nghiệm thu G3

-   [ ] Dữ liệu không mất sau khi đóng ứng dụng.
-   [ ] CRUD sản phẩm đúng.
-   [ ] CRUD kịch bản đúng.
-   [ ] Media lưu đường dẫn đúng.
-   [ ] Backup/restore hoạt động.
-   [ ] Có test report.

## 7.5. Gate G3 --- Hệ thống dữ liệu hoàn thành

Người nghiệm thu: DB Owner + QA.

------------------------------------------------------------------------

# 8. GIAI ĐOẠN 4 --- XÂY TƯỜNG: MODULE QUẢN LÝ SẢN PHẨM

**Mục tiêu:** Người vận hành nhập thông tin sản phẩm một lần và dùng lại
cho kịch bản.

## 8.1. Giao diện

-   [ ] G4-01 --- Tạo màn hình danh sách sản phẩm.
-   [ ] G4-02 --- Hiển thị tên, giá, trạng thái.
-   [ ] G4-03 --- Tạo form thêm sản phẩm.
-   [ ] G4-04 --- Tạo form sửa sản phẩm.
-   [ ] G4-05 --- Tạo chức năng xóa có xác nhận.
-   [ ] G4-06 --- Tìm kiếm sản phẩm.
-   [ ] G4-07 --- Lọc sản phẩm theo trạng thái.

## 8.2. Dữ liệu sản phẩm

Thông tin tối thiểu:

-   [ ] Mã sản phẩm.
-   [ ] Tên sản phẩm.
-   [ ] Giá bán.
-   [ ] Giá khuyến mãi (nếu có).
-   [ ] Mô tả ngắn.
-   [ ] Đặc điểm nổi bật.
-   [ ] Màu sắc/size (nếu áp dụng).
-   [ ] Ảnh sản phẩm.
-   [ ] Video sản phẩm.
-   [ ] Link sản phẩm (nếu có).
-   [ ] Trạng thái đang bán/ngừng bán.

## 8.3. Kiểm thử

-   [ ] Không lưu sản phẩm thiếu tên.
-   [ ] Không lưu giá âm.
-   [ ] Không lưu mã sản phẩm trùng.
-   [ ] Sửa sản phẩm cập nhật đúng.
-   [ ] Xóa sản phẩm có cảnh báo.
-   [ ] Tìm kiếm tiếng Việt có dấu hoạt động phù hợp.
-   [ ] Đường dẫn ảnh/video không bị mất khi mở lại.

## 8.4. Gate G4

**PASS khi:** người vận hành tự tạo, sửa, tìm kiếm và lưu sản phẩm mà
không cần sửa database bằng tay.

Người nghiệm thu: Product Owner + QA.

------------------------------------------------------------------------

# 9. GIAI ĐOẠN 5 --- HOÀN THIỆN NỘI THẤT: KỊCH BẢN VÀ THƯ VIỆN MEDIA

**Mục tiêu:** Chuẩn bị được một chương trình bán hàng hoàn chỉnh trước
khi phát.

## 9.1. Module kịch bản

-   [ ] G5-01 --- Tạo màn hình danh sách kịch bản.
-   [ ] G5-02 --- Tạo kịch bản mới.
-   [ ] G5-03 --- Chọn sản phẩm liên quan.
-   [ ] G5-04 --- Chia kịch bản thành từng đoạn.
-   [ ] G5-05 --- Lưu nội dung từng đoạn.
-   [ ] G5-06 --- Sắp xếp thứ tự đoạn.
-   [ ] G5-07 --- Sửa/xóa đoạn.
-   [ ] G5-08 --- Xem trước toàn bộ kịch bản.
-   [ ] G5-09 --- Lưu trạng thái nháp/đã duyệt.

## 9.2. Module media

-   [ ] G5-10 --- Thêm video MP4.
-   [ ] G5-11 --- Thêm audio.
-   [ ] G5-12 --- Thêm ảnh.
-   [ ] G5-13 --- Kiểm tra file tồn tại.
-   [ ] G5-14 --- Hiển thị tên, loại, thời lượng nếu đọc được.
-   [ ] G5-15 --- Xem trước video.
-   [ ] G5-16 --- Xóa media khỏi thư viện mà không xóa nhầm file gốc.
-   [ ] G5-17 --- Cảnh báo khi file bị di chuyển/mất.
-   [ ] G5-18 --- Chuẩn hóa quy tắc đặt tên file.

## 9.3. Chuẩn video đầu vào

Mỗi file mẫu phải ghi:

-   Độ phân giải.
-   Tỷ lệ khung hình.
-   FPS.
-   Codec video.
-   Codec audio.
-   Thời lượng.
-   Dung lượng.
-   Có tiếng/không tiếng.
-   Kết quả phát thử trên OBS.

Không tự động giả định mọi video đều tương thích. QA phải kiểm tra file
mẫu thực tế.

## 9.4. Gate G5

-   [ ] Tạo được một kịch bản có nhiều đoạn.
-   [ ] Gắn được sản phẩm.
-   [ ] Thêm được video/audio.
-   [ ] Đóng mở ứng dụng không mất dữ liệu.
-   [ ] Có một bộ dữ liệu demo được duyệt.

Người nghiệm thu: Content/Media Owner + QA.

------------------------------------------------------------------------

# 10. GIAI ĐOẠN 6 --- LẮP CỬA VÀ THIẾT BỊ: TÍCH HỢP OBS

**Mục tiêu:** Ứng dụng giao tiếp được với OBS, nạp video và điều khiển
stream.

## 10.1. Chuẩn bị OBS

-   [ ] G6-01 --- Cài OBS Studio.
-   [ ] G6-02 --- Mở OBS và xác nhận phiên bản.
-   [ ] G6-03 --- Tạo Scene `AutoLiveScene`.
-   [ ] G6-04 --- Tạo Media Source tên `AutoLiveMedia`.
-   [ ] G6-05 --- Kiểm tra Media Source phát video mẫu.
-   [ ] G6-06 --- Kiểm tra âm thanh trong Audio Mixer.
-   [ ] G6-07 --- Bật OBS WebSocket Server.
-   [ ] G6-08 --- Đặt port và mật khẩu.
-   [ ] G6-09 --- Lưu cấu hình OBS Setup vào tài liệu.

## 10.2. Lập trình OBS Service

-   [ ] G6-10 --- Tạo `ObsWebSocketClient`.
-   [ ] G6-11 --- Kết nối tới `ws://127.0.0.1:4455`.
-   [ ] G6-12 --- Xử lý xác thực WebSocket v5.
-   [ ] G6-13 --- Hiển thị kết nối thành công/thất bại.
-   [ ] G6-14 --- Xử lý OBS đóng giữa chừng.
-   [ ] G6-15 --- Lấy danh sách Scene.
-   [ ] G6-16 --- Kiểm tra Scene cần dùng.
-   [ ] G6-17 --- Kiểm tra Input `AutoLiveMedia`.
-   [ ] G6-18 --- Đổi file cho Media Source.
-   [ ] G6-19 --- Phát lại media.
-   [ ] G6-20 --- Dừng media.
-   [ ] G6-21 --- Gửi lệnh StartStream.
-   [ ] G6-22 --- Gửi lệnh StopStream.
-   [ ] G6-23 --- Đọc trạng thái stream.
-   [ ] G6-24 --- Ghi log request lỗi, không ghi password.

## 10.3. Kiểm thử OBS

-   [ ] Kết nối đúng mật khẩu thành công.
-   [ ] Mật khẩu sai báo lỗi rõ ràng.
-   [ ] OBS chưa mở báo lỗi rõ ràng.
-   [ ] OBS bị tắt đột ngột không làm treo UI.
-   [ ] Nạp video đúng Media Source.
-   [ ] Video hiển thị trong Preview.
-   [ ] Âm thanh nghe được.
-   [ ] Start/Stop hoạt động khi đầu ra OBS đã cấu hình hợp lệ.
-   [ ] Trạng thái UI phản ánh đúng trạng thái OBS.
-   [ ] Không hiển thị LIVE giả khi OBS chưa phát.

## 10.4. Gate G6

**PASS khi:** ứng dụng kết nối OBS, nạp video, phát preview, điều khiển
Start/Stop đúng và có log lỗi.

Người nghiệm thu: OBS Owner + QA.

------------------------------------------------------------------------

# 11. GIAI ĐOẠN 7 --- CHẠY THỬ TOÀN HỆ THỐNG V1

**Mục tiêu:** Ghép tất cả module thành một quy trình người dùng hoàn
chỉnh.

## 11.1. Luồng kiểm thử bắt buộc

-   [ ] G7-01 --- Mở ứng dụng.
-   [ ] G7-02 --- Tạo sản phẩm demo.
-   [ ] G7-03 --- Tạo kịch bản demo.
-   [ ] G7-04 --- Thêm video avatar MP4.
-   [ ] G7-05 --- Gắn media vào chương trình/kịch bản.
-   [ ] G7-06 --- Kết nối OBS.
-   [ ] G7-07 --- Nạp video vào OBS.
-   [ ] G7-08 --- Xem Preview.
-   [ ] G7-09 --- Kiểm tra âm thanh.
-   [ ] G7-10 --- Thử Record cục bộ.
-   [ ] G7-11 --- Phát thử đầu ra được phép nếu có.
-   [ ] G7-12 --- Dừng phát.
-   [ ] G7-13 --- Kiểm tra log.
-   [ ] G7-14 --- Đóng và mở lại ứng dụng.
-   [ ] G7-15 --- Kiểm tra dữ liệu còn nguyên.

## 11.2. Kiểm thử lỗi

-   [ ] Không có video.
-   [ ] File video bị xóa.
-   [ ] File video không đọc được.
-   [ ] Mất kết nối OBS.
-   [ ] Sai mật khẩu OBS.
-   [ ] OBS bị đóng khi đang thao tác.
-   [ ] Database không truy cập được.
-   [ ] Người dùng bấm Start nhiều lần.
-   [ ] Người dùng bấm Stop khi chưa Start.
-   [ ] Người dùng đóng ứng dụng khi đang live.

## 11.3. Tiêu chí nghiệm thu V1

-   [ ] Tất cả test case bắt buộc PASS.
-   [ ] Không có lỗi Critical/Blocker.
-   [ ] Không có lỗi làm mất dữ liệu.
-   [ ] Không có thao tác Start/Stop gây trạng thái sai.
-   [ ] Có hướng dẫn cài mới từ đầu.
-   [ ] Có video quay lại luồng demo.
-   [ ] PM và QA ký biên bản.

## 11.4. Gate G7 --- V1 được nghiệm thu

Chỉ khi Gate G7 PASS mới được đóng nhãn bản phát hành `V1.0.0`.

------------------------------------------------------------------------

# 12. GIAI ĐOẠN 8 --- ĐÓNG GÓI VÀ BÀN GIAO

**Mục tiêu:** Người không tham gia lập trình vẫn cài và sử dụng được.

-   [ ] G8-01 --- Build cấu hình Release.
-   [ ] G8-02 --- Kiểm tra không phụ thuộc file trên máy Developer.
-   [ ] G8-03 --- Kiểm tra thư mục dữ liệu người dùng.
-   [ ] G8-04 --- Kiểm tra log được tạo đúng nơi.
-   [ ] G8-05 --- Kiểm tra backup database.
-   [ ] G8-06 --- Viết hướng dẫn cài đặt.
-   [ ] G8-07 --- Viết hướng dẫn cấu hình OBS.
-   [ ] G8-08 --- Viết hướng dẫn xử lý lỗi thường gặp.
-   [ ] G8-09 --- Tạo bộ cài hoặc gói publish.
-   [ ] G8-10 --- Cài thử trên máy Windows sạch.
-   [ ] G8-11 --- Bàn giao source và tài liệu.
-   [ ] G8-12 --- Tag Git `v1.0.0`.

## Gate G8 --- Bàn giao

Người nghiệm thu: PM + DEVOPS + QA.

------------------------------------------------------------------------

# 13. GIAI ĐOẠN 9 --- V1.1: TỰ ĐỘNG HÓA PLAYLIST

Chỉ bắt đầu sau khi V1.0.0 đã PASS.

-   [ ] G9-01 --- Chốt yêu cầu playlist.
-   [ ] G9-02 --- Tạo bảng Playlist.
-   [ ] G9-03 --- Tạo bảng PlaylistItems.
-   [ ] G9-04 --- Cho phép thêm/xóa/sắp xếp video.
-   [ ] G9-05 --- Chuyển video tiếp theo khi video hiện tại kết thúc.
-   [ ] G9-06 --- Hỗ trợ phát lặp theo cấu hình.
-   [ ] G9-07 --- Có video dự phòng khi media lỗi.
-   [ ] G9-08 --- Chống chuyển video lặp nhiều lần do event trùng.
-   [ ] G9-09 --- Lưu trạng thái playlist.
-   [ ] G9-10 --- Kiểm thử chạy playlist liên tục.
-   [ ] G9-11 --- Kiểm thử khi OBS mất kết nối.
-   [ ] G9-12 --- Gate G9 nghiệm thu.

------------------------------------------------------------------------

# 14. GIAI ĐOẠN 10 --- V1.2: TẠO GIỌNG NÓI AI VÀ AVATAR

**Mục tiêu:** Tạo video MC/avatar có lời thoại từ nội dung đã duyệt.

## 14.1. Chốt nhà cung cấp

-   [ ] G10-01 --- Chọn dịch vụ TTS.
-   [ ] G10-02 --- Chọn dịch vụ tạo avatar video.
-   [ ] G10-03 --- Kiểm tra quyền thương mại của giọng nói/avatar.
-   [ ] G10-04 --- Kiểm tra chi phí theo phút/ký tự.
-   [ ] G10-05 --- Kiểm tra API và giới hạn sử dụng.
-   [ ] G10-06 --- Tạo cấu hình API an toàn.
-   [ ] G10-07 --- Không lưu API key trong Git.

## 14.2. Tạo nội dung

-   [ ] G10-08 --- Nhập kịch bản đã duyệt.
-   [ ] G10-09 --- Gửi văn bản tới TTS.
-   [ ] G10-10 --- Nhận file audio.
-   [ ] G10-11 --- Tạo avatar video theo audio/script.
-   [ ] G10-12 --- Kiểm tra phát âm tiếng Việt.
-   [ ] G10-13 --- Kiểm tra đồng bộ khẩu hình nếu dịch vụ hỗ trợ.
-   [ ] G10-14 --- Lưu file đầu ra vào Media Library.
-   [ ] G10-15 --- Lưu thông tin nguồn tạo và phiên bản.
-   [ ] G10-16 --- Người vận hành duyệt video trước khi phát.

## 14.3. Gate G10

-   [ ] Tạo được một video avatar hoàn chỉnh.
-   [ ] Âm thanh rõ, không bị cắt.
-   [ ] Nội dung đúng dữ liệu sản phẩm.
-   [ ] Có quyền sử dụng thương mại phù hợp.
-   [ ] Video phát ổn định trên OBS.

------------------------------------------------------------------------

# 15. GIAI ĐOẠN 11 --- V2: TÍCH HỢP TIKTOK VÀ TƯƠNG TÁC

**Chỉ bắt đầu sau khi kiểm tra chính thức quyền truy cập tài khoản và
API.**

## 15.1. Kiểm tra quyền nền tảng

-   [ ] G11-01 --- Xác định tài khoản có quyền LIVE trên máy tính.
-   [ ] G11-02 --- Xác định có quyền dùng RTMP/Stream Key hay không.
-   [ ] G11-03 --- Kiểm tra điều kiện TikTok LIVE Studio.
-   [ ] G11-04 --- Kiểm tra API/đối tác được phép dùng cho nhu cầu cụ
    thể.
-   [ ] G11-05 --- Lưu tài liệu/quyền được cấp.
-   [ ] G11-06 --- PM duyệt phương án tích hợp.

**Nếu không có quyền hoặc API hợp lệ:** đánh dấu BLOCKED cho module
tương ứng. Không tìm cách vượt quyền bằng cookie/session scraping hoặc
giao thức không chính thức.

## 15.2. Tích hợp bình luận khi có nguồn hợp lệ

-   [ ] G11-07 --- Thiết kế `ILiveCommentProvider`.
-   [ ] G11-08 --- Tách connector khỏi UI.
-   [ ] G11-09 --- Nhận bình luận.
-   [ ] G11-10 --- Lưu bình luận.
-   [ ] G11-11 --- Chống xử lý trùng.
-   [ ] G11-12 --- Phân loại câu hỏi.
-   [ ] G11-13 --- Tra cứu dữ liệu sản phẩm.
-   [ ] G11-14 --- Tạo câu trả lời.
-   [ ] G11-15 --- Kiểm tra câu trả lời theo quy tắc.
-   [ ] G11-16 --- Cho người vận hành duyệt trước.
-   [ ] G11-17 --- Chỉ gửi phản hồi qua phương thức được nền tảng cho
    phép.
-   [ ] G11-18 --- Có giới hạn tần suất và chống spam.
-   [ ] G11-19 --- Có chế độ tắt AI trả lời ngay lập tức.

## 15.3. Gate G11

-   [ ] Nguồn dữ liệu hợp lệ.
-   [ ] Không dùng quyền vượt mức được cấp.
-   [ ] Không trả lời sai giá/size/thông tin sản phẩm.
-   [ ] Có chế độ duyệt và tắt khẩn cấp.
-   [ ] Có log và test report.

------------------------------------------------------------------------

# 16. GIAI ĐOẠN 12 --- V3: VẬN HÀNH ỔN ĐỊNH VÀ BÁO CÁO

-   [ ] G12-01 --- Theo dõi trạng thái OBS.
-   [ ] G12-02 --- Theo dõi trạng thái kết nối.
-   [ ] G12-03 --- Theo dõi CPU/RAM.
-   [ ] G12-04 --- Cảnh báo lỗi media.
-   [ ] G12-05 --- Cảnh báo lỗi âm thanh.
-   [ ] G12-06 --- Ghi lịch sử phiên live.
-   [ ] G12-07 --- Báo cáo thời lượng.
-   [ ] G12-08 --- Báo cáo nội dung đã phát.
-   [ ] G12-09 --- Thống kê bình luận nếu có nguồn.
-   [ ] G12-10 --- Thống kê đơn hàng/doanh thu nếu có API hợp lệ.
-   [ ] G12-11 --- Kiểm thử chạy dài có giám sát.
-   [ ] G12-12 --- Kiểm thử khôi phục sau mất mạng.
-   [ ] G12-13 --- Kiểm thử backup/restore.
-   [ ] G12-14 --- Gate V3.

------------------------------------------------------------------------

# 17. KẾ HOẠCH CHIA VIỆC SONG SONG CHO NHIỀU NGƯỜI

## 17.1. Giai đoạn đầu: không chia code song song quá sớm

Trong G0--G2, cả nhóm phải thống nhất kiến trúc, model, giao diện và hợp
đồng module. Nếu chia code trước khi thống nhất, các module sẽ không
ghép được.

## 17.2. Sau Gate G2 có thể chia nhóm

  -----------------------------------------------------------------------
  Nhóm                    Công việc               Phụ thuộc
  ----------------------- ----------------------- -----------------------
  Nhóm A -- UI            Dashboard, Product,     Model và wireframe đã
                          Script, Media           duyệt

  Nhóm B -- DB            SQLite, schema,         Schema đã duyệt
                          repository              

  Nhóm C -- OBS           WebSocket, Scene, Media OBS contract đã duyệt
                          Source                  

  Nhóm D -- QA            Test plan, test data,   Có acceptance criteria
                          kiểm thử                

  PM/SA                   Review, tích hợp, xử lý Tất cả nhóm
                          xung đột                
  -----------------------------------------------------------------------

## 17.3. Quy tắc bàn giao giữa nhóm

Ví dụ DB bàn giao cho UI:

-   Model Product đã chốt.
-   Hàm thêm sản phẩm có chữ ký thống nhất.
-   Hàm sửa/xóa/tìm kiếm có chữ ký thống nhất.
-   Quy định lỗi đã thống nhất.
-   Có dữ liệu mẫu.
-   Có test xác nhận.

Ví dụ OBS bàn giao cho UI:

-   Có hàm ConnectAsync.
-   Có hàm DisconnectAsync.
-   Có hàm SetMediaInputAsync.
-   Có hàm StartStreamAsync.
-   Có hàm StopStreamAsync.
-   Có hàm GetStreamStatusAsync.
-   Có ví dụ sử dụng.
-   Có xử lý lỗi và timeout.
-   Có test với OBS thật.

**Không bàn giao bằng cách nhắn "xong rồi". Phải có code, hướng dẫn, kết
quả test và commit.**

------------------------------------------------------------------------

# 18. MẪU BẢNG THEO DÕI TASK HẰNG NGÀY

Mỗi ngày PM cập nhật bảng này:

  Task ID   Công việc           Owner   Trạng thái     \% Vướng mắc
  --------- ------------------- ------- ------------ ---- -----------
  G1-01     Cài Visual Studio   Dev A   TODO            0 
  G1-02     Cài .NET 8          Dev B   TODO            0 
  G1-03     Tạo solution        Dev C   TODO            0 
  G1-04     Build thử           QA      TODO            0 

Quy tắc:

-   100% chỉ khi task đã được nghiệm thu.
-   BLOCKED phải có nguyên nhân, người xử lý và ngày dự kiến gỡ.
-   Task quá hạn phải được PM xem xét.
-   Không tự ý đổi trạng thái Gate.
-   Mỗi ngày phải có cập nhật ngắn: đã làm gì, kết quả gì, ngày mai làm
    gì, đang vướng gì.

------------------------------------------------------------------------

# 19. MẪU BÁO LỖI (BUG REPORT)

``` text
Bug ID:
Ngày phát hiện:
Người phát hiện:
Phiên bản:
Môi trường Windows:
Module:
Mức độ: Blocker / Critical / Major / Minor

Điều kiện trước khi lỗi xảy ra:
Các bước tái hiện:
1.
2.
3.

Kết quả thực tế:
Kết quả mong đợi:
Ảnh/video:
Log liên quan:
Owner xử lý:
Trạng thái: Open / In Progress / Fixed / Retest / Closed
Người kiểm thử lại:
```

## 19.1. Mức độ lỗi

-   **Blocker:** Không thể tiếp tục build/test hoặc không thể dùng hệ
    thống.
-   **Critical:** Mất dữ liệu, phát sai nghiêm trọng, điều khiển sai
    trạng thái.
-   **Major:** Một chức năng chính không hoạt động nhưng có cách tránh
    tạm.
-   **Minor:** Lỗi giao diện hoặc bất tiện nhỏ.

------------------------------------------------------------------------

# 20. MẪU BIÊN BẢN NGHIỆM THU MODULE

``` text
Tên module:
Task ID:
Phiên bản:
Owner phát triển:
Người nghiệm thu:

Đầu vào đã nhận:
Đầu ra đã bàn giao:

Danh sách test:
[ ] Test chức năng chính
[ ] Test dữ liệu sai
[ ] Test lỗi kết nối
[ ] Test thao tác lặp
[ ] Test đóng/mở ứng dụng
[ ] Test log
[ ] Test hồi quy

Kết quả:
Số test PASS:
Số test FAIL:
Bug còn mở:

Bằng chứng:
Commit:
Tài liệu:

Kết luận: PASS / FAIL
Người nghiệm thu:
Ngày:
```

------------------------------------------------------------------------

# 21. DANH SÁCH RỦI RO PHẢI THEO DÕI

  -----------------------------------------------------------------------
  Rủi ro                              Cách xử lý
  ----------------------------------- -----------------------------------
  Tài khoản chưa có quyền RTMP        Tách nghiệm thu OBS cục bộ khỏi
                                      nghiệm thu TikTok

  OBS WebSocket mất kết nối           Timeout, trạng thái rõ ràng, cho
                                      phép kết nối lại

  Video không tương thích             Chuẩn hóa và kiểm tra media đầu vào

  Âm thanh bị lệch                    Test video/audio thực tế trước khi
                                      phát

  File media bị di chuyển             Kiểm tra tồn tại và báo đường dẫn
                                      lỗi

  Database hỏng                       Backup định kỳ, test restore

  API AI tăng chi phí                 Giới hạn lượt gọi, lưu cache, có
                                      ngân sách

  AI nói sai giá                      Chỉ lấy giá từ dữ liệu đã duyệt

  Nhiều người sửa cùng file           Owner file, branch, pull request

  Lộ API key/Stream Key               Secret ngoài Git, phân quyền và
                                      thay khóa khi lộ
  -----------------------------------------------------------------------

------------------------------------------------------------------------

# 22. THỨ TỰ THỰC HIỆN --- KHÔNG ĐƯỢC ĐẢO

Đây là đường đi chính. Chỉ chuyển bước khi Gate trước đã PASS.

``` text
G0  Khởi tạo và phân vai
 ↓
G1  Môi trường + project chạy được
 ↓
G2  Kiến trúc + giao diện + hợp đồng module
 ↓
G3  Database + model
 ↓
G4  Quản lý sản phẩm
 ↓
G5  Kịch bản + thư viện media
 ↓
G6  Tích hợp OBS
 ↓
G7  Kiểm thử tích hợp V1
 ↓
G8  Đóng gói V1.0.0
 ↓
G9  Playlist tự động
 ↓
G10 Tạo giọng nói + avatar AI
 ↓
G11 Tích hợp TikTok/bình luận theo quyền được cấp
 ↓
G12 Vận hành ổn định + báo cáo
```

## QUY TẮC CUỐI CÙNG

1.  Không làm bước sau khi bước trước chưa nghiệm thu.
2.  Không viết thêm tính năng ngoài phạm vi khi Gate đang mở.
3.  Không để một người tự quyết định thay đổi kiến trúc chung.
4.  Không đánh dấu hoàn thành nếu chưa có bằng chứng.
5.  Không đưa hệ thống lên livestream thật khi chưa chạy thử cục bộ và
    chưa có người giám sát.
6.  Mọi thay đổi yêu cầu phải ghi thành task mới, đánh giá ảnh hưởng và
    chỉ định Owner.
7.  Ưu tiên phần mềm chạy ổn định hơn giao diện đẹp hoặc nhiều tính
    năng.

**Mốc đầu tiên cần hoàn thành:** G0 --- Khởi tạo dự án, phân vai và
thống nhất repository. Chỉ sau khi PM ký Gate G0 mới bắt đầu G1.

------------------------------------------------------------------------

# 23. TRANG THEO DÕI TIẾN ĐỘ TỔNG

PM cập nhật trang này trong mỗi buổi họp.

  Gate   Tên giai đoạn      Trạng thái   Người duyệt   Ngày PASS
  ------ ------------------ ------------ ------------- -----------
  G0     Khởi tạo           DOING                       
  G1     Móng nhà           DOING                       
  G2     Khung nhà          DOING                       
  G3     Database           DOING                       
  G4     Sản phẩm           DOING                       
  G5     Kịch bản/Media     DOING                       
  G6     OBS                DOING                       
  G7     Tích hợp V1        TODO                       
  G8     Phát hành V1       TODO                       
  G9     Playlist           DOING                       
  G10    AI Avatar/TTS      TODO                       
  G11    TikTok/Chat        TODO                       
  G12    Vận hành/Báo cáo   TODO                       

**PM phụ trách cập nhật:** \_\_\_\_\_\_\_\_\_\_\_\_\_\_\_\_\_\_\_\_\
**SA phụ trách kiến trúc:** \_\_\_\_\_\_\_\_\_\_\_\_\_\_\_\_\_\_\_\_\
**Ngày bắt đầu dự án:** \_\_\_\_\_\_\_\_\_\_\_\_\_\_\_\_\_\_\_\_\
**Mục tiêu phát hành V1:** \_\_\_\_\_\_\_\_\_\_\_\_\_\_\_\_\_\_\_\_
