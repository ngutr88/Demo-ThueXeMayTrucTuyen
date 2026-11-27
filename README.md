# MotoRent – Ứng dụng Web Cho Thuê Xe Máy Trực Tuyến Tích Hợp Chatbot Hỗ Trợ Khách Hàng

> **Đồ án / Khóa luận Tốt nghiệp Đại học ngành Công nghệ Thông tin** — Trường Đại học Công nghệ Thông tin và Truyền thông – Đại học Thái Nguyên (ICTU)\
> **Sinh viên thực hiện:** Nông Văn Nguyên (`DTC235180138` – Lớp `KTPM-K22B`)\
> **Giảng viên hướng dẫn:** PGS.TS Nguyễn Văn Núi – Bộ môn Công nghệ Phần mềm, Khoa CNTT\
> **Thời gian thực hiện:** 10 tuần (`12/11/2026 – 21/01/2027`) · **Trạng thái:** Đang xác minh nghiệm thu giai đoạn 7–8 (cập nhật 27/11/2026)

---

## 1. Tổng quan Dự án & Tính năng Nổi bật

**MotoRent** là hệ thống web quản lý và đặt thuê xe máy trực tuyến phục vụ mô hình **một cửa hàng cho thuê xe máy**, số hóa khép kín toàn bộ quy trình *Tra cứu xe trống – Đặt thuê AJAX – Xác nhận chống trùng lịch đồng thời – Giao/Trả xe tại quầy – Quyết toán cấn trừ cọc – Thống kê Thực thu*, đồng thời tích hợp **Trợ lý Chatbot AI (`gemini-3.5-flash-lite`)** tư vấn chính sách & chọn xe dựa trên dữ liệu thực tế trong cơ sở dữ liệu.

### Điểm nhấn Kỹ thuật & Nghiệp vụ Cốt lõi
- **Kiến trúc ASP.NET Core 10 MVC phân tầng sạch (`Service Layer`):** Tách biệt hoàn toàn `Thin Controllers` – `Business Services` – `EF Core 10 DbContext` – `ViewModels`; chuẩn hóa toàn hệ thống theo múi giờ Việt Nam **`UTC+7`** (`VietnamTime.Now`).
- **Chống trùng lịch đồng thời 2 lớp (Zero Double-Booking):** Kết hợp giao dịch mức cô lập `IsolationLevel.Serializable` + khóa dòng `UPDLOCK, ROWLOCK` & `RowVersion` trên thực thể `Vehicle` (bắt đồng nhất `DbUpdateConcurrencyException` và SQL Deadlock `1205`) cùng chốt chặn tầng CSDL bằng Trigger [`TRG_RentalOrders_PreventOverlap`](scripts/schema-and-seed.sql).
- **Toán học thời gian & Nghiệp vụ thuê xe chặt chẽ (`BR-01` → `BR-23`):**
  - Tính ngày thuê bằng phép chia **số phút nguyên** `(totalMinutes + 1439) / 1440` (triệt tiêu sai số dấu phẩy động ở biên tròn 24h/48h) và kiểm tra giao khoảng nửa mở `[Start, End)` cho phép nối lịch sát giờ (`10:00 -> 10:00`).
  - Tách bạch **2 luồng hủy miễn phí (0đ)** trước khi nhận xe: khách tự hủy ngay đơn `Pending` (`CustomerSelfCancelled`) hoặc gửi `CancelRequest` cho đơn `Confirmed`; tự động đóng đơn `Pending` quá giờ (`ExpiredPending`) và hỗ trợ Admin hủy đơn khách không đến nhận (`No-show`) sau 2 giờ để giải phóng lịch xe.
  - Che biển số xe công khai giữ nguyên dấu chấm (`20B1-123.45` $\rightarrow$ `20B1-***.45`) và chỉ mở đầy đủ cho Admin hoặc chủ đơn đã được xác nhận.
