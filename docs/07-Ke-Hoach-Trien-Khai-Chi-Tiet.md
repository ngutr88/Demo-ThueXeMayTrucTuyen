# Tài liệu 07: Kế hoạch Triển khai Chi tiết Theo Từng Giai Đoạn (Phased Implementation Plan)

| Thông tin | Chi tiết |
| --- | --- |
| **Dự án** | **MotoRent** – Ứng dụng web cho thuê xe máy trực tuyến tích hợp Chatbot hỗ trợ khách hàng |
| **Mã tài liệu** | `DOC-07-PHASED-PLAN` |
| **Phiên bản** | 1.9 (27/11/2026: sửa lỗi nghiệp vụ sau rà soát, bổ sung review chéo và minh chứng nghiệm thu) |
| **Khung thời gian đồ án** | 10 tuần = 70 ngày (`12/11/2026 – 21/01/2027`), chia thành **8 Giai đoạn (Phases)** |
| **Môi trường phát triển chuẩn** | Windows, `.NET SDK 10.0.401`, SQL Server (`MSSQL$SQLEXPRESS01` / `MSSQLLocalDB`), IIS |
| **Tài liệu tham chiếu gốc** | `PRD.md` và bộ tài liệu thiết kế – báo cáo `docs/01` → `docs/10`; đối chiếu khi nghiệm thu |

---

## 1. Bảng Tổng hợp Lộ trình 8 Giai đoạn (10 Tuần)

| Giai đoạn | Tuần | Khung thời gian | Trọng tâm thi công | Chuẩn đầu ra | Trạng thái |
| :---: | :---: | --- | --- | --- | :---: |
| **Giai đoạn 1** | Tuần 1–3 | `12/11/2026 – 02/12/2026` | Khảo sát, chuẩn hóa nghiệp vụ, đặc tả 6 UC, thiết kế CSDL, kiến trúc, API & Mockup Figma | `CLO 1`, `CLO 2` (`PI 1.1 – 2.3`) | **Đã có hồ sơ thiết kế** |
| **Giai đoạn 2** | Tuần 4 | `03/12/2026 – 09/12/2026` | Khởi tạo Solution `.NET 10`, nhúng Offline `wwwroot`, EF Core 10 bảng + Trigger & `UC01` (Auth/Phân quyền) | `PI 3.1`, `PI 3.2`, `PI 3.4` (`UC01`) | **Đã có mã nguồn và kiểm thử** |
| **Giai đoạn 3** | Tuần 5 | `10/12/2026 – 16/12/2026` | Quản trị Loại xe & Đội xe (`UC04`) + Trang chủ, Tra cứu xe trống & Lịch mini 14 ngày (`UC02`) | `PI 3.3` (`UC02`, `UC04`) | **Đã có mã nguồn và kiểm thử** |
| **Giai đoạn 4** | Tuần 6 | `17/12/2026 – 23/12/2026` | Đặt thuê xe AJAX, Hủy ngay `Pending` (`UC03`), Xác nhận khóa lịch đồng thời (`UC05-P1`), xUnit & Smoke Test AI | `PI 3.3`, `PI 3.4` (`UC03`, `BR-09`) | **Đã triển khai; chờ đối chiếu nghiệm thu** |
| **Giai đoạn 5** | Tuần 7 | `24/12/2026 – 30/12/2026` | Duyệt hủy `Confirmed`, `No-show`/`Expired`, Giao – Trả xe, Quyết toán `DepositOffset` & Thống kê (`UC05-P2`) | `PI 3.3` (`UC05` hoàn chỉnh) | **Đã triển khai; chờ đối chiếu nghiệm thu** |
| **Giai đoạn 6** | Tuần 8 | `31/12/2026 – 06/01/2027` | Quản trị `PolicyFaq` + Trợ lý Chatbot `gemini-3.5-flash-lite` văn bản thuần & Chế độ Fallback (`UC06`) | `PI 3.2`, `PI 3.3`, `PI 3.4` (`UC06`) | **Gemini Live review: 20/20 đạt; IIS app pool smoke không fallback** |
| **Giai đoạn 7** | Tuần 9 | `07/01/2027 – 13/01/2027` | Nạp Seed Data lớn theo ngày tương đối, chạy 30 TC + 20 câu AI, xuất SQL Script & Triển khai IIS LAN | `CLO 4` (`PI 4.1`, `PI 4.2`) | **Đang kiểm chứng; IIS chạy tại máy, TC-30 điện thoại còn chờ** |
| **Giai đoạn 8** | Tuần 10 | `14/01/2027 – 21/01/2027` | Đóng gói tài liệu bàn giao, hoàn thiện Quyển báo cáo 4 chương (`docs/10`) & Tập dượt Demo bảo vệ 15 phút | Nghiệm thu tổng thể đồ án | **Có bản thảo; chờ minh chứng và tập dượt** |

---

> Trạng thái cập nhật ngày 27/11/2026 phản ánh sản phẩm đã có trong kho mã. Các mốc tuần là kế hoạch đồ án, không phải ngày nghiệm thu. Xem kết quả thực thi và hạng mục chưa xác minh tại `docs/06`; chưa có kết luận hoàn thành 100% toàn dự án.

**Kết quả bổ sung ngày 27/11/2026:** full suite Release sau khắc phục đạt 72/72; cùng gói Release (`B81C1EFB...`) đạt 23/23 kiểm tra HTTP, 30/30 mục Chromium (TC-30 mô phỏng mobile), 25/25 mục hiệu năng – khả năng tiếp cận trên 19 đường dẫn và đã được cập nhật lên IIS (`http://192.168.1.45:8088`, bảo toàn 10/10 bảng CSDL và cấu hình/uploads). Hồi quy Chatbot tập trung trước đó 23/23 đạt; SQL độc lập có 472 dòng/10 bảng; backup/restore đối chiếu 10 bảng và cleanup đạt. Gemini Live trên Kestrel trả 20/20 HTTP 200, không fallback; review độc lập 20/20 đạt theo rubric. Khóa đã cấu hình cho IIS app pool; smoke `Chat/Ask` qua IIS sau cập nhật đạt HTTP 200, không fallback. Việc truy cập điện thoại LAN và tập dượt demo còn chờ. Chi tiết tại docs/06 và docs/verification.

