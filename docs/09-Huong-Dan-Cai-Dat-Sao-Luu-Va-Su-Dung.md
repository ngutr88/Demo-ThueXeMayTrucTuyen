# Tài liệu 09: Hướng dẫn Cài đặt, Triển khai IIS LAN, Sao lưu CSDL & Hướng dẫn Sử dụng

| Thông tin | Chi tiết |
| --- | --- |
| **Dự án** | **MotoRent** – Ứng dụng web cho thuê xe máy trực tuyến tích hợp Chatbot hỗ trợ khách hàng |
| **Mã tài liệu** | `DOC-09-DEPLOY-OPS` |
| **Phiên bản** | 1.3 (27/11/2026: công cụ SQL độc lập, triển khai có kiểm tra điều kiện và phục hồi vào CSDL riêng) |
| **Chuẩn đầu ra đáp ứng** | CLO 4 – PI 4.1 (Triển khai môi trường thực tế, tài liệu cài đặt, sao lưu/phục hồi, HDSD & tài khoản thử) |
| **Phục vụ Báo cáo đồ án** | Chương 4 & Phụ lục bàn giao (Đáp ứng trọn vẹn 5 mục tài liệu tại Mục 14 PRD) |

---

## 1. Yêu cầu Môi trường & Phần mềm Cần Cài đặt

| Thành phần | Môi trường Phát triển (Dev) | Môi trường Triển khai Thử nghiệm (Production / IIS) |
| --- | --- | --- |
| **Hệ điều hành** | Windows 10 / Windows 11 (64-bit) | Windows 10/11 Pro hoặc Windows Server có bật **IIS** |
| **Nền tảng .NET** | **.NET 10.0 SDK** (`10.0.401`+) | **ASP.NET Core 10.0 Runtime – Windows Hosting Bundle** |
| **Hệ quản trị CSDL** | SQL Server Express (`SQLEXPRESS01`) / Developer / LocalDB | SQL Server Express hoặc Developer Edition + **SSMS** |
| **Mạng & Trình duyệt** | Chrome / Edge; không bắt buộc Internet khi chạy cơ bản | Mạng Wi-Fi / LAN nội bộ để thiết bị khác truy cập; Internet cho API Gemini |

---

## 2. Hướng dẫn Cài đặt trên Máy Phát triển (Development)

### Bước 1: Chuẩn bị mã nguồn và cấu hình chuỗi kết nối
1. Mở thư mục gốc dự án `d:\Demo-ThueXeMayTrucTuyen`.
2. Kiểm tra chuỗi kết nối trong `src/MotoRent.Web/appsettings.json` (không bật `MultipleActiveResultSets` để đảm bảo tính cô lập chuẩn mực cho `Serializable Transaction` trên SQL Server):
   ```json
   "ConnectionStrings": {
     "DefaultConnection": "Server=.\\SQLEXPRESS01;Database=MotoRentDb;Trusted_Connection=True;TrustServerCertificate=True"
   }
   ```
   *(Nếu máy dùng SQL Server mặc định đổi thành `Server=.`, nếu dùng LocalDB đổi thành `Server=(localdb)\\MSSQLLocalDB`)*.

### Bước 2: Cấu hình khóa Google Gemini API an toàn bằng User Secrets (`NFR-04`)
Chạy lệnh trong PowerShell tại thư mục `src/MotoRent.Web`:
```powershell
dotnet user-secrets init
dotnet user-secrets set "Gemini:ApiKey" "<NHAP_GEMINI_API_KEY_CUA_BAN>"
```

### Bước 3: Khởi tạo CSDL, Xuất Script SQL Bàn giao & Chạy ứng dụng
Trở về thư mục gốc dự án trước khi chạy các lệnh bên dưới:

```powershell
Set-Location D:\Demo-ThueXeMayTrucTuyen
dotnet ef database update --project src/MotoRent.Web
dotnet run --project src/MotoRent.Web
```
Khi khởi động lần đầu trên CSDL demo mới, `DbInitializer` nạp **1 Admin, 30 Khách hàng, 4 Loại xe, 20 Xe, 60 Đơn thuê (ngày tương đối) và 20 FAQ**. Công cụ xuất SQL lấy dữ liệu trực tiếp từ initializer trên CSDL tạm, không đọc CSDL đang sử dụng:

```powershell
dotnet run --project tools/MotoRent.DbTools -- export
```

Công cụ mặc định kết nối `.\SQLEXPRESS01`, không đọc connection string trong appsettings. Nếu dùng instance khác, thêm `--server TEN_MAY\INSTANCE` cho lệnh `export` hoặc `verify-backup`.

Tệp `scripts/schema-and-seed.sql` gồm migration idempotent và dữ liệu mẫu độc lập. Chọn một CSDL mới trong SSMS rồi chạy script; không cần khởi động ứng dụng để nạp dữ liệu. Khối dữ liệu chỉ chạy khi cả 10 bảng ứng dụng đều trống. Nếu đã có dữ liệu, script giữ nguyên và bỏ qua seed. Không xuất riêng migration đè lên tệp này vì sẽ mất phần dữ liệu mẫu.

---

## 3. Hướng dẫn Triển khai Thực tế trên IIS Windows & Mạng LAN (`PI 4.1`)

### Quy trình bằng script có kiểm tra điều kiện

Tại thư mục gốc dự án:

```powershell
dotnet publish src/MotoRent.Web/MotoRent.Web.csproj -c Release -o publish/MotoRent
powershell -NoProfile -File scripts/deploy-iis.ps1
```

Lệnh thứ hai chỉ in kế hoạch, không thay đổi máy. Để thực thi, mở **Windows PowerShell với Run as Administrator**, chọn đúng IPv4 của máy chủ và đường dẫn Hosting Bundle đã tải từ Microsoft:

```powershell
powershell -NoProfile -File scripts/deploy-iis.ps1 -Apply `
  -LanAddress 192.168.1.25 `
  -HostingBundleInstaller 'D:\Demo-ThueXeMayTrucTuyen\TestResults\installers\dotnet-hosting-10.0.15-win.exe'
```

Thay `192.168.1.25` bằng IP thực tế. Script kiểm tra chữ ký Microsoft trước khi cài; không tự khởi động lại Windows. Mặc định triển khai vào `C:\inetpub\wwwroot\MotoRent`, dùng CSDL riêng `MotoRentIisDemo`, site `MotoRent`, pool `MotoRentPool`, cổng `8088`. Chạy `-LanAddress 127.0.0.1` nếu chỉ muốn kiểm tra tại máy và chưa mở truy cập LAN.

Script khởi tạo CSDL một lần bằng tài khoản triển khai (`Database__InitializeOnly=true`), sau đó đặt `Database__InitializeOnStartup=false` cho IIS. Pool chỉ nhận `db_datareader` và `db_datawriter`; không chạy migration khi khởi động web. Khi cập nhật, giữ `web.config`, `appsettings*.json` và các ảnh đã có trong thư mục uploads. Firewall chỉ mở cổng đã chọn cho `LocalSubnet`, profile `Private/Domain`. Nếu cài đặt yêu cầu restart, thực hiện restart rồi chạy lại script.

Cấu hình `Gemini__ApiKey` trong collection `environmentVariables` của Application Pool `MotoRentPool` tại `system.applicationHost/applicationPools/add`; cần Windows Administrator. Giá trị nằm trong `applicationHost.config`; không ghi khóa vào `web.config`, `appsettings*.json` hoặc Git. User Secrets của tài khoản phát triển không tự được IIS Production đọc. Sau khi cấu hình, recycle pool và xác nhận chatbot trên IIS không fallback. HTTP 200 tại máy chủ chưa chứng minh truy cập được từ điện thoại.

**Trạng thái 27/11/2026:** IIS site `MotoRent` trên `MotoRentPool` tại `http://192.168.1.45:8088` trả HTTP 200 tại máy chủ và đã được cập nhật lên gói Release thống nhất sau khắc phục (`SHA-256: B81C1EFB64DC98F193757C6577FC0DDD22195B42DB4237D5A515415B2F5919A0`, xem [biên bản cập nhật IIS](verification/iis-update-2026-11-27.json)). `Gemini__ApiKey` đã được cấu hình trong collection `environmentVariables` của app pool, xác minh giá trị khớp User Secrets mà không ghi giá trị vào bằng chứng, pool ở trạng thái `Started`. Sau khi cập nhật mã mới, cả 10/10 bảng của `MotoRentIisDemo`, `web.config`, `appsettings*.json` và `wwwroot/uploads` giữ nguyên SHA-256; trang chủ, `/Vehicles` và một POST `/Chat/Ask` qua IIS trả HTTP 200 (`success=true`, `isFallback=false`, [biên bản Gemini qua IIS](verification/iis-gemini-2026-11-27.json)). Gemini Live 20/20 và review độc lập 20/20 đạt theo rubric được chạy trên Kestrel; không chạy đủ 20 câu qua IIS. Smoke dùng máy chủ gọi binding LAN; điện thoại/thiết bị thứ hai chưa kiểm tra.