- **Hạch toán minh bạch 5 khoản tiền & Cấn trừ cọc (`DepositOffset`):** Tách bạch tuyệt đối giữa **Số dư cọc giữ hộ (`DepositHeld`)** và **Doanh thu thực thu (`NetRevenue`)** ngay cả khi khách chọn khấu trừ tiền thuê + phí trả trễ/hư hỏng trực tiếp vào tiền cọc lúc trả xe.
- **Tài nguyên giao diện cục bộ:** Bootstrap 5.3, Bootstrap Icons và phông chữ tiếng Việt `Be Vietnam Pro` được nhúng trong `wwwroot/`. Kiểm tra giao diện khi mất mạng, trên mobile và đánh giá WCAG vẫn cần được ghi nhận trong nghiệm thu hệ thống.
- **Chatbot AI RAG nhẹ & Chế độ Dự phòng (`Graceful Degradation / Fallback`):** Kết hợp dữ liệu thực từ bảng `PolicyFaqs` + danh mục xe `Available` với Google Gemini REST API (`Timeout = 10s`, xuất văn bản thuần không lộ ký tự Markdown `**`); khi mất mạng hoặc hết quota, tự động chuyển sang tra cứu từ khóa FAQ nội bộ để hỗ trợ tư vấn khi dịch vụ AI không khả dụng.

---

## 2. Cấu trúc Thư mục Dự án

```text
Demo-ThueXeMayTrucTuyen/
├── PRD.md                                     # Tài liệu đặc tả yêu cầu sản phẩm gốc
├── docs/                                      # Trọn bộ 10 tài liệu thiết kế, kiểm thử, vận hành & Báo cáo 4 chương
│   ├── mockups/                               # 04 ảnh PNG độ phân giải cao xuất từ hồ sơ Figma
│   └── 10-Bao-Cao-Do-An-4-Chuong.md           # Bản thảo Báo cáo Đồ án 4 chương, đang bổ sung minh chứng
├── scripts/
│   └── schema-and-seed.sql                    # SQL độc lập: cấu trúc, chỉ mục, Trigger và dữ liệu mẫu ngày tương đối
├── tools/MotoRent.DbTools/                    # Xuất SQL và kiểm chứng backup/restore trên CSDL tạm
├── timelines/                                # Nhật ký theo ngày DD-MM-YYYY.md, cập nhật sau từng task
├── src/
│   └── MotoRent.Web/                          # Ứng dụng chính ASP.NET Core 10 MVC
│       ├── Areas/Admin/                       # Khu vực Quản trị (Dashboard, VehicleTypes, Vehicles, Orders, Reports, PolicyFaqs)
│       ├── Controllers/                       # Khu vực Khách hàng (Home, Account, Vehicles, Booking, MyOrders, Chat, Error)
│       ├── Data/                              # MotoRentDbContext, Migrations (+ SQL Trigger) & Seed/DbInitializer
│       ├── Helpers/                           # VietnamTime, RentalPriceCalculator, LicensePlateMasker
│       ├── Models/                            # 10 Entities, 10 Enums & Options (RentalPolicyOptions, GeminiOptions)
│       ├── Services/                          # Interfaces & Implementations (Auth, Vehicle, Booking, Payment, Report, Chatbot, Gemini)
│       ├── ViewModels/                        # Các lớp ViewModel tách biệt theo từng phân hệ
│       ├── Views/                             # Razor Views tiếng Việt + _Layout.cshtml + _ChatWidget.cshtml
│       └── wwwroot/                           # Tài nguyên tĩnh cục bộ (Bootstrap 5.3, Icons, Fonts, Uploads, JS)
└── tests/
    └── MotoRent.Tests/                        # Bộ kiểm thử tự động xUnit & ConcurrencyConfirmTests đa luồng trên SQL Server
```

---

## 3. Hướng dẫn Cài đặt & Khởi chạy Nhanh (Quick Start)

### Yêu cầu môi trường
- **.NET SDK 10.0** (`10.0.401` trở lên) trên Windows 10/11.
- **Microsoft SQL Server** (`.\SQLEXPRESS01`, bản mặc định `.` hoặc `(localdb)\MSSQLLocalDB`).

### Bước 1: Kiểm tra chuỗi kết nối & Cấu hình khóa Gemini API (Tùy chọn)
1. Kiểm tra `ConnectionStrings:DefaultConnection` trong [`src/MotoRent.Web/appsettings.json`](src/MotoRent.Web/appsettings.json) khớp với tên SQL Server trên máy (mặc định `Server=.\SQLEXPRESS01;Database=MotoRentDb;Trusted_Connection=True;TrustServerCertificate=True`).
2. Cấu hình khóa API Google Gemini ở phía máy chủ bằng `User Secrets` *(nếu bỏ qua bước này, hệ thống vẫn chạy đầy đủ và Chatbot hoạt động ở chế độ Dự phòng FAQ nội bộ)*:
   ```powershell
   dotnet user-secrets set "Gemini:ApiKey" "<NHAP_GEMINI_API_KEY_CUA_BAN>" --project src/MotoRent.Web
   ```