## 2. Sơ đồ Phụ thuộc Kỹ thuật Giữa Các Giai đoạn & Quy tắc Git, Timeline và CHANGELOG

### Ưu tiên khắc phục sau rà soát ngày 27/11/2026

| Hạng mục | Kết quả cần đạt | Thành phần rà soát & đối chiếu | Trạng thái |
| --- | --- | --- | --- |
| T1 – An toàn sổ cọc | Khóa chung cho ghi tiền/giao xe/quyết toán; không chi hai lần, hiển thị số dư âm trên đơn, báo cáo và dashboard | `PaymentService`, `ReportService`, View quyết toán/báo cáo & test SQL | Đã sửa và đối chiếu chéo; commit `4a0b5d4`, `a7512e3`; 9 ca hồi quy đạt |
| T2 – Đặt xe đồng thời | Chặn Pending trùng và vượt giới hạn 3 đơn ngay cả khi gửi song song | `BookingService` (`Users` lock) & `BookingConcurrencyRegressionTests` | Đã sửa và đối chiếu chéo; commit `9ba6045` |
| T3 – Điều kiện bàn giao | Không xác nhận Pending quá hạn, không giao xe bảo trì/ngừng cho thuê, kiểm tra thứ tự giờ | `BookingService` & `HandoverValidationRegressionTests` | Đã sửa cùng T2; tổng 7 ca SQL mới đạt |
| T4 – Giao diện và đo chất lượng | Nhãn điều khiển, focus bàn phím, tương phản, mobile; đo NFR-10 | 7 Razor Views, `site.css`, `chatbot.js` & `verify-performance-accessibility` | Đã sửa và kiểm chứng; commit `6e9ae66`; 25/25 mục đạt (ghi rõ giới hạn tập con a11y) |
| T5 – Bản triển khai thống nhất | Publish bản đã test, giữ cấu hình/dữ liệu, kiểm chứng rollback và SHA-256 trên IIS | Gói Release `publish/MotoRent` & `scripts/update-iis.ps1` | Đã cập nhật IIS và đối chiếu hash; commit `bba1303`; live Gemini smoke HTTP 200 |
| T6 – Hồ sơ bàn giao | Đồng bộ PRD/quy tắc/mã nguồn, liên kết bằng chứng; giữ các mục cần thao tác thực tế ở trạng thái chờ | `PRD.md`, `README.md`, `docs/00–10` & biên bản `docs/verification/` | Đã đồng bộ hồ sơ; xác nhận GVHD, điện thoại LAN và tập dượt 15 phút giữ trạng thái chờ |

Full suite sau T1–T3 (gồm bổ sung báo cáo/dashboard) đạt **72/72**, gồm 16 ca hồi quy mới; đây là số test, không phải 16 lỗi khác nhau. [Biên bản khắc phục](verification/remediation-2026-11-27.json) ghi mã commit, hash assembly và phạm vi rà soát.

```mermaid
flowchart TD
    G1["Giai đoạn 1: Hồ sơ Thiết kế v1.2 + Mockup Figma"] --> G2["Giai đoạn 2: Core .NET 10 + Offline Assets + DB 10 bảng + UC01 Auth"]
    G2 --> G3["Giai đoạn 3: UC04 Quản trị Đội xe + UC02 Tra cứu Lịch trống"]
    G3 --> G4["Giai đoạn 4: UC03 Đặt xe AJAX + UC05-P1 Xác nhận Đồng thời + xUnit"]
    G4 --> G5["Giai đoạn 5: UC05-P2 Hủy/No-show + Giao/Trả + DepositOffset + Thống kê"]
    G3 --> G6["Giai đoạn 6: UC06 Quản trị FAQ + Chatbot Gemini RAG + Fallback"]
    G5 --> G7["Giai đoạn 7: Seed 60 đơn tương đối + 30 TC / 20 câu AI + IIS LAN"]
    G6 --> G7
    G7 --> G8["Giai đoạn 8: Báo cáo 4 Chương + Tài liệu Vận hành + Demo Bảo vệ"]
```

- **Quy ước quản lý mã nguồn Git (`NFR-13`):**
  - Nhánh chính `main` luôn biên dịch sạch (`dotnet build` 0 lỗi, `dotnet test` 100% xanh).
  - Mỗi giai đoạn làm việc trên nhánh tính năng tương ứng (`phase-2-foundation-auth`, `phase-3-vehicles`, `phase-4-booking-concurrency`, `phase-5-handover-settlement`, `phase-6-chatbot`, `phase-7-seed-iis`) và gộp vào `main` sau khi vượt qua **Cổng kiểm chứng (Exit Gate)** của giai đoạn đó.
  - Tuyệt đối không commit khóa `Gemini:ApiKey`, thư mục `bin/`, `obj/`, `.vs/`.

### 2.1. Cập nhật timeline ngay sau mỗi hạng mục

- **Bắt buộc sau khi hoàn thành từng hạng mục công việc:** cập nhật nhật ký trong thư mục **`timelines/` tại thư mục gốc dự án**, trước khi chuyển sang hạng mục tiếp theo. Áp dụng cho cả lập trình, sửa lỗi, kiểm thử và cập nhật tài liệu.
- **Tên file:** `DD-MM-YYYY.md`, theo ngày hoàn thành tại múi giờ **Việt Nam (`Asia/Saigon`, UTC+7)**. Ví dụ: `timelines/27-11-2026.md`.
- Nếu chưa có thư mục/file thì tạo mới; nếu file của ngày đó đã tồn tại thì **bổ sung mục mới vào cuối file**, không ghi đè hoặc xóa nhật ký trước đó. Công việc qua nửa đêm được ghi vào ngày hoàn thành.
- Mỗi mục ghi: giờ hoàn thành, mã/tên hạng mục, nội dung đã thay đổi, các file liên quan, kết quả kiểm tra thực tế và việc còn lại nếu có. Không ghi “đạt” cho kiểm tra chưa chạy.
- Tổng hợp kết quả theo đúng thứ tự thực hiện trong file ngày để tránh ghi đè hoặc trùng lặp nội dung.

**Mẫu mục nhật ký:**

```markdown
## HH:mm — Gx.y / Tên hạng mục

- Kết quả: Nội dung đã hoàn thành.
- File liên quan: `đường/dẫn/file`.
- Kiểm tra: Lệnh/phương pháp và kết quả; ghi rõ nếu chưa chạy.
- Việc còn lại: Không có hoặc liệt kê phần chưa hoàn tất.
```