### Cập nhật mã ứng dụng trên site đã cài đặt

Với site đang hoạt động và không có migration mới, dùng script cập nhật riêng (yêu cầu PowerShell 7 `pwsh`; truyền thêm `-Url http://<IP_LAN>:8088` nếu địa chỉ LAN khác mặc định) sau khi build, test và review:

```powershell
dotnet publish src/MotoRent.Web/MotoRent.Web.csproj -c Release --no-restore -o publish/MotoRent
pwsh -File scripts/update-iis.ps1
pwsh -File scripts/update-iis.ps1 -Apply
```

Lệnh không có `-Apply` chỉ in kế hoạch. Tài khoản thực thi cần quyền ghi thư mục site; script không thay đổi cấu hình IIS, app pool hay quyền SQL. `web.config` hiện có phải tắt cả `Database__InitializeOnStartup` và `Database__InitializeOnly`. Script giữ nguyên `web.config`, `appsettings*.json`, ảnh `wwwroot/uploads` và CSDL; không seed/migrate lại. Nếu bản mới cần đổi schema, phải lập và kiểm thử kế hoạch migration riêng trước.

Trước khi chép, script sao lưu các file sắp thay vào `TestResults/iis-update-<GUID>` và tạo `app_offline.htm` có dấu nhận diện của lượt cập nhật. Khi hoàn tất, đối chiếu SHA-256 DLL, gỡ đúng offline marker và kiểm tra trang chủ HTTP 200. Khi lỗi sau khi bắt đầu thay file, script phục hồi file cũ và bỏ file mới của lượt cập nhật; nếu marker đã bị thao tác khác thay đổi, script dừng để tránh ghi đè công việc đó. Giữ thư mục backup và `manifest.json` đến khi nghiệm thu xong. HTTP 200 từ máy chủ vẫn cần bổ sung kiểm tra từ điện thoại cùng LAN.

### Các bước cấu hình thủ công tương đương

#### Bước 1: Bật IIS và cài đặt .NET Hosting Bundle
1. Mở **Turn Windows features on or off** $\rightarrow$ tích bật **Internet Information Services (IIS)**.
2. Cài đặt gói **ASP.NET Core 10.0 Windows Hosting Bundle**, sau đó chạy `iisreset` trong PowerShell (Administrator).

#### Bước 2: Đóng gói ứng dụng (Publish Release)
```powershell
dotnet publish src/MotoRent.Web/MotoRent.Web.csproj -c Release -o publish/MotoRent
```
Sao chép bản publish vào thư mục site; giữ cấu hình máy chủ và ảnh upload khi cập nhật. Dùng tài khoản triển khai để tạo/migrate/seed CSDL trước khi chạy pool giới hạn quyền.

#### Bước 3: Cấp quyền SQL Server & Thư mục Upload cho IIS Application Pool
1. Mở **IIS Manager** $\rightarrow$ **Application Pools** $\rightarrow$ tạo Pool tên `MotoRentPool`, chọn **.NET CLR version = `No Managed Code`**.
2. Cấp quyền **Modify/Write** trên thư mục `C:\inetpub\wwwroot\MotoRent\wwwroot\uploads` cho tài khoản `IIS AppPool\MotoRentPool`.
3. Mở **SSMS** kết nối vào `.\SQLEXPRESS01`, chạy lệnh cấp quyền truy cập CSDL cho IIS Pool:
   ```sql
   USE [master];
   CREATE LOGIN [IIS AppPool\MotoRentPool] FROM WINDOWS;
   USE [MotoRentIisDemo];
   CREATE USER [IIS AppPool\MotoRentPool] FOR LOGIN [IIS AppPool\MotoRentPool];
   ALTER ROLE [db_datareader] ADD MEMBER [IIS AppPool\MotoRentPool];
   ALTER ROLE [db_datawriter] ADD MEMBER [IIS AppPool\MotoRentPool];
   ```

