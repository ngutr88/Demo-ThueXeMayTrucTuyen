# Tài liệu 03: Thiết kế Cơ sở Dữ liệu, Từ điển Dữ liệu 10 Bảng & Chống Trùng Lịch Đồng Thời

| Thông tin | Chi tiết |
| --- | --- |
| **Dự án** | **MotoRent** – Ứng dụng web cho thuê xe máy trực tuyến tích hợp Chatbot hỗ trợ khách hàng |
| **Mã tài liệu** | `DOC-03-DATABASE` |
| **Phiên bản** | 1.3 (27/11/2026 – Đồng bộ khóa tạo đơn, xác nhận và sổ tiền với mã nguồn) |
| **Chuẩn đầu ra đáp ứng** | CLO 2 – PI 2.1 (Thiết kế cấu trúc dữ liệu); CLO 3 – PI 3.1 (Thi công dữ liệu & toàn vẹn) |
| **Phục vụ Báo cáo đồ án** | Chương 3 – Thiết kế hệ thống (Mục Thiết kế CSDL & Xử lý giao dịch đồng thời) |

---

## 1. Tổng quan Thiết kế Cơ sở Dữ liệu

- **Hệ quản trị CSDL:** Microsoft SQL Server (`SQLEXPRESS01` / `SQL Server Developer` / `MSSQLLocalDB`), tên CSDL `MotoRentDb`.
- **Chuẩn thời gian:** Mọi cột `DATETIME2` lưu thống nhất theo múi giờ Việt Nam **`UTC+7`** thông qua lớp tiện ích `VietnamTime.Now` để không lệch giờ giữa máy Dev và máy chủ IIS.
- **Số lượng bảng:** **10 bảng thực thể** đồng bộ tuyệt đối từng tên cột và kiểu dữ liệu giữa Sơ đồ ERD, Từ điển dữ liệu và lớp Entity C#.

---

## 2. Sơ đồ Thực thể Liên kết (ERD – Khớp 100% với Từ điển Dữ liệu)