### 2.2. Cập nhật phiên bản trong CHANGELOG

- **Thời điểm cập nhật:** khi kết thúc một ngày làm việc, **hoặc khi chốt phiên bản mới (`update version`)**. Hai điều kiện này độc lập; không cần đợi hết ngày nếu cần đóng gói phiên bản.
- Cập nhật **`CHANGELOG.md` tại thư mục gốc dự án**; tạo file nếu chưa tồn tại. Tổng hợp các hạng mục đã ghi trong `timelines/` nhưng chưa được đưa vào changelog, kể cả phần tồn từ ngày trước.
- Mỗi bản ghi gồm **số phiên bản, ngày cập nhật (`DD-MM-YYYY`)**, các thay đổi chính (thêm mới, thay đổi, sửa lỗi), kết quả kiểm thử và hạng mục chưa hoàn tất. Dùng quy ước phiên bản hiện có của dự án; phiên bản tài liệu ở đầu file này không thay thế phiên bản phát hành.
- Đặt bản ghi phiên bản mới ở đầu changelog, giữ nguyên lịch sử các phiên bản cũ và dẫn liên kết đến các file timeline tương ứng. Chỉ tổng hợp thay đổi chưa được ghi nhận, tránh lặp lại nội dung khi đã cập nhật version trong ngày.
- Việc cập nhật timeline sau mỗi hạng mục vẫn phải thực hiện ngay; không dồn toàn bộ nhật ký đến thời điểm cập nhật `CHANGELOG.md`.

---

### 2.3. Quy trình phân tách hạng mục và tự rà soát độc lập

- Chia nhỏ công việc theo phạm vi tệp/thành phần rõ ràng (dịch vụ nghiệp vụ, giao diện, kịch bản triển khai, tài liệu). Khi thiếu quyền quản trị hệ điều hành, khóa dịch vụ hoặc thiết bị thật, ghi rõ giới hạn môi trường và hoàn thiện các phần có thể kiểm chứng tại máy.
- Mỗi hạng mục phải đi kèm kết quả cụ thể và bằng chứng kiểm thử tương ứng (xUnit, HTTP smoke, trình duyệt hoặc đối chiếu SQL).
- Sau khi hoàn tất cài đặt, thực hiện bước **rà soát đối chiếu độc lập** lại toàn bộ diff, trường hợp biên và kết quả chạy test trước khi đánh dấu hoàn thành; sửa triệt để lỗi phát hiện được rồi chạy lại kiểm thử.
- Không đánh dấu hoàn tất nghiệm thu cho các hạng mục chưa có đủ minh chứng thực nghiệm; các kiểm tra trên Gemini trực tuyến, IIS và thiết bị mạng LAN phải được ghi tách biệt với kiểm thử mô phỏng cục bộ.
- **Commit theo từng hạng mục công việc, viết thông điệp commit bằng tiếng Việt.** Chỉ đưa các file thuộc hạng mục đó vào commit; tránh gom nhiều thay đổi không liên quan thành một commit. Không đưa khóa API, cấu hình bí mật, bản publish hoặc dữ liệu thử nghiệm tạm vào Git.

---

## 3. Nội dung Triển khai Chi tiết Từng Giai đoạn (Giai đoạn 1 → Giai đoạn 8)

---

### GIAI ĐOẠN 1: Phân tích Nghiệp vụ, Thiết kế Hệ thống & Mockup Figma (Tuần 1 – Tuần 3: `12/11 – 02/12/2026`)

- **Mục tiêu:** Chốt toàn bộ quy tắc nghiệp vụ, CSDL, kiến trúc, hợp đồng API và giao diện Figma để từ Tuần 4 chỉ tập trung lập trình theo đúng bản vẽ.
- **Các sản phẩm đã hoàn thành (`[x]`):**
  - [x] `G1.1` — Quy trình BPMN, vòng đời 6 trạng thái + xử lý `ExpiredPending`/`NoShow` và quy tắc `BR-01..23` (`docs/01`).
  - [x] `G1.2` — Đặc tả đầy đủ 6 Use Case (`UC01..06`) và ma trận truy vết `FR-01..36`, `NFR-01..14` (`docs/02`).
  - [x] `G1.3` — Sơ đồ ERD 10 bảng, Từ điển dữ liệu đầy đủ 10 bảng, 7 Indexes & cơ chế chống trùng lịch đồng thời (`docs/03`).
  - [x] `G1.4` — Kiến trúc MVC phân tầng, Class Diagram, Sequence Diagrams & thiết kế Chatbot `gemini-3.5-flash-lite` (`docs/04`).
  - [x] `G1.5` — Thiết kế Mockup trực tiếp trên **Figma** cho đủ 4 nhóm màn hình + xuất 4 ảnh PNG chuẩn (`docs/05` + `docs/mockups/`).
  - [x] `G1.6` — Đặc tả 3 Internal AJAX APIs, 34 MVC Routes/Actions & hợp đồng Gemini REST API (`docs/08`).
  - [x] `G1.7` — Kế hoạch kiểm thử 30 TC + 20 câu AI + Seed ngày tương đối (`docs/06`) và Hướng dẫn cài đặt/sao lưu (`docs/09`).
  - [x] `G1.8` — Thống nhất bảng đề xuất chuẩn hóa (Mục 1.2 `docs/01`) và hệ thống tham số động `RentalPolicyOptions` (`appsettings.json`) để sẵn sàng tùy chỉnh tức thời theo yêu cầu của GVHD **PGS.TS Nguyễn Văn Núi**.

---

### GIAI ĐOẠN 2: Khởi tạo Nền tảng `.NET 10`, Nhúng Offline, CSDL 10 Bảng & Tài khoản (`UC01`) (Tuần 4: `03/12 – 09/12/2026`)

- **Điều kiện bắt đầu:** Hoàn tất hồ sơ thiết kế Giai đoạn 1; dịch vụ `MSSQL$SQLEXPRESS01` đang chạy.
- **Bảng phân rã công việc chi tiết:**