#### Bước 4: Tạo Website trên IIS, Cấu hình Khóa API & Mở Cổng Mạng LAN
1. Trong **IIS Manager** $\rightarrow$ **Sites** $\rightarrow$ **Add Website**:
   - **Site name:** `MotoRent` | **Application pool:** `MotoRentPool` | **Physical path:** `C:\inetpub\wwwroot\MotoRent`
   - **Binding:** `http`, IP address = IPv4 LAN cụ thể của máy chủ, Port = `8088` *(khi đưa lên Internet, dùng `https` với chứng chỉ SSL/TLS theo `NFR-12`)*.
2. Cấu hình khóa AI ở cấp app pool: mở **Configuration Editor** bằng Administrator tại `system.applicationHost/applicationPools`, chọn `MotoRentPool` và thêm `Gemini__ApiKey` vào collection `environmentVariables`. Sau khi lưu, recycle pool và kiểm tra chatbot gọi Gemini; không đặt khóa trong `web.config`/appsettings hoặc tài liệu/Git.
3. Mở cổng `8088` trên Windows Firewall để điện thoại/laptop khác cùng mạng Wi-Fi/LAN truy cập:
   ```powershell
   New-NetFirewallRule -DisplayName "MotoRent IIS Port 8088" -Direction Inbound -LocalPort 8088 -Protocol TCP -RemoteAddress LocalSubnet -Profile Private,Domain -Action Allow
   ```
4. Xem IPv4 máy chủ bằng `ipconfig` (ví dụ `192.168.1.25`), mở `http://192.168.1.25:8088` từ điện thoại cùng Wi-Fi để kiểm chứng.
5. Đặt `ConnectionStrings__DefaultConnection` trỏ đúng CSDL đã khởi tạo, `Database__InitializeOnStartup=false`, `Database__InitializeOnly=false`; bật `Load User Profile` cho pool để lưu khóa bảo vệ dữ liệu của ASP.NET Core.

---

## 4. Hướng dẫn Sao lưu (Backup) và Phục hồi (Restore) CSDL SQL Server

### 4.1. Sao lưu CSDL ra tệp `.bak`
Tạo thư mục sao lưu và cấp quyền ghi cho tài khoản dịch vụ SQL Server. Đổi tên CSDL/path cho đúng môi trường; dùng tên tệp mới theo thời điểm sao lưu:

```sql
BACKUP DATABASE [MotoRentDb]
TO DISK = N'D:\Backup\MotoRentDb_20261127_120000.bak'
WITH COPY_ONLY, CHECKSUM, NAME = N'MotoRentDb Full Backup', STATS = 10;
RESTORE VERIFYONLY
FROM DISK = N'D:\Backup\MotoRentDb_20261127_120000.bak'
WITH CHECKSUM;
```

### 4.2. Phục hồi CSDL từ tệp `.bak`
Phục hồi kiểm chứng vào **CSDL mới**, giữ CSDL đang phục vụ. Lấy tên logic của data/log từ `RESTORE FILELISTONLY`; thay các tên/path mẫu dưới đây bằng giá trị thực tế. Tài khoản SQL Server phải có quyền ghi thư mục đích.

```sql
USE [master];
RESTORE FILELISTONLY FROM DISK = N'D:\Backup\MotoRentDb_20261127_120000.bak';
IF DB_ID(N'MotoRent_RestoreCheck') IS NOT NULL
    THROW 50002, 'Choose a new restore database name.', 1;
RESTORE DATABASE [MotoRent_RestoreCheck]
FROM DISK = N'D:\Backup\MotoRentDb_20261127_120000.bak'
WITH CHECKSUM,
MOVE N'MotoRentDb' TO N'D:\SqlData\MotoRent_RestoreCheck.mdf',
MOVE N'MotoRentDb_log' TO N'D:\SqlData\MotoRent_RestoreCheck_log.ldf',
RECOVERY, STATS = 10;
DBCC CHECKDB ([MotoRent_RestoreCheck]) WITH NO_INFOMSGS, ALL_ERRORMSGS;
```