```mermaid
erDiagram
    Users ||--o{ RentalOrders : "Customer dat thue"
    Users ||--o{ Payments : "Admin ghi nhan"
    Users ||--o{ HandoverRecords : "Admin lap bien ban"
    Users ||--o{ CancelRequests : "Admin xu ly huy (nullable)"
    Users ||--o{ OrderStatusHistories : "Nguoi chuyen TT (nullable)"
    Users ||--o{ ChatLogs : "Gui cau hoi (nullable)"

    VehicleTypes ||--o{ Vehicles : "Phan loai xe"
    Vehicles ||--o{ RentalOrders : "Duoc dat thue"

    RentalOrders ||--o{ Payments : "So giao dich tien"
    RentalOrders ||--o{ HandoverRecords : "Bien ban Giao/Tra"
    RentalOrders ||--o{ CancelRequests : "Yeu cau huy don Confirmed"
    RentalOrders ||--o{ OrderStatusHistories : "Lich su trang thai"

    Users {
        int Id PK
        nvarchar FullName
        nvarchar Email UK
        nvarchar PhoneNumber UK
        nvarchar Address "Nullable"
        nvarchar DriverLicenseNo "Nullable"
        nvarchar PasswordHash
        int Role "0=Customer, 1=Admin"
        bit IsActive
        int FailedLoginCount
        datetime2 LockoutEnd "Nullable"
        int LateCancelOrNoShowCount
        datetime2 CreatedAt
    }

    VehicleTypes {
        int Id PK
        nvarchar Name UK
        decimal DefaultDeposit
        nvarchar Description "Nullable"
        bit IsActive
    }

    Vehicles {
        int Id PK
        int VehicleTypeId FK
        nvarchar LicensePlate UK
        nvarchar Brand
        nvarchar ModelName
        int ManufactureYear
        nvarchar Color
        decimal DailyPrice
        decimal DepositAmount
        nvarchar ImageUrl "Nullable"
        nvarchar Description "Nullable"
        int Status "0=Available, 1=Maintenance, 2=Retired"
        datetime2 LastScheduleSyncAt "Nullable"
        datetime2 CreatedAt
        rowversion RowVersion
    }

    RentalOrders {
        int Id PK
        nvarchar OrderCode UK
        int UserId FK
        int VehicleId FK
        datetime2 PickupExpectedAt
        datetime2 ReturnExpectedAt
        int RentalDays
        decimal UnitPriceSnapshot
        decimal ExpectedRentalAmount
        decimal RequiredDeposit
        int Status "0=Pending..5=Cancelled"
        int CancelSubType "0=None..5=NoShow"
        bit HasUnreadCustomerUpdate
        nvarchar CustomerNote "Nullable"
        nvarchar RejectOrCancelReason "Nullable"
        datetime2 PickupActualAt "Nullable"
        datetime2 ReturnActualAt "Nullable"
        datetime2 CreatedAt
        rowversion RowVersion
    }

    Payments {
        int Id PK
        int RentalOrderId FK
        int PaymentType "0=RentalFee..4=Refund"
        int SurchargeCategory "Nullable"
        decimal Amount
        int PaymentMethod "0=Cash, 1=BankTransfer, 2=DepositOffset"
        datetime2 PaidAt
        nvarchar Note "Nullable"
        int RecordedByAdminId FK
    }

    HandoverRecords {
        int Id PK
        int RentalOrderId FK
        int HandoverType "0=Pickup, 1=Return"
        datetime2 HandoverAt
        int OdometerKm "Nullable"
        nvarchar FuelLevel "Nullable"
        nvarchar VehicleCondition
        nvarchar Note "Nullable"
        int AdminId FK
    }

    CancelRequests {
        int Id PK
        int RentalOrderId FK
        nvarchar Reason
        int Status "0=Pending, 1=Approved, 2=Rejected"
        bit IsWithin24Hours
        datetime2 RequestedAt
        datetime2 ProcessedAt "Nullable"
        int ProcessedByAdminId FK "Nullable"
        nvarchar AdminResponseNote "Nullable"
    }

    OrderStatusHistories {
        int Id PK
        int RentalOrderId FK
        int OldStatus "Nullable"
        int NewStatus
        int ChangedByUserId FK "Nullable khi he thong tu dong ExpiredPending"
        nvarchar Note "Nullable"
        datetime2 ChangedAt
    }

    PolicyFaqs {
        int Id PK
        nvarchar Category
        nvarchar Question
        nvarchar Answer
        nvarchar Keywords "Nullable"
        int DisplayOrder
        bit IsActive
        datetime2 UpdatedAt
    }

    ChatLogs {
        int Id PK
        int UserId FK "Nullable"
        nvarchar SessionId
        nvarchar UserQuestion
        nvarchar BotAnswer
        int Status "0=Success, 1=FallbackError, 2=RateLimited"
        int LatencyMs
        datetime2 CreatedAt
    }
```

---

## 3. Định nghĩa Các Kiểu Liệt Kê (Domain Enums trong C#)

| Tên Enum | Giá trị & Ý nghĩa |
| --- | --- |
| `UserRole` | `Customer = 0`, `Admin = 1` |
| `VehicleStatus` | `Available = 0` (Sẵn sàng), `Maintenance = 1` (Đang bảo trì), `Retired = 2` (Ngừng cho thuê) |
| `RentalOrderStatus` | `Pending = 0`, `Confirmed = 1` *(Giữ xe)*, `InProgress = 2` *(Giữ xe)*, `Completed = 3`, `Rejected = 4`, `Cancelled = 5` |
| `CancelSubType` | `None = 0`, `CustomerSelfCancelled = 1` (Khách tự hủy đơn `Pending`), `ApprovedCancelRequest = 2` (Admin duyệt yêu cầu hủy đơn `Confirmed`), `AdminCancelled = 3` (Admin chủ động hủy), `ExpiredPending = 4` (Đơn `Pending` quá giờ nhận), `NoShow = 5` (Đơn `Confirmed` khách không đến nhận) |
| `PaymentType` | `RentalFee = 0` (Thu tiền thuê), `Deposit = 1` (Thu cọc giữ hộ), `Surcharge = 2` (Thu phí phát sinh), `DepositRefund = 3` (**Tiền cọc thực tế trả lại khách**), `Refund = 4` (Hoàn trả doanh thu tiền thuê/phí) |
| `SurchargeCategory` | `LateFee = 0` (Trả trễ), `DamageOrLoss = 1` (Hư hỏng/mất phụ kiện), `Other = 2` (Phụ phí khác) |
| `PaymentMethod` | `Cash = 0` (Tiền mặt), `BankTransfer = 1` (Chuyển khoản), `DepositOffset = 2` (**Khấu trừ trực tiếp từ tiền cọc đang giữ**) |
| `HandoverType` | `Pickup = 0` (Giao xe), `Return = 1` (Nhận trả xe) |
| `CancelRequestStatus` | `Pending = 0`, `Approved = 1`, `Rejected = 2` |
| `ChatLogStatus` | `Success = 0`, `FallbackError = 1`, `RateLimited = 2` |