| Mã Task | Công việc thực hiện | File / Thành phần cần tạo | Yêu cầu kỹ thuật bắt buộc |
| :---: | --- | --- | --- |
| `G2.1` | Khởi tạo Solution, Git & cấu hình dự án | `MotoRent.sln`, `src/MotoRent.Web/MotoRent.Web.csproj`, `tests/MotoRent.Tests/MotoRent.Tests.csproj`, `.gitignore` | Target `net10.0`; cài gói NuGet `Microsoft.EntityFrameworkCore.SqlServer`, `Microsoft.EntityFrameworkCore.Tools` |
| `G2.2` | Nhúng cục bộ 100% thư viện giao diện (Zero-CDN) | `wwwroot/lib/bootstrap/`, `wwwroot/lib/bootstrap-icons/`, `wwwroot/fonts/be-vietnam-pro/`, `wwwroot/css/site.css` | Tuyệt đối không trỏ link CDN ngoài để khi ngắt mạng demo (`TC-28`) giao diện không bị vỡ; thiết lập biến CSS `--mr-primary: #1E40AF`, `--mr-accent: #F59E0B` |
| `G2.3` | Xây dựng lớp tiện ích nền tảng & Options | `Helpers/VietnamTime.cs`, `Models/Options/RentalPolicyOptions.cs`, `Models/Options/GeminiOptions.cs`, `Services/ServiceResult.cs` | Toàn bộ thời gian hệ thống gọi qua `VietnamTime.Now` (`SE Asia Standard Time`, `UTC+7`) |
| `G2.4` | Định nghĩa đủ 10 Enums & 10 Entities | `Models/Enums/*.cs`, `Models/Entities/User.cs`, `VehicleType.cs`, `Vehicle.cs`, `RentalOrder.cs`, `Payment.cs`, `HandoverRecord.cs`, `CancelRequest.cs`, `OrderStatusHistory.cs`, `PolicyFaq.cs`, `ChatLog.cs` | Khớp 100% tên cột, kiểu dữ liệu, thuộc tính `Null` (`ChangedByUserId?`, `UserId?` ở `ChatLog`) và `[Timestamp] byte[] RowVersion` ở `Vehicle` & `RentalOrder` (`docs/03`) |
| `G2.5` | Cấu hình `MotoRentDbContext`, Migration đầu tiên & SQL Trigger | `Data/MotoRentDbContext.cs`, `Data/Migrations/*_InitialCreate.cs` | Khai báo `Precision(18, 0)`, `DeleteBehavior.Restrict`, `Unique` (`Email`, `PhoneNumber`, `LicensePlate`, `OrderCode`, `(RentalOrderId, HandoverType)`), `Check Constraints`, 7 Indexes và nhúng `migrationBuilder.Sql(...)` tạo `TRG_RentalOrders_PreventOverlap` |
| `G2.6` | Thi công `AuthService`, Cookie Auth & `AccountController` (`UC01`) | `Services/Interfaces/IAuthService.cs`, `Services/Implementations/AuthService.cs`, `Controllers/AccountController.cs`, `ViewModels/Account/*.cs`, `Views/Account/*.cshtml` | Cookie `HttpOnly`, `PasswordHasher<User>`, khóa 15 phút khi đăng nhập sai 5 lần (`BR-17`), Đăng ký/Đăng nhập/Đăng xuất, Hồ sơ & Đổi mật khẩu (`FR-01..04`) |
| `G2.7` | Thi công khung Layout Khách & Admin + Trang lỗi + Seed Admin | `Views/Shared/_Layout.cshtml`, `Areas/Admin/Controllers/AdminBaseController.cs`, `Areas/Admin/Controllers/DashboardController.cs`, `Areas/Admin/Views/Shared/_AdminLayout.cshtml`, `Controllers/ErrorController.cs`, `Data/Seed/DbInitializer.cs` | `_AdminLayout.cshtml` dùng **Bootstrap Offcanvas** trên Mobile `< 992px` (`NFR-07`); `[AutoValidateAntiforgeryToken]` toàn cục; tạo tài khoản seed `admin@motorent.vn` (`FR-05`); trang lỗi thân thiện `403/404/500` (`NFR-06`) |

- **Lệnh CLI & Kiểm chứng nghiệm thu Giai đoạn 2 (Exit Gate):**
  - Chạy `dotnet build` $\rightarrow$ 0 lỗi, 0 cảnh báo nghiêm trọng.
  - Chạy `dotnet ef database update --project src/MotoRent.Web` $\rightarrow$ tạo sạch 10 bảng + Indexes + Trigger trên `.\SQLEXPRESS01`.
  - Vượt qua các ca kiểm thử: **`TC-01`, `TC-02`, `TC-03`, `TC-04`, `TC-25`** (Khách đăng ký/đăng nhập, khóa tạm sau 5 lần sai, Khách gõ `/Admin/Dashboard` nhận trang `403`).

---

### GIAI ĐOẠN 3: Quản trị Đội xe (`UC04`) & Tra cứu Lọc Xe Trống (`UC02`) (Tuần 5: `10/12 – 16/12/2026`)

- **Điều kiện bắt đầu:** Hoàn thành Giai đoạn 2 (`MotoRentDb` và phân quyền 2 vai trò hoạt động ổn định).
- **Bảng phân rã công việc chi tiết:**