### Bước 2: Khởi tạo Cơ sở dữ liệu & Chạy ứng dụng
```powershell
dotnet ef database update --project src/MotoRent.Web
dotnet run --project src/MotoRent.Web
```
- **Cài đặt bằng SQL Script:** Tạo/chọn CSDL demo mới trong SSMS rồi chạy [`scripts/schema-and-seed.sql`](scripts/schema-and-seed.sql). Script tự nạp đủ dữ liệu mẫu khi cả 10 bảng ứng dụng trống; nếu đã có dữ liệu thì bỏ qua seed, giữ dữ liệu hiện có. Chạy lại không dịch ngày hoặc nhân đôi dữ liệu. Tái xuất bằng `dotnet run --project tools/MotoRent.DbTools -- export`.
- Khi khởi tạo CSDL demo mới, `DbInitializer` nạp bộ dữ liệu mẫu **theo ngày tương đối (`VietnamTime.Today ± n`)**: **01 Admin + 30 Khách hàng, 04 Loại xe + 20 Xe máy, 60 Đơn thuê đủ 6 trạng thái (kèm sẵn cặp đơn chồng lịch, đơn `No-show` quá hẹn trên 2 giờ, đơn đang thuê trả trễ trên 4 giờ) và 20 cặp FAQ**.

---

## 4. Lệnh Chạy Kiểm thử Tự động & Kiểm thử Đồng thời (`xUnit`)

Chạy bộ kiểm thử tự động trong Solution (bao gồm test dùng SQL Server thật; không thay thế toàn bộ 30 kịch bản UI và 20 câu Gemini):
```powershell
dotnet test MotoRent.sln
```

Chạy riêng bài kiểm thử chịu tải **xác nhận đồng thời đa luồng (`ConcurrencyConfirmTests` – 5 luồng song song trên SQL Server thật)** để kiểm chứng cơ chế chống trùng lịch `BR-09`:
```powershell
dotnet test tests/MotoRent.Tests --filter "FullyQualifiedName~ConcurrencyConfirmTests"
```

---

Xem trạng thái tại [tài liệu kiểm thử](docs/06-Ke-Hoach-Kiem-Thu-Va-Du-Lieu-Mau.md). IIS trả HTTP 200 tại máy chủ. Gemini Live đạt 20/20 HTTP 200, không fallback; review nội dung độc lập mới nhất đạt 20/20 theo rubric. Lần Live chạy Kestrel với User Secrets; cấu hình khóa cho IIS app pool và điện thoại LAN còn chờ.

**Kết quả ngày 27/11/2026:** Full suite Release gần nhất **56/56 đạt**; bộ hồi quy chatbot tập trung **23/23 đạt**. Gemini Live đạt 20/20 HTTP 200, không fallback; đánh giá độc lập nội dung đạt 20/20 theo rubric. Bản Release có **23 kiểm tra HTTP** đạt với khởi tạo CSDL tách riêng. SQL bàn giao nạp độc lập 472 dòng mẫu; [backup/restore](docs/verification/database-backup-restore-2026-11-27.json) đã đối chiếu đủ 10 bảng và xác minh cleanup. Kết quả tiếp nhận ban đầu 28 test/21 HTTP được giữ tại [bản ghi ban đầu](docs/verification/2026-11-27.json); xem kết quả bổ sung tại [docs/06, mục 1.4](docs/06-Ke-Hoach-Kiem-Thu-Va-Du-Lieu-Mau.md). Gói Release tại `publish/MotoRent` (không đưa vào Git). Có thể tái lập bằng:

```powershell
dotnet publish src/MotoRent.Web/MotoRent.Web.csproj -c Release -o publish/MotoRent
pwsh -File scripts/smoke-release.ps1
```

Script smoke dùng PowerShell 7 và `sqlcmd`, tạo CSDL thử nghiệm `MotoRent_Smoke_<GUID>` rồi dọn khi kết thúc; cần quyền tạo/xóa CSDL trên `.\SQLEXPRESS01`. Script cố ý kiểm tra FAQ fallback bằng endpoint AI cục bộ không khả dụng, không gọi Gemini thật.

Các bộ kiểm chứng bổ sung dùng CSDL tạm riêng:

```powershell
pwsh -File scripts/smoke-release.ps1 -InitializeSeparately
pwsh -File scripts/browser-acceptance.ps1 -PlaywrightModule '<duong-dan-playwright/index.mjs>'
pwsh -File scripts/evaluate-chatbot.ps1 -Mode Fallback
pwsh -File scripts/evaluate-chatbot.ps1 -Mode Live
dotnet run --project tools/MotoRent.DbTools -- verify-backup
powershell -File scripts/deploy-iis.ps1
```

Kiểm thử trình duyệt cần Node.js, Playwright và Chromium; Live cần khóa Gemini và mặc định giãn cách 6 giây giữa request để hạn chế quota RPM. IIS Apply và cấu hình Gemini app pool cần Windows PowerShell Administrator. Site trả HTTP 200 tại máy; xem [hướng dẫn vận hành](docs/09-Huong-Dan-Cai-Dat-Sao-Luu-Va-Su-Dung.md) để cấu hình Gemini/IIS và kiểm tra điện thoại LAN. Chế độ `-InitializeSeparately` kiểm tra bootstrap rồi chạy web với `Database__InitializeOnStartup=false`.

Sau mỗi task, ghi vào `timelines/DD-MM-YYYY.md`. Khi kết thúc ngày hoặc có yêu cầu “update version”, tổng hợp phiên bản vào `CHANGELOG.md`. Mỗi task triển khai được giao agent khác review theo mục 2.3 của [kế hoạch](docs/07-Ke-Hoach-Trien-Khai-Chi-Tiet.md).

## 5. Bảng Tài khoản Mẫu Dùng Thử Ngay (Seed Accounts)

| Vai trò | Email đăng nhập | Mật khẩu | Kịch bản kiểm thử / Trình diễn gợi ý |
| --- | --- | --- | --- |
| **Quản trị viên (`Admin`)** | `admin@motorent.vn` | `Admin@123` | Toàn quyền quản trị xe, xác nhận chống trùng lịch, hủy `No-show`, giao/trả xe, cấn trừ `DepositOffset`, xem thống kê Thực thu & quản trị FAQ |
| **Khách hàng 1 (`Customer`)** | `nguyenvana@gmail.com` | `Khach@123` | Xem huy hiệu thông báo *Đơn của tôi*, đặt xe AJAX, tự hủy ngay đơn `Pending`, gửi yêu cầu hủy đơn `Confirmed` |
| **Khách hàng 2 (`Customer`)** | `tranthib@gmail.com` | `Khach@123` | Có sẵn đơn `Pending` chồng khung giờ với Khách hàng 1 để trình diễn chặn xác nhận trùng lịch và đơn `InProgress` trả trễ |
| **Khách hàng 3 – 30** | `khach03@motorent.vn` → `khach30@motorent.vn` | `Khach@123` | Bộ tài khoản khách hàng phân tải cho 60 đơn thuê lịch sử và hiện tại |

---

## 6. Thiết kế Giao diện Figma (`PI 2.3`)

- **Hồ sơ thiết kế Figma trực tuyến:** https://www.figma.com/design/iLc45YxPtqc8qCMpRASNxB
- **Bộ 04 ảnh Mockup xuất sẵn trong dự án (`docs/mockups/`):**
  - [01-tra-cuu-va-lich-xe.png](docs/mockups/01-tra-cuu-va-lich-xe.png) — Tra cứu xe trống & Thanh lịch mini 14 ngày (`M02`, `M03`)
  - [02-dat-thue-va-don-cua-toi.png](docs/mockups/02-dat-thue-va-don-cua-toi.png) — Đặt thuê kiểm tra AJAX, tính giá 24h & Đơn của tôi tách 2 luồng hủy (`M05`, `M06`, `M07`)
  - [03-quan-tri-xe-don-va-quyet-toan.png](docs/mockups/03-quan-tri-xe-don-va-quyet-toan.png) — Quản trị đội xe/đơn, xử lý `No-show` & Quyết toán cấn trừ cọc (`A01`, `A03`, `A05`)
  - [04-chatbot-ai-va-mobile.png](docs/mockups/04-chatbot-ai-va-mobile.png) — Chatbot AI (Online, Chặn vượt quyền, Fallback Offline) & Mobile `390px` (`UC06`)

---

## 7. Danh mục Trọn bộ Hồ sơ Tài liệu Kỹ thuật & Báo cáo Đồ án