---

## 4. Từ điển Dữ liệu Chi tiết Cho Đủ 10 Bảng (Data Dictionary)

### 4.1. Bảng `Users` (Tài khoản người dùng)
| Cột | Kiểu SQL Server | Null? | Ràng buộc / Mặc định | Mô tả |
| --- | --- | :---: | --- | --- |
| `Id` | `INT IDENTITY(1,1)` | Không | `PK_Users` | Khóa chính |
| `FullName` | `NVARCHAR(100)` | Không | — | Họ và tên |
| `Email` | `NVARCHAR(150)` | Không | `UQ_Users_Email` | Email đăng nhập duy nhất |
| `PhoneNumber` | `NVARCHAR(20)` | Không | `UQ_Users_PhoneNumber` | Số điện thoại duy nhất |
| `Address` | `NVARCHAR(250)` | Có | — | Địa chỉ liên hệ / lưu trú |
| `DriverLicenseNo` | `NVARCHAR(30)` | Có | — | Số GPLX khai báo trước |
| `PasswordHash` | `NVARCHAR(500)` | Không | — | Chuỗi băm `PasswordHasher<User>` |
| `Role` | `INT` | Không | Default `0` (`Customer`) | `0 = Customer`, `1 = Admin` |
| `IsActive` | `BIT` | Không | Default `1` | Trạng thái hoạt động |
| `FailedLoginCount` | `INT` | Không | Default `0` | Đếm số lần sai mật khẩu liên tiếp |
| `LockoutEnd` | `DATETIME2` | Có | — | Thời điểm hết khóa tạm (`UTC+7`) |
| `LateCancelOrNoShowCount` | `INT` | Không | Default `0`, `CK >= 0` | Số lần hủy đơn `Confirmed` `< 24h` hoặc `NoShow` |
| `CreatedAt` | `DATETIME2` | Không | — | Thời điểm tạo tài khoản (`UTC+7`) |

### 4.2. Bảng `VehicleTypes` (Danh mục loại xe)
| Cột | Kiểu SQL Server | Null? | Ràng buộc / Mặc định | Mô tả |
| --- | --- | :---: | --- | --- |
| `Id` | `INT IDENTITY(1,1)` | Không | `PK_VehicleTypes` | Khóa chính |
| `Name` | `NVARCHAR(80)` | Không | `UQ_VehicleTypes_Name` | Tên loại xe (`Xe số`, `Xe tay ga`, `Xe côn tay`, `Xe máy điện`) |
| `DefaultDeposit` | `DECIMAL(18,0)` | Không | `CK >= 0`, Default `1000000` | Mức cọc gợi ý mặc định (VND) |
| `Description` | `NVARCHAR(300)` | Có | — | Mô tả loại xe |
| `IsActive` | `BIT` | Không | Default `1` | Đang sử dụng |