| Mã Task | Công việc thực hiện | File / Thành phần cần tạo | Yêu cầu kỹ thuật bắt buộc |
| :---: | --- | --- | --- |
| `G3.1` | Xây dựng `LicensePlateMasker` & `RentalPriceCalculator` (phần giao khoảng) + Unit Tests | `Helpers/LicensePlateMasker.cs`, `Helpers/RentalPriceCalculator.cs`, `tests/MotoRent.Tests/LicensePlateMaskerTests.cs` | Biển số `20B1-123.45` che thành `20B1-***.45` giữ nguyên dấu chấm (`BR-20`); hàm `IsOverlapping` cài đúng `aStart < bEnd && aEnd > bStart` (`BR-06`) |
| `G3.2` | Thi công `VehicleService` & Quản trị Loại xe (`A02`) | `Services/Interfaces/IVehicleService.cs`, `Services/Implementations/VehicleService.cs`, `Areas/Admin/Controllers/VehicleTypesController.cs`, `Areas/Admin/Views/VehicleTypes/*.cshtml` | CRUD 4 loại xe (`Xe số`, `Xe tay ga`, `Xe côn tay`, `Xe máy điện`); chặn xóa loại xe đang có xe trực thuộc |
| `G3.3` | Thi công Quản trị Đội xe (`A03` – `UC04`) | `Areas/Admin/Controllers/VehiclesController.cs`, `ViewModels/Admin/VehicleFormVm.cs`, `Areas/Admin/Views/Vehicles/*.cshtml` | Kiểm tra biển số duy nhất; upload ảnh (≤ 5MB, `.jpg/.png/.webp`) vào `wwwroot/uploads/vehicles/`; lọc/tìm kiếm/phân trang (`.table-responsive`); đổi nhanh trạng thái; **chặn xóa cứng xe đã có đơn (`FR-17`, `BR-19`)**; cảnh báo nếu đặt `Bảo trì` cho xe có đơn `Confirmed` sắp nhận |
| `G3.4` | Nạp Seed 4 Loại xe & 20 Mẫu xe thực tế | Cập nhật `Data/Seed/DbInitializer.cs` + bộ ảnh xe mẫu trong `wwwroot/uploads/vehicles/` | Nạp đủ 20 chiếc xe thuộc 4 loại với mức giá `100k–220k` và cọc `1tr–3tr` đúng đặc tả Mục 4.2 `docs/06` |
| `G3.5` | Thi công Trang chủ (`M01`), Tra cứu xe (`M02`) & Chi tiết xe kèm Lịch mini (`M03` – `UC02`) | `Controllers/HomeController.cs`, `Controllers/VehiclesController.cs`, `ViewModels/Vehicles/*.cs`, `Views/Home/*.cshtml`, `Views/Vehicles/Index.cshtml`, `Views/Vehicles/Details.cshtml` | Khi chưa chọn ngày hiện gợi ý chọn giờ; khi lọc ngày giờ (`07:00–21:00`) ẩn xe có đơn `Confirmed`/`InProgress` trùng lịch và hiện badge *"✓ Còn trống khoảng bạn chọn"*; giữ query string khi phân trang; hiển thị **Thanh lịch mini 14 ngày** trên `M03`; xử lý Empty State khi không có xe khớp lọc |

- **Kiểm chứng nghiệm thu Giai đoạn 3 (Exit Gate):**
  - Chạy `dotnet test` xanh toàn bộ test che biển số & giao khoảng.
  - Vượt qua các ca kiểm thử: **`TC-05`, `TC-06`, `TC-07`, `TC-19`, `TC-20`**.

---

### GIAI ĐOẠN 4: Đặt Thuê Xe AJAX (`UC03`) & Xác Nhận Chống Trùng Lịch Đồng Thời (`UC05-P1`) (Tuần 6: `17/12 – 23/12/2026`)

- **Điều kiện bắt đầu:** Hoàn thành Giai đoạn 3 (20 xe mẫu đã hiển thị và lọc được).
- **Bảng phân rã công việc chi tiết:**

| Mã Task | Công việc thực hiện | File / Thành phần cần tạo | Yêu cầu kỹ thuật bắt buộc |
| :---: | --- | --- | --- |
| `G4.1` | Hoàn thiện `RentalPriceCalculator` (phút nguyên) & Bộ Unit Tests toàn diện | `Helpers/RentalPriceCalculator.cs`, `tests/MotoRent.Tests/RentalPriceCalculatorTests.cs` | Tính ngày bằng `(totalMinutes + 1439) / 1440` (`BR-02`); viết Unit Test cho các ca biên: 10h (1 ngày), 24h00p (1 ngày), 24h01p (2 ngày), 48h00p (2 ngày), 50h00p (3 ngày), biên nối tiếp `10:00 -> 10:00` |
| `G4.2` | Thi công API `GET /Booking/CheckAvailability` & Màn hình Đặt thuê (`M05` – `UC03`) | `Controllers/BookingController.cs`, `Services/Implementations/BookingService.cs`, `ViewModels/Booking/*.cs`, `Views/Booking/Create.cshtml`, `wwwroot/js/booking-calculator.js` | Gọi AJAX ngay khi chọn giờ nhận/trả: báo đỏ & khóa nút gửi nếu trùng lịch hoặc sai giờ `07:00–21:00`; tính giá realtime; khóa nút chống bấm đúp; chặn spam quá **3 đơn `Pending`** hoặc trùng đơn `Pending` của cùng khách (`BR-23`); lưu snapshot giá & cọc (`BR-04`); hiển thị hộp hướng dẫn nhận xe sau khi tạo đơn |
| `G4.3` | Thi công "Đơn của tôi" (`M06`, `M07`), Chấm đỏ thông báo & Hủy ngay đơn `Pending` | `Controllers/MyOrdersController.cs`, `Views/MyOrders/Index.cshtml`, `Views/MyOrders/Details.cshtml`, ViewComponent / Filter đếm `HasUnreadCustomerUpdate` | Kiểm tra chặt `order.UserId == currentUserId` (sai trả `403`, `BR-16`); Empty State khi chưa có đơn; nút **`Hủy đơn ngay (Miễn phí)`** (`POST /MyOrders/SelfCancel/{id}`) đổi thẳng đơn `Pending` sang `Cancelled (CustomerSelfCancelled)`; hiện đủ biển số thật trên đơn đã duyệt |
| `G4.4` | Thi công Danh sách Đơn Admin (`A04`), Xác nhận Khóa Lịch Đồng Thời & Từ chối đơn (`A05`) | `Areas/Admin/Controllers/OrdersController.cs` (`Index`, `Details`, `Confirm`, `Reject`), `Areas/Admin/Views/Orders/*.cshtml` | Trong `ConfirmOrderAsync`: mở `BeginTransactionAsync(IsolationLevel.Serializable)`, khóa đơn bằng `UPDLOCK, HOLDLOCK`, kiểm tra quá hạn, sau đó `UPDATE Vehicles.LastScheduleSyncAt` để giữ khóa xe và tăng `RowVersion`; kiểm tra lại `BR-06`, bắt `DbUpdateConcurrencyException` và SQL `1205`/`50001` để trả cảnh báo xung đột (`BR-09`); bật `HasUnreadCustomerUpdate = true` |
| `G4.5` | Viết Kiểm thử Tích hợp Đồng thời (`ConcurrencyConfirmTests`) & Smoke Test sớm Gemini API | `tests/MotoRent.Tests/ConcurrencyConfirmTests.cs` | Dùng `Task.WhenAll` bắn đồng thời 2–5 luồng xác nhận các đơn chồng lịch trên cùng 1 xe trong SQL Server, khẳng định chỉ đúng **1 đơn thành công**; chạy thử 1 lệnh kết nối `gemini-3.5-flash-lite` qua `User Secrets` để kiểm tra trước hạn mức & tên model |