| Mã số | Tài liệu | Nội dung trọng tâm | Ánh xạ Chuẩn đầu ra & Báo cáo |
| :---: | --- | --- | --- |
| **00** | [PRD.md](PRD.md) | Tài liệu yêu cầu sản phẩm gốc (Product Requirements Document) | Đề cương & Phạm vi tổng thể |
| **01** | [01-Quy-Trinh-Nghiep-Vu-Va-Quy-Tac.md](docs/01-Quy-Trinh-Nghiep-Vu-Va-Quy-Tac.md) | Chuẩn hóa nghiệp vụ; 3 sơ đồ BPMN; Vòng đời 6 trạng thái + `No-show`/`Expired`; `BR-01`..`BR-23` | **Chương 2** (`CLO 1` – `PI 1.1, 1.2`) |
| **02** | [02-Dac-Ta-Use-Case-Va-Yeu-Cau.md](docs/02-Dac-Ta-Use-Case-Va-Yeu-Cau.md) | Sơ đồ Use Case; Đặc tả chi tiết 6 Use Case (`UC01`–`UC06`); Ma trận truy vết `FR-01..36` & `NFR-01..14` | **Chương 2** (`CLO 1` – `PI 1.2, 1.3`) |
| **03** | [03-Thiet-Ke-Co-So-Du-Lieu.md](docs/03-Thiet-Ke-Co-So-Du-Lieu.md) | Sơ đồ ERD & Từ điển dữ liệu 10 bảng; 7 Composite Indexes; Hạch toán `DepositOffset` & Khóa đồng thời | **Chương 3** (`CLO 2, 3` – `PI 2.1, 3.1`) |
| **04** | [04-Thiet-Ke-Kien-Truc-Va-Chatbot.md](docs/04-Thiet-Ke-Kien-Truc-Va-Chatbot.md) | Kiến trúc Layered MVC; Class Diagram; Sequence Diagrams; Thiết kế Chatbot `gemini-3.5-flash-lite` | **Chương 1 & 3** (`PI 2.2, 3.2, 3.4`) |
| **05** | [05-Thiet-Ke-Giao-Dien-UI-UX.md](docs/05-Thiet-Ke-Giao-Dien-UI-UX.md) | Link Figma & 4 ảnh Mockup; Site Map `M01..M08` / `A01..A07`; Design System WCAG AA & 11 tiêu chuẩn UX | **Chương 3** (`CLO 2` – `PI 2.3`) |
| **06** | [06-Ke-Hoach-Kiem-Thu-Va-Du-Lieu-Mau.md](docs/06-Ke-Hoach-Kiem-Thu-Va-Du-Lieu-Mau.md) | Ánh xạ `xUnit`, trạng thái 30 ca hệ thống & 20 câu Chatbot; đặc tả seed ngày tương đối | **Chương 4** (`CLO 4` – `PI 4.2`) |
| **07** | [07-Ke-Hoach-Trien-Khai-Chi-Tiet.md](docs/07-Ke-Hoach-Trien-Khai-Chi-Tiet.md) | Lộ trình 8 giai đoạn; giai đoạn 7–8 đang xác minh & kịch bản demo 15 phút | Quản lý tiến độ toàn dự án |
| **08** | [08-Dac-Ta-Endpoints-AJAX-Va-API.md](docs/08-Dac-Ta-Endpoints-AJAX-Va-API.md) | Đặc tả JSON Schema cho 3 Internal AJAX APIs, 34 MVC Routes/Actions & Hợp đồng Gemini REST API | **Chương 3** (`PI 2.2, 3.2`) |
| **09** | [09-Huong-Dan-Cai-Dat-Sao-Luu-Va-Su-Dung.md](docs/09-Huong-Dan-Cai-Dat-Sao-Luu-Va-Su-Dung.md) | Hướng dẫn cài đặt Dev, triển khai IIS mạng LAN, lệnh Backup/Restore `.bak` & Hướng dẫn sử dụng | **Chương 4 & Phụ lục** (`PI 4.1`) |
| **10** | [**10-Bao-Cao-Do-An-4-Chuong.md**](docs/10-Bao-Cao-Do-An-4-Chuong.md) | **Bản thảo Báo cáo Đồ án 4 chương, chờ bổ sung minh chứng nghiệm thu** | **Quyển Báo cáo Tổng hợp** |