### 4.3. Bảng `Vehicles` (Đội xe cửa hàng)
| Cột | Kiểu SQL Server | Null? | Ràng buộc / Mặc định | Mô tả |
| --- | --- | :---: | --- | --- |
| `Id` | `INT IDENTITY(1,1)` | Không | `PK_Vehicles` | Khóa chính |
| `VehicleTypeId` | `INT` | Không | `FK_Vehicles_VehicleTypes` (`Restrict`) | Loại xe |
| `LicensePlate` | `NVARCHAR(20)` | Không | `UQ_Vehicles_LicensePlate` | Biển số duy nhất (`20B1-123.45`) |
| `Brand` | `NVARCHAR(50)` | Không | — | Hãng xe (`Honda`, `Yamaha`, `VinFast`...) |
| `ModelName` | `NVARCHAR(100)` | Không | — | Dòng xe (`Vision 110`, `Wave Alpha`...) |
| `ManufactureYear` | `INT` | Không | `CK BETWEEN 2010 AND 2035` | Năm sản xuất |
| `Color` | `NVARCHAR(50)` | Không | — | Màu sắc |
| `DailyPrice` | `DECIMAL(18,0)` | Không | `CK_Vehicles_DailyPrice > 0` | Đơn giá thuê 1 ngày 24h (VND) |
| `DepositAmount` | `DECIMAL(18,0)` | Không | `CK_Vehicles_Deposit >= 0` | Tiền cọc yêu cầu tại quầy (VND) |
| `ImageUrl` | `NVARCHAR(300)` | Có | — | Đường dẫn ảnh đại diện |
| `Description` | `NVARCHAR(1000)` | Có | — | Thông số & phụ kiện đi kèm |
| `Status` | `INT` | Không | Default `0` (`Available`) | `0=Sẵn sàng`, `1=Bảo trì`, `2=Ngừng cho thuê` |
| `LastScheduleSyncAt` | `DATETIME2` | Có | — | Cập nhật mỗi lần xác nhận đơn để nhảy `RowVersion` |
| `CreatedAt` | `DATETIME2` | Không | — | Thời điểm thêm xe (`UTC+7`) |
| `RowVersion` | `ROWVERSION` | Không | `[Timestamp]` | Khóa lạc quan chống xác nhận đồng thời |

### 4.4. Bảng `RentalOrders` (Đơn đặt thuê xe)
| Cột | Kiểu SQL Server | Null? | Ràng buộc / Mặc định | Mô tả |
| --- | --- | :---: | --- | --- |
| `Id` | `INT IDENTITY(1,1)` | Không | `PK_RentalOrders` | Khóa chính |
| `OrderCode` | `NVARCHAR(30)` | Không | `UQ_RentalOrders_OrderCode` | Mã đơn (`MR-yyyyMMdd-xxxx`) |
| `UserId` | `INT` | Không | `FK_RentalOrders_Users` (`Restrict`) | Khách hàng sở hữu đơn |
| `VehicleId` | `INT` | Không | `FK_RentalOrders_Vehicles` (`Restrict`) | Xe được thuê |
| `PickupExpectedAt` | `DATETIME2` | Không | — | Giờ nhận dự kiến (`UTC+7`) |
| `ReturnExpectedAt` | `DATETIME2` | Không | `CK (ReturnExpectedAt > PickupExpectedAt)` | Giờ trả dự kiến (`UTC+7`) |
| `RentalDays` | `INT` | Không | `CK (RentalDays >= 1)` | Số ngày tính theo `(totalMinutes + 1439) / 1440` |
| `UnitPriceSnapshot` | `DECIMAL(18,0)` | Không | `CK > 0` | Đơn giá ngày chụp cứng lúc đặt |
| `ExpectedRentalAmount`| `DECIMAL(18,0)` | Không | `CK >= 0` | Tiền thuê dự kiến (`RentalDays * UnitPriceSnapshot`) |
| `RequiredDeposit` | `DECIMAL(18,0)` | Không | `CK >= 0` | Tiền cọc yêu cầu chụp cứng lúc đặt |
| `Status` | `INT` | Không | Default `0` (`Pending`) | 6 trạng thái chuẩn PRD |
| `CancelSubType` | `INT` | Không | Default `0` (`None`) | Phân loại lý do hủy (`CustomerSelf`..`NoShow`) |
| `HasUnreadCustomerUpdate` | `BIT` | Không | Default `0` | Bật `1` khi Admin đổi trạng thái để báo cho khách |
| `CustomerNote` | `NVARCHAR(500)` | Có | — | Ghi chú của khách |
| `RejectOrCancelReason`| `NVARCHAR(500)` | Có | — | Lý do từ chối hoặc hủy |
| `PickupActualAt` | `DATETIME2` | Có | — | Giờ giao xe thực tế |
| `ReturnActualAt` | `DATETIME2` | Có | — | Giờ trả xe thực tế |
| `CreatedAt` | `DATETIME2` | Không | — | Thời điểm tạo đơn (`UTC+7`) |
| `RowVersion` | `ROWVERSION` | Không | `[Timestamp]` | Chống ghi đè trạng thái trên cùng 1 đơn |