- **Kiểm chứng nghiệm thu Giai đoạn 4 (Exit Gate):**
  - `dotnet test` xanh 100% (cả Unit Tests lẫn `ConcurrencyConfirmTests`).
  - Vượt qua các ca kiểm thử: **`TC-08` đến `TC-16`, `TC-26`**.

---

### GIAI ĐOẠN 5: Hủy/No-show, Giao – Trả Xe, Quyết Toán `DepositOffset` & Thống Kê (`UC05-P2`) (Tuần 7: `24/12 – 30/12/2026`)

- **Điều kiện bắt đầu:** Hoàn thành Giai đoạn 4.
- **Bảng phân rã công việc chi tiết:**

| Mã Task | Công việc thực hiện | File / Thành phần cần tạo | Yêu cầu kỹ thuật bắt buộc |
| :---: | --- | --- | --- |
| `G5.1` | Thi công Yêu cầu hủy đơn `Confirmed` (`CancelRequest`), Hủy chủ động & Xử lý Quá hạn / `No-show` | Cập nhật `MyOrdersController.RequestCancel`, `BookingService` (`ExpireOverduePendingOrdersAsync`, `ProcessCancelRequestAsync`, `AdminCancelOrderAsync`, `MarkNoShowAsync`), `Admin/OrdersController` | Tự đóng đơn `Pending` quá giờ nhận sang `Cancelled (ExpiredPending)`; duyệt hủy miễn phí đơn `Confirmed` (nếu `< 24h` tăng `LateCancelOrNoShowCount`); thanh cảnh báo đỏ & nút **`MarkNoShow`** cho đơn `Confirmed` quá hẹn `>= 2h` (`BR-15`, `BR-21`) |
| `G5.2` | Thi công `PaymentService` & Bảng tổng hợp 5 chỉ tiêu tài chính | `Services/Interfaces/IPaymentService.cs`, `Services/Implementations/PaymentService.cs`, `ViewModels/Admin/OrderFinancialSummaryVm.cs` | Cài đặt chuẩn công thức `DepositHeld = Deposit - DepositRefund - DepositOffset` và `NetRevenue = RentalFee + Surcharge - Refund` (`BR-11`, `BR-12`); hỗ trợ ghi bút toán lẻ `AddPayment` |
| `G5.3` | Thi công Biên bản Giao xe (`Pickup`) & Nhận trả xe + Quyết toán (`PreviewSettlement`, `ReturnAndSettle`) | Cập nhật `BookingService`, `Admin/OrdersController`, `wwwroot/js/admin-settlement.js`, Partial/Modal Giao & Trả trong `Areas/Admin/Views/Orders/Details.cshtml` | Tự tính gợi ý phí trả trễ sau 30p ân hạn (`BR-13`); công tắc **`Cấn trừ vào tiền cọc (DepositOffset)`** gọi AJAX `/Admin/Orders/PreviewSettlement` cập nhật con số lớn **`Cửa hàng hoàn lại khách`** / **`Khách trả thêm`**; bắt buộc tích ô xác nhận trước khi chốt `Completed` + khóa bấm đúp |
| `G5.4` | Thi công `ReportService`, Dashboard (`A01`) & Báo cáo Thống kê (`A06` – `FR-29`) | `Services/Interfaces/IReportService.cs`, `Services/Implementations/ReportService.cs`, `Areas/Admin/Controllers/DashboardController.cs`, `Areas/Admin/Controllers/ReportsController.cs`, Views `A01` & `A06` | Lọc theo `fromDate` – `toDate`, nhóm theo `ngày` hoặc `tháng`; hiển thị bảng số đơn + thanh tiến độ trực quan Bootstrap thuần + **Tổng Thực thu** đối chiếu khớp từng đồng với bảng `Payments` |

- **Kiểm chứng nghiệm thu Giai đoạn 5 (Exit Gate – Cột mốc 2: Xong Core Nghiệp vụ):**
  - Đi trọn vòng đời đơn từ Đặt $\rightarrow$ Xác nhận $\rightarrow$ Giao xe thu cọc $\rightarrow$ Trả xe trễ + hư hỏng + Cấn trừ cọc $\rightarrow$ Hoàn tất $\rightarrow$ Kiểm tra Dashboard Thống kê.
  - Vượt qua các ca kiểm thử: **`TC-17`, `TC-18`, `TC-21`, `TC-22`, `TC-23`, `TC-24`**.

---

### GIAI ĐOẠN 6: Quản trị FAQ & Tích hợp Trợ lý Chatbot Gemini RAG (`UC06`) (Tuần 8: `31/12/2026 – 06/01/2027`)

- **Điều kiện bắt đầu:** Hoàn thành Giai đoạn 5; đã kiểm tra khóa API Gemini ở cuối Giai đoạn 4.
- **Bảng phân rã công việc chi tiết:**