Đối chiếu số dòng, tài khoản, xe, đơn và thanh toán trước khi chuyển chuỗi kết nối ứng dụng sang bản phục hồi. Không dùng `WITH REPLACE` để thử nghiệm trên CSDL đang sử dụng. Sao lưu thêm `wwwroot/uploads` và cấu hình máy chủ ở nơi bảo mật; tệp `.bak` chỉ chứa dữ liệu SQL.

### 4.3. Kiểm chứng backup/restore tự động trên CSDL dùng một lần

```powershell
dotnet run --project tools/MotoRent.DbTools -- verify-backup
```

Công cụ tạo hai CSDL có tên `MotoRent_Backup_<GUID>` / `MotoRent_Restore_<GUID>`, sao lưu với checksum, phục hồi sang tên mới, chạy `DBCC CHECKDB` rồi so sánh SHA-256 dữ liệu của cả 10 bảng. Tệp backup tạm mặc định nằm tại `TestResults/database-backups`; cả tài khoản chạy lệnh và dịch vụ SQL Server phải truy cập được thư mục này. Có thể chỉ định thư mục phù hợp khác bằng `--backup-directory D:\ThuMucKiemThu`.

Sau đó công cụ dọn và xác minh đã xóa CSDL/tệp backup tạm, lưu minh chứng tại `TestResults/database-backup-restore.json` (hoặc đường dẫn `--output`). Nếu bất kỳ kiểm tra hay cleanup nào lỗi, công cụ trả mã lỗi và lưu bằng chứng thất bại. Cần SQL Server tại máy và quyền tạo/backup/restore/xóa CSDL tạm. Đây là kiểm chứng kỹ thuật, không thay thế sao lưu CSDL đang vận hành.

---

## 5. Danh sách Tài khoản Thử nghiệm & Tóm tắt Hướng dẫn Sử dụng

### 5.1. Danh sách Tài khoản Thử nghiệm (Seed Accounts)
| STT | Vai trò | Email đăng nhập | Mật khẩu | Mục đích kiểm thử nhanh |
| :---: | --- | --- | --- | --- |
| 1 | **Quản trị viên (`Admin`)** | `admin@motorent.vn` | `Admin@123` | Duyệt đơn, xử lý No-show, giao/trả xe, quyết toán cọc, thống kê, quản trị xe & FAQ |
| 2 | **Khách hàng 1 (`Customer`)** | `nguyenvana@gmail.com` | `Khach@123` | Xem chấm đỏ thông báo *Đơn của tôi*, hủy ngay đơn `Pending`, gửi yêu cầu hủy đơn `Confirmed` |
| 3 | **Khách hàng 2 (`Customer`)** | `tranthib@gmail.com` | `Khach@123` | Có đơn chồng lịch với Khách 1 để kiểm thử chặn trùng lịch và đơn đang thuê để test trả xe |
| 4 | **Khách hàng 3 – 30** | `khach03@motorent.vn` .. `khach30@motorent.vn` | `Khach@123` | Bộ dữ liệu thử nghiệm phân tải 60 đơn thuê |

### 5.2. Hướng dẫn Sử dụng Tóm tắt theo Vai trò
- **Khách hàng:** (1) Lọc xe trống theo ngày giờ tại `/Vehicles` $\rightarrow$ (2) Hỏi Chatbot tư vấn nếu cần $\rightarrow$ (3) Chọn xe, xem giá tạm tính theo chu kỳ 24h và gửi đơn tại `/Booking/Create` $\rightarrow$ (4) Theo dõi trạng thái tại `/MyOrders` (tự hủy ngay nếu đơn còn `Chờ xác nhận` hoặc gửi yêu cầu hủy nếu đơn `Đã xác nhận`), mang CCCD + GPLX gốc ra quầy nhận xe & đặt cọc.
- **Quản trị viên:** (1) Quản lý loại xe & đội xe tại `/Admin/Vehicles` $\rightarrow$ (2) Mở `/Admin/Orders` xác nhận đơn (hệ thống tự chặn nếu trùng lịch), xử lý yêu cầu hủy hoặc hủy `No-show` đơn quá hẹn $\rightarrow$ (3) Lập biên bản Giao xe thu cọc, sau đó lập biên bản Nhận trả xe, bật cấn trừ cọc (nếu có) và tích xác nhận Chốt quyết toán $\rightarrow$ (4) Đối chiếu doanh thu ròng tại `/Admin/Reports` và cập nhật chính sách tại `/Admin/PolicyFaqs`.