### 4.5. Bảng `Payments` (Sổ giao dịch tài chính)
| Cột | Kiểu SQL Server | Null? | Ràng buộc / Mặc định | Mô tả |
| --- | --- | :---: | --- | --- |
| `Id` | `INT IDENTITY(1,1)` | Không | `PK_Payments` | Khóa chính |
| `RentalOrderId` | `INT` | Không | `FK_Payments_RentalOrders` (`Restrict`) | Đơn thuê liên quan |
| `PaymentType` | `INT` | Không | — | `0=RentalFee, 1=Deposit, 2=Surcharge, 3=DepositRefund, 4=Refund` |
| `SurchargeCategory` | `INT` | Có | — | Phân loại nếu `PaymentType = Surcharge` (`LateFee`, `Damage`, `Other`) |
| `Amount` | `DECIMAL(18,0)` | Không | `CK_Payments_Amount > 0` | Số tiền giao dịch dương (VND) |
| `PaymentMethod` | `INT` | Không | Default `0` (`Cash`) | `0=Cash, 1=BankTransfer, 2=DepositOffset` |
| `PaidAt` | `DATETIME2` | Không | — | Thời điểm thu/chi (`UTC+7`) |
| `Note` | `NVARCHAR(500)` | Có | — | Diễn giải chi tiết |
| `RecordedByAdminId` | `INT` | Không | `FK_Payments_Users` (`Restrict`) | Quản trị viên ghi nhận |

### 4.6. Bảng `HandoverRecords` (Biên bản giao & nhận trả xe)
| Cột | Kiểu SQL Server | Null? | Ràng buộc / Mặc định | Mô tả |
| --- | --- | :---: | --- | --- |
| `Id` | `INT IDENTITY(1,1)` | Không | `PK_HandoverRecords` | Khóa chính |
| `RentalOrderId` | `INT` | Không | `FK_Handover_RentalOrders` (`Restrict`) | Đơn thuê |
| `HandoverType` | `INT` | Không | `UQ_Handover_Order_Type (RentalOrderId, HandoverType)` | `0=Pickup` (Giao xe), `1=Return` (Nhận trả) |
| `HandoverAt` | `DATETIME2` | Không | — | Thời điểm bàn giao thực tế (`UTC+7`) |
| `OdometerKm` | `INT` | Có | `CK >= 0` | Số công-tơ-mét |
| `FuelLevel` | `NVARCHAR(50)` | Có | — | Mức xăng / phần trăm pin |
| `VehicleCondition` | `NVARCHAR(500)` | Không | — | Tình trạng vỏ xe, gương, phanh, mũ bảo hiểm |
| `Note` | `NVARCHAR(500)` | Có | — | Ghi chú kèm theo |
| `AdminId` | `INT` | Không | `FK_Handover_Users` (`Restrict`) | Quản trị viên lập biên bản |

### 4.7. Bảng `CancelRequests` (Yêu cầu hủy của khách đối với đơn `Confirmed`)
| Cột | Kiểu SQL Server | Null? | Ràng buộc / Mặc định | Mô tả |
| --- | --- | :---: | --- | --- |
| `Id` | `INT IDENTITY(1,1)` | Không | `PK_CancelRequests` | Khóa chính |
| `RentalOrderId` | `INT` | Không | `FK_CancelRequests_RentalOrders` (`Restrict`) | Đơn `Confirmed` xin hủy |
| `Reason` | `NVARCHAR(500)` | Không | — | Lý do khách yêu cầu hủy |
| `Status` | `INT` | Không | Default `0` (`Pending`) | `0=Pending, 1=Approved, 2=Rejected` |
| `IsWithin24Hours` | `BIT` | Không | Default `0` | Đánh dấu `1` nếu gửi yêu cầu cách `PickupExpectedAt` `< 24h` |
| `RequestedAt` | `DATETIME2` | Không | — | Thời điểm khách gửi (`UTC+7`) |
| `ProcessedAt` | `DATETIME2` | Có | — | Thời điểm Admin xử lý |
| `ProcessedByAdminId` | `INT` | Có | `FK_CancelRequests_Users` (`Restrict`) | Admin xử lý (Null khi còn `Pending`) |
| `AdminResponseNote` | `NVARCHAR(500)` | Có | — | Phản hồi của Admin |