| Mã Task | Công việc thực hiện | File / Thành phần cần tạo | Yêu cầu kỹ thuật bắt buộc |
| :---: | --- | --- | --- |
| `G6.1` | Thi công Quản trị `PolicyFaq` (`A07` – `FR-35`) & Nạp Seed 20 cặp FAQ chuẩn | `Areas/Admin/Controllers/PolicyFaqsController.cs`, `Areas/Admin/Views/PolicyFaqs/*.cshtml`, cập nhật `DbInitializer.cs` | CRUD câu hỏi – trả lời theo 5 nhóm chủ đề, gạt Bật/Tắt nhanh; nội dung 20 cặp FAQ khớp thống nhất mức cọc `1tr–3tr`, miễn phí hủy, giữ xe 2h sau hẹn, gia hạn/trả sớm liên hệ cửa hàng (`docs/06`) |
| `G6.2` | Thi công `GeminiLlmClient : ILlmClient` | `Services/Interfaces/ILlmClient.cs`, `Services/Implementations/GeminiLlmClient.cs` | Đăng ký `AddHttpClient<ILlmClient, GeminiLlmClient>` với `Timeout = 10s`; gọi `POST .../models/{Model}:generateContent` với header `x-goog-api-key`, `temperature = 0.2`, `maxOutputTokens = 600` (`docs/08` Mục 4) |
| `G6.3` | Thi công `ChatbotService` (RAG nhẹ + Fallback nội bộ) & `POST /Chat/Ask` | `Services/Interfaces/IChatbotService.cs`, `Services/Implementations/ChatbotService.cs`, `Controllers/ChatController.cs` | Ghép System Prompt chuẩn (bắt buộc văn bản thuần, không lộ `**`, cấm bịa, cấm thao tác đơn) + `PolicyFaqs` đang bật + xe `Available`; Rate-limit `10 câu/phút/session`; khi lỗi mạng/timeout/429 bắt `try/catch` trả `isFallback = true` kèm `matchedFaqs` và ghi `ChatLog` (`NFR-08`) |
| `G6.4` | Thi công Giao diện Floating Chat Widget (`_ChatWidget.cshtml`) | `Views/Shared/_ChatWidget.cshtml`, `wwwroot/js/chatbot.js` | `z-index: 1030` (nằm dưới Bootstrap Modal `1050`); trên mobile thu gọn thành nút tròn `48×48px` đặt `bottom: 84px` không che thanh CTA đáy màn hình; gửi kèm `RequestVerificationToken`; HTML-escape toàn bộ đầu ra chống XSS |

- **Kiểm chứng nghiệm thu Giai đoạn 6 (Exit Gate):**
  - Chạy thử nghiệm bộ **`CHAT-01` đến `CHAT-20`** và các ca **`TC-27`, `TC-28`, `TC-29`**.

---

### GIAI ĐOẠN 7: Dữ liệu Mẫu Ngày Tương Đối, Kiểm Thử Toàn Diện & Triển Khai IIS LAN (Tuần 9: `07/01 – 13/01/2027`)

- **Điều kiện bắt đầu:** Hoàn thành đủ 6/6 Use Case ở Giai đoạn 2–6.
- **Bảng phân rã công việc chi tiết:**

| Mã Task | Công việc thực hiện | File / Thành phần cần tạo | Yêu cầu kỹ thuật bắt buộc |
| :---: | --- | --- | --- |
| `G7.1` | Hoàn thiện `DbInitializer` đủ quy mô lớn với Ngày Tương Đối (`VietnamTime.Today ± n`) | `Data/Seed/DbInitializer.cs` | Nạp tự động đủ **1 Admin + 30 Khách hàng, 4 Loại xe + 20 Xe, 60 Đơn thuê đủ 6 trạng thái + Payments + HandoverRecords + CancelRequests, 20 cặp FAQ** (có sẵn cặp đơn `Pending` chồng lịch, 1 đơn `Confirmed` quá hẹn `No-show` trên 2 giờ, 1 đơn `InProgress` trả trễ trên 4 giờ để sẵn sàng bấm demo bất kỳ ngày nào) |
| `G7.2` | Xuất tệp Script SQL Bàn giao | `scripts/schema-and-seed.sql` | Chạy `dotnet ef migrations script --idempotent` kết hợp script dữ liệu nền tảng phục vụ nộp đồ án (`PRD` Mục 9.4 & 14) |
| `G7.3` | Thực thi trọn bộ 30 Ca Kiểm thử & 20 Câu hỏi Chatbot + Sửa lỗi tồn đọng | Cập nhật cột *Kết quả thực tế* & *Trạng thái Pass/Fail* vào `docs/06-Ke-Hoach-Kiem-Thu-Va-Du-Lieu-Mau.md` | Đạt 30/30 ca được thực thi, 0 lỗi P0/P1 tồn đọng, 100% ca đồng thời không tạo đơn chồng lịch |
| `G7.4` | Publish Release & Triển khai thực tế lên IIS Windows + Kiểm tra Mạng LAN | `C:\inetpub\wwwroot\MotoRent` (theo đúng từng bước tại `docs/09` Mục 3) | Cấu hình `MotoRentPool (No Managed Code)`, biến môi trường `Gemini__ApiKey`, mở Firewall cổng `8088`, dùng điện thoại cùng Wi-Fi truy cập kiểm chứng **`TC-30`**; thử nghiệm lệnh Sao lưu & Phục hồi `.bak` |

---

**Cập nhật triển khai và review 27/11/2026:** G7.1, G7.2 đã qua kiểm thử/review độc lập. G7.3 có full suite mới 72/72, gói Release thống nhất đạt 23/23 HTTP smoke, 30/30 Chromium, 25/25 hiệu năng – a11y; Gemini Live 20/20 và review nội dung 20/20 lưu tại docs/06. G7.4 backup/restore đối chiếu 10 bảng; IIS đã được cập nhật lên gói Release mới (`B81C1EFB...`), trả HTTP 200 và Gemini smoke qua `MotoRentPool` không fallback. Còn xác minh điện thoại LAN và tập dượt demo.

### GIAI ĐOẠN 8: Hoàn thiện Báo cáo Đồ án 4 Chương & Chuẩn bị Bảo vệ (Tuần 10: `14/01 – 21/01/2027`)

