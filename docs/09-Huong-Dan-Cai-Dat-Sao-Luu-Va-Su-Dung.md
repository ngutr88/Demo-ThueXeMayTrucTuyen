# Tài liệu 09: Hướng dẫn Cài đặt, Triển khai IIS LAN, Sao lưu CSDL & Hướng dẫn Sử dụng

| Thông tin | Chi tiết |
| --- | --- |
| **Dự án** | **MotoRent** – Ứng dụng web cho thuê xe máy trực tuyến tích hợp Chatbot hỗ trợ khách hàng |
| **Mã tài liệu** | `DOC-09-DEPLOY-OPS` |
| **Phiên bản** | 1.2 (Chuẩn hóa Connection String an toàn cho `Serializable Transaction` & bổ sung xuất Script SQL) |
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
```powershell
dotnet ef database update --project src/MotoRent.Web
dotnet ef migrations script --idempotent --project src/MotoRent.Web --output scripts/schema-and-seed.sql
dotnet run --project src/MotoRent.Web
```
Khi khởi động lần đầu, `DbInitializer` tự động nạp đủ **1 Admin, 30 Khách hàng, 4 Loại xe, 20 Xe, 60 Đơn thuê (theo ngày tương đối) và 20 cặp FAQ**. Nếu cài đặt mới trên máy chủ chỉ có SSMS, có thể chạy trực tiếp tệp `scripts/schema-and-seed.sql` rồi khởi động web để tự nạp dữ liệu mẫu.

---

## 3. Hướng dẫn Triển khai Thực tế trên IIS Windows & Mạng LAN (`PI 4.1`)

### Bước 1: Bật IIS và cài đặt .NET Hosting Bundle
1. Mở **Turn Windows features on or off** $\rightarrow$ tích bật **Internet Information Services (IIS)**.
2. Cài đặt gói **ASP.NET Core 10.0 Windows Hosting Bundle**, sau đó chạy `iisreset` trong PowerShell (Administrator).

### Bước 2: Đóng gói ứng dụng (Publish Release)
```powershell
dotnet publish src/MotoRent.Web/MotoRent.Web.csproj -c Release -o C:\inetpub\wwwroot\MotoRent
```

### Bước 3: Cấp quyền SQL Server & Thư mục Upload cho IIS Application Pool
1. Mở **IIS Manager** $\rightarrow$ **Application Pools** $\rightarrow$ tạo Pool tên `MotoRentPool`, chọn **.NET CLR version = `No Managed Code`**.
2. Cấp quyền **Modify/Write** trên thư mục `C:\inetpub\wwwroot\MotoRent\wwwroot\uploads` cho tài khoản `IIS AppPool\MotoRentPool`.
3. Mở **SSMS** kết nối vào `.\SQLEXPRESS01`, chạy lệnh cấp quyền truy cập CSDL cho IIS Pool:
   ```sql
   USE [master];
   CREATE LOGIN [IIS AppPool\MotoRentPool] FROM WINDOWS;
   USE [MotoRentDb];
   CREATE USER [IIS AppPool\MotoRentPool] FOR LOGIN [IIS AppPool\MotoRentPool];
   ALTER ROLE [db_datareader] ADD MEMBER [IIS AppPool\MotoRentPool];
   ALTER ROLE [db_datawriter] ADD MEMBER [IIS AppPool\MotoRentPool];
   ```

### Bước 4: Tạo Website trên IIS, Cấu hình Khóa API & Mở Cổng Mạng LAN
1. Trong **IIS Manager** $\rightarrow$ **Sites** $\rightarrow$ **Add Website**:
   - **Site name:** `MotoRent` | **Application pool:** `MotoRentPool` | **Physical path:** `C:\inetpub\wwwroot\MotoRent`
   - **Binding:** `http`, IP address = `All Unassigned`, Port = `8088` *(khi đưa lên Internet, thêm Binding `https` cổng `443` với chứng chỉ SSL/TLS theo `NFR-12`)*.
2. Cấu hình biến môi trường khóa AI: Chọn site `MotoRent` $\rightarrow$ **Configuration Editor** $\rightarrow$ `system.webServer/aspNetCore` $\rightarrow$ `environmentVariables` $\rightarrow$ thêm `Name = Gemini__ApiKey`, `Value = <API_KEY>`.
3. Mở cổng `8088` trên Windows Firewall để điện thoại/laptop khác cùng mạng Wi-Fi/LAN truy cập:
   ```powershell
   New-NetFirewallRule -DisplayName "MotoRent IIS Port 8088" -Direction Inbound -LocalPort 8088 -Protocol TCP -Action Allow
   ```
4. Xem IPv4 máy chủ bằng `ipconfig` (ví dụ `192.168.1.25`), mở `http://192.168.1.25:8088` từ điện thoại cùng Wi-Fi để kiểm chứng.

---

## 4. Hướng dẫn Sao lưu (Backup) và Phục hồi (Restore) CSDL SQL Server

### 4.1. Sao lưu CSDL ra tệp `.bak`
```sql
BACKUP DATABASE [MotoRentDb]
TO DISK = N'D:\Backup\MotoRentDb_Backup.bak'
WITH FORMAT, INIT, NAME = N'MotoRentDb Full Backup', STATS = 10;
```

### 4.2. Phục hồi CSDL từ tệp `.bak`
```sql
USE [master];
ALTER DATABASE [MotoRentDb] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;

RESTORE DATABASE [MotoRentDb]
FROM DISK = N'D:\Backup\MotoRentDb_Backup.bak'
WITH REPLACE, STATS = 10;

ALTER DATABASE [MotoRentDb] SET MULTI_USER;
```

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