### 4.8. Bảng `OrderStatusHistories` (Nhật ký chuyển trạng thái đơn)
| Cột | Kiểu SQL Server | Null? | Ràng buộc / Mặc định | Mô tả |
| --- | --- | :---: | --- | --- |
| `Id` | `INT IDENTITY(1,1)` | Không | `PK_OrderStatusHistories` | Khóa chính |
| `RentalOrderId` | `INT` | Không | `FK_History_RentalOrders` (`Cascade` hoặc `Restrict`) | Đơn thuê |
| `OldStatus` | `INT` | Có | — | Trạng thái trước đó (`Null` khi mới khởi tạo đơn) |
| `NewStatus` | `INT` | Không | — | Trạng thái mới |
| `ChangedByUserId` | `INT` | **Có** | `FK_History_Users` (`Restrict`) | Người thực hiện (`Null` khi hệ thống tự động đóng `ExpiredPending`) |
| `Note` | `NVARCHAR(500)` | Có | — | Ghi chú chuyển trạng thái |
| `ChangedAt` | `DATETIME2` | Không | — | Thời điểm chuyển (`UTC+7`) |

### 4.9. Bảng `PolicyFaqs` & Bảng `ChatLogs`
| Bảng | Cột & Kiểu dữ liệu chi tiết |
| --- | --- |
| **`PolicyFaqs`** | `Id (INT PK)`, `Category (NVARCHAR(80) NOT NULL)`, `Question (NVARCHAR(300) NOT NULL)`, `Answer (NVARCHAR(1500) NOT NULL)`, `Keywords (NVARCHAR(300) NULL)`, `DisplayOrder (INT NOT NULL DEFAULT 0)`, `IsActive (BIT NOT NULL DEFAULT 1)`, `UpdatedAt (DATETIME2 NOT NULL)`. |
| **`ChatLogs`** | `Id (INT PK)`, `UserId (INT NULL, FK_ChatLogs_Users)`, `SessionId (NVARCHAR(100) NOT NULL)`, `UserQuestion (NVARCHAR(500) NOT NULL)`, `BotAnswer (NVARCHAR(3000) NOT NULL)`, `Status (INT NOT NULL)`, `LatencyMs (INT NOT NULL DEFAULT 0)`, `CreatedAt (DATETIME2 NOT NULL)`. |

---

## 5. Quy tắc Tổng hợp 5 Khoản Tiền & Chống Trùng Lịch Đồng Thời (`BR-09`, `BR-12`)

### 5.1. Công thức tổng hợp trên bảng `Payments`
- `TotalRentalPaid = SUM(Amount) WHERE PaymentType = RentalFee`
- `TotalSurchargePaid = SUM(Amount) WHERE PaymentType = Surcharge`
- `TotalRevenueRefunded = SUM(Amount) WHERE PaymentType = Refund`
- `TotalDepositCollected = SUM(Amount) WHERE PaymentType = Deposit`
- `TotalDepositRefunded = SUM(Amount) WHERE PaymentType = DepositRefund` *(tiền thực trả lại tay khách)*
- `TotalDepositOffset = SUM(Amount) WHERE PaymentMethod = DepositOffset AND PaymentType IN (RentalFee, Surcharge)`
- **`DepositHeld = TotalDepositCollected - TotalDepositRefunded - TotalDepositOffset`**
- **`NetRevenue = TotalRentalPaid + TotalSurchargePaid - TotalRevenueRefunded`**

### 5.2. Hai lớp phòng vệ Chống Trùng Lịch Đồng Thời & Bắt SQL Deadlock (`1205`)
1. **Lớp 1 (EF Core Transaction `Serializable` + Khóa đơn và cập nhật xe):** `ConfirmOrderAsync` khóa `RentalOrders(Id)` qua `OrderMutationLock` (`UPDLOCK, HOLDLOCK`), đọc lại trạng thái và kiểm tra hạn nhận. Với đơn còn hạn, thực hiện `UPDATE Vehicles SET LastScheduleSyncAt = @now WHERE Id = @vehicleId AND Status = 0`; lệnh cập nhật giữ khóa xe trong transaction và làm tăng `Vehicle.RowVersion`. Sau đó mới truy vấn lịch trùng `BR-06` và lưu `Confirmed`/lịch sử. Bắt `DbUpdateConcurrencyException` và SQL `1205` (Deadlock), `50001` (Trigger Overlap), `2601`/`2627` (Unique) để rollback và trả thông báo xung đột. Đơn hết hạn được commit sang `Cancelled/ExpiredPending` và trả `ORDER_EXPIRED`.
2. **Lớp 2 (SQL Trigger `TRG_RentalOrders_PreventOverlap`):** Chặn trực tiếp ở tầng SQL Server mọi thao tác tạo ra 2 đơn cùng `VehicleId` có `Status IN (1, 2)` chồng khoảng `[PickupExpectedAt, ReturnExpectedAt)`.