- **Bảng phân rã công việc chi tiết (đánh dấu theo kết quả đã xác minh):**
  - [x] **`G8.1` — Hoàn thiện Tài liệu vận hành & Bàn giao (`docs/09`, `README.md`, `scripts/schema-and-seed.sql`):** Đã bổ sung SQL độc lập, hướng dẫn script triển khai, quyền SQL giới hạn, backup/restore vào CSDL riêng và tài khoản thử. Trạng thái triển khai thực tế và bằng chứng được ghi tách biệt, không coi hướng dẫn là nghiệm thu IIS.
  - [x] **`G8.2` — Biên soạn Bản thảo Báo cáo Đồ án 4 chương (`docs/10-Bao-Cao-Do-An-4-Chuong.md`):** Đã có nội dung 4 chương; kết quả nghiệm thu và đánh giá chuẩn đầu ra cần bổ sung minh chứng.
     - *Chương 1 (Cơ sở lý thuyết):* Chuyển hóa từ `docs/04` (ASP.NET Core 10 MVC, EF Core 10, Giao dịch SQL Server `Serializable` + `RowVersion` + Trigger, Bootstrap 5 Offline `Zero-CDN` với các kiểm tra khả năng tiếp cận được ghi phạm vi tại docs/06, LLM `gemini-3.5-flash-lite` & RAG nhẹ chịu lỗi).
     - *Chương 2 (Khảo sát & Phân tích hệ thống):* Chuyển hóa từ `docs/01` và `docs/02` (Hiện trạng, quy tắc `BR-01..23`, sơ đồ quy trình & vòng đời trạng thái, đặc tả 6 Use Case `UC01..06`).
     - *Chương 3 (Thiết kế hệ thống, CSDL & Chatbot AI):* Chuyển hóa từ `docs/03`, `docs/04`, `docs/05`, `docs/08` (Kiến trúc tổng thể, Class Diagram, ERD 10 bảng, 7 Composite Indexes, phòng chống Race Condition kép & Deadlock `1205`, Sequence Diagrams, Mockup Figma `docs/mockups/01..04.png` & thiết kế bảo mật Prompt Chatbot).
     - *Chương 4 (Triển khai, Thực nghiệm Kiểm thử & Kết luận):* Chuyển hóa từ `docs/06` và `docs/09` (Cấu trúc mã nguồn thực tế, bộ dữ liệu ngày tương đối, kết quả kiểm thử 3 tầng `xUnit` + `ConcurrencyConfirmTests` 5 luồng song song + 30 TC + 20 kịch bản Chatbot, triển khai IIS LAN, kết luận `CLO 1–4` & hướng mở rộng).
  - [ ] **`G8.3` — Đối chiếu số liệu & Tập dượt Demo 15 phút:** Đã có kịch bản, chưa có biên bản tập dượt. Khởi tạo một CSDL demo riêng khi cần ngày tương đối mới; không xóa hoặc ghi đè CSDL đang có dữ liệu cần giữ.

---

## 4. Kế hoạch Dự phòng Cắt giảm Phạm vi An toàn (Contingency Plan cho Giai đoạn 4–5)

Nếu tại **Tuần 6 – Tuần 7**, tiến độ thực tế bị trễ quá 2 ngày so với lịch trình trên, thực hiện cắt giảm tuần tự các mục **P2 / Mở rộng** dưới đây để bảo vệ tuyệt đối 100% tính năng cốt lõi **P0/P1**:

| Ưu tiên cắt | Hạng mục lược giản | Phương án thay thế gọn nhẹ (Vẫn đạt 100% chuẩn đầu ra `CLO 1–4`) |
| :---: | --- | --- |
| **Mức 1** | Màn hình Admin xem danh sách `ChatLogs` (`FR-36` – P2) | Vẫn ghi bảng `ChatLogs` trong CSDL để truy vấn SQL làm minh chứng báo cáo; không tốn thời gian làm View quản trị log. |
| **Mức 2** | Bảng Timeline lịch `Xe × Ngày` cho Admin (Mở rộng UI) | Sử dụng bộ lọc danh sách đơn theo `Xe` + `Khoảng ngày` tại màn `A04` (`FR-19`). |
| **Mức 3** | Thư viện biểu đồ JS ngoài & khối "Top xe thuê nhiều" | Dùng **Bảng thống kê Ngày/Tháng kết hợp thanh Progress Bar CSS thuần của Bootstrap 5** trên màn `A06` (`FR-29`). |
| **Mức 4** | Cắt cúp / quản lý nhiều ảnh upload phức tạp | Mỗi xe dùng 1 ảnh đại diện (upload 1 file cơ bản hoặc chọn nhanh từ bộ 20 ảnh mẫu đẹp có sẵn trong `wwwroot/uploads/vehicles/`). |

---

## 5. Kịch bản Demo Bảo vệ Đồ án 15 Phút (Kế hoạch tập dượt)

1. **Phút 1 – 3 (Tra cứu xe trống & Chatbot văn bản thuần):** Mở trang khách hàng, lọc ngày giờ xem xe trống (`20B1-***.45`) và lịch mini 14 ngày; mở Chatbot hỏi tư vấn xe dưới `130k/ngày` và thử yêu cầu *"Xác nhận đơn giúp tôi"* để chứng minh AI bám sát CSDL và từ chối vượt quyền.
2. **Phút 4 – 6 (Đặt thuê xe AJAX & Hủy ngay đơn `Pending`):** Chọn thuê **50 giờ** (`3.000 phút` $\rightarrow$ tự tính **3 ngày**), cho hội đồng thấy kiểm tra lịch AJAX realtime & cảnh báo *"Chờ xác nhận chưa giữ xe"*, gửi đơn; vào *Đơn của tôi* thử hủy ngay 1 đơn `Pending` miễn phí.
3. **Phút 7 – 10 (Điểm nhấn kỹ thuật – Chống trùng lịch & Xác nhận đồng thời):** Đăng nhập Admin, chạy kiểm chứng đồng thời / bấm xác nhận cặp đơn `Pending` chồng lịch có sẵn trên Honda Wave Alpha (`20B1-101.12`) $\rightarrow$ chỉ 1 đơn thành công, đơn thứ 2 bị chặn báo rõ mã đơn xung đột; đồng thời bấm nút **Hủy do không đến (`No-show`)** trên đơn quá hẹn trên 2 giờ để giải phóng xe.
4. **Phút 11 – 13 (Nhận trả xe trễ – Cấn trừ cọc `DepositOffset` – Thống kê Thực thu):** Mở đơn `InProgress` đã quá giờ trả, bật công tắc **Cấn trừ vào tiền cọc**, đối chiếu số tiền **Cửa hàng hoàn lại khách / Khách trả thêm** theo giá và thời điểm trả thực tế, tích xác nhận chốt quyết toán và mở `/Admin/Reports` đối chiếu **Thực thu** tách bạch khỏi tiền cọc.
5. **Phút 14 – 15 (Chịu lỗi Offline & Truy cập Mạng LAN trên IIS):** Ngắt kết nối Internet để chứng minh giao diện `wwwroot` giữ nguyên 100%, Chatbot chuyển sang hộp Dự phòng FAQ nhẹ nhàng và luồng đặt xe vẫn hoạt động bình thường; mở điện thoại kết nối vào IP mạng LAN của IIS để kết thúc phần trình bày.