### 5.3. Khóa khi tạo đơn và ghi sổ tiền
- **Tạo đơn:** Transaction `ReadCommitted` khóa `Users(Id)` bằng `UPDLOCK, HOLDLOCK` trước khi kiểm tra trùng `Pending` và số đơn còn hạn (tối đa 3). Khóa giữ đến khi lưu đơn/lịch sử và commit. Giá, cọc, số ngày và tiền thuê được lấy từ cùng kết quả kiểm tra khả dụng.
- **Thu chi/giao/trả:** `PaymentService.AddPaymentAsync`, `RecordPickupAsync` và `RecordReturnAndSettleAsync` cùng dùng `OrderMutationLock.Query` trên `RentalOrders(Id)` sau khi mở transaction. Khóa được giữ trước lúc đọc `Payments` đến hết ghi/commit, bảo vệ số dư cọc khi hoàn/hoàn, hoàn/cấn trừ hoặc hoàn/quyết toán chạy đồng thời.
- **Số dư âm:** `GetOrderFinancialSummaryAsync` giữ đúng phép trừ, không ép về 0. Số dư âm chặn hoàn/cấn trừ tiếp và quyết toán (`INVALID_DEPOSIT_BALANCE`), đồng thời preview trả lỗi để yêu cầu đối soát. Đây là kiểm tra trên sổ tiền của từng đơn tại tầng dịch vụ; công thức tổng hợp nhiều dòng không phải ràng buộc `CHECK` đơn dòng của SQL.
- **Tổng toàn cửa hàng:** `ReportService` cũng giữ phép trừ gốc; báo cáo/dashboard cảnh báo khi tổng cọc âm. Tổng hiện tại lấy toàn bộ lịch sử, độc lập bộ lọc kỳ doanh thu. Đối soát từng đơn vẫn cần thiết vì các số dư trái dấu có thể bù nhau trong tổng.
- **Giao/trả:** Giao xe khóa thêm `Vehicles(Id)` bằng `UPDLOCK, HOLDLOCK` và yêu cầu `Available`. Mốc giờ giao không trước phút tạo đơn; mốc trả không trước phút giao thực tế. Các thay đổi biên bản, tiền, trạng thái và lịch sử được lưu nguyên tử.
- **Kiểm chứng:** Bộ hồi quy SQL Server dùng CSDL GUID riêng, context độc lập cho từng luồng và xóa CSDL sau chạy. Lần full Release ngày 27/11/2026 đạt **72/72**, gồm 16 ca mới về tạo đơn đồng thời, hết hạn, giao/trả, chi cọc và số dư âm trên đơn/báo cáo; xem [bằng chứng remediation](verification/remediation-2026-11-27.json). EF InMemory phục vụ các kiểm tra logic, không chứng minh hành vi khóa của SQL Server.

---

## 6. Danh sách 7 Composite Indexes (`NFR-10`)
1. `IX_RentalOrders_ScheduleLookup`: `RentalOrders(VehicleId, Status, PickupExpectedAt, ReturnExpectedAt)`
2. `IX_RentalOrders_User_Status`: `RentalOrders(UserId, Status, CreatedAt DESC)`
3. `IX_RentalOrders_ExpirationCheck`: `RentalOrders(Status, PickupExpectedAt)`
4. `IX_Vehicles_Filter`: `Vehicles(Status, VehicleTypeId, DailyPrice)`
5. `IX_Payments_Order_Type_Method`: `Payments(RentalOrderId, PaymentType, PaymentMethod) INCLUDE (Amount)`
6. `IX_Payments_PaidAt_Type`: `Payments(PaidAt, PaymentType) INCLUDE (Amount)`
7. `IX_PolicyFaqs_Active_Category`: `PolicyFaqs(IsActive, Category, DisplayOrder)`
