# Tài liệu 02: Sơ đồ Use Case, Đặc tả Chi tiết 6 Use Case & Truy vết Yêu cầu

| Thông tin | Chi tiết |
| --- | --- |
| **Dự án** | **MotoRent** – Ứng dụng web cho thuê xe máy trực tuyến tích hợp Chatbot hỗ trợ khách hàng |
| **Mã tài liệu** | `DOC-02-UC-SRS` |
| **Phiên bản** | 1.3 (27/11/2026 – Đồng bộ UC03/UC05 với khóa giao dịch, hết hạn và kiểm tra giao/trả) |
| **Chuẩn đầu ra đáp ứng** | CLO 1 – PI 1.2 (Yêu cầu CN & PCN), PI 1.3 (Sơ đồ Use Case & Đặc tả đầy đủ 6 UC) |
| **Phục vụ Báo cáo đồ án** | Chương 2 – Khảo sát và phân tích hệ thống (Hoàn thiện đầy đủ UC01–UC06 theo yêu cầu PRD dòng 203) |

---

## 1. Tác nhân hệ thống (Actors) và Sơ đồ Use Case Tổng quát

### 1.1. Danh sách tác nhân
| Tác nhân | Kế thừa / Phân quyền | Mô tả vai trò |
| --- | --- | --- |
| **Khách vãng lai (Guest)** | Chưa xác thực | Truy cập trang chủ, tìm kiếm/lọc danh sách xe, xem chi tiết xe (biển số che dạng `20B1-***.45`), xem lịch bận 14–30 ngày tới, hỏi đáp với Chatbot AI, đăng ký/đăng nhập. |
| **Khách hàng (Customer)** | Kế thừa *Guest* + Role `Customer` | Đặt thuê xe (có kiểm tra lịch trống AJAX & tính giá realtime), xem danh sách "Đơn của tôi" (có chấm thông báo khi đổi trạng thái), **tự hủy ngay đơn `Pending`** hoặc **gửi yêu cầu hủy (`CancelRequest`) cho đơn `Confirmed`**, cập nhật hồ sơ & đổi mật khẩu. |
| **Quản trị viên (Admin)** | Role `Admin` | Quản lý loại xe và đội xe, xử lý đơn thuê (xác nhận chống trùng lịch đồng thời, từ chối, duyệt yêu cầu hủy, hủy chủ động, hủy đơn quá hạn `No-show`, giao xe, nhận trả xe & chốt quyết toán 5 khoản tiền), xem thống kê Thực thu, quản lý bộ FAQ Chatbot. |
| **Dịch vụ Google Gemini API** | Tác nhân ngoài | Nhận ngữ cảnh CSDL + câu hỏi từ máy chủ MotoRent và sinh câu trả lời văn bản thuần tiếng Việt cho `UC06`. |

### 1.2. Sơ đồ Use Case Tổng quát (Mermaid Diagram)
```mermaid
flowchart LR
    Guest(["Khách vãng lai"])
    Customer(["Khách hàng"])
    Admin(["Quản trị viên"])
    Gemini(["Dịch vụ Gemini API"])

    Customer -. "kế thừa" .-> Guest

    subgraph MotoRentSystem["Hệ thống Web Cho Thuê Xe Máy MotoRent"]
        UC01["UC01: Quản lý tài khoản"]
        UC02["UC02: Tra cứu & Xem chi tiết xe"]
        UC03["UC03: Đặt thuê xe & Quản lý đơn cá nhân"]
        UC04["UC04: Quản lý danh mục loại xe & xe"]
        UC05["UC05: Xử lý đơn, Giao/Trả xe, Thanh toán & Thống kê"]
        UC06["UC06: Hỏi đáp chính sách & Tư vấn xe qua Chatbot"]

        SubCheckAvail["Kiểm tra xe trống AJAX & Tính giá theo phút nguyên"]
        SubCheckConflict["Kiểm tra trùng lịch đồng thời trong Transaction"]
        SubConsultVehicle["Tư vấn gợi ý xe theo nhu cầu"]
        SubManageFaq["Quản trị bộ hỏi đáp chính sách FAQ"]

        UC03 -. "<<include>>" .-> SubCheckAvail
        UC05 -. "<<include>>" .-> SubCheckConflict
        SubConsultVehicle -. "<<extend>>" .-> UC06
        UC05 --- SubManageFaq
    end

    Guest --> UC01
    Guest --> UC02
    Guest --> UC06

    Customer --> UC03

    Admin --> UC01
    Admin --> UC04
    Admin --> UC05
    Admin --> SubManageFaq

    UC06 --> Gemini
```

---

## 2. Đặc tả Chi tiết 6 Use Case Chính (UC01 – UC06)

### 2.1. Đặc tả UC01 – Quản lý tài khoản
| Mục | Nội dung chi tiết |
| --- | --- |
| **Mã & Tên Use Case** | **UC01 – Quản lý tài khoản** (Đăng ký, Đăng nhập, Đăng xuất, Cập nhật hồ sơ, Đổi mật khẩu) |
| **Tác nhân chính** | Khách vãng lai (Đăng ký, Đăng nhập), Khách hàng & Quản trị viên (Đăng xuất, Hồ sơ, Đổi mật khẩu) |
| **Tiền điều kiện** | Hệ thống hoạt động bình thường. Với Hồ sơ/Đổi mật khẩu/Đăng xuất: người dùng đã đăng nhập hợp lệ. |
| **Hậu điều kiện** | Bản ghi `User` được tạo/cập nhật an toàn; mật khẩu lưu băm `PBKDF2`; Cookie xác thực `HttpOnly` được cấp đúng vai trò. |
| **Luồng chính (Đăng ký)** | 1. Khách chọn **Đăng ký** (`/Account/Register`), nhập Họ tên, Email, Số điện thoại, Mật khẩu, Xác nhận mật khẩu.<br>2. Hệ thống kiểm tra định dạng dữ liệu và tính duy nhất của Email, SĐT.<br>3. Hệ thống băm mật khẩu bằng `PasswordHasher<User>`, lưu `User` mới với `Role = Customer`, `IsActive = true`.<br>4. Hệ thống tự động đăng nhập và chuyển về trang trước đó (`returnUrl`) hoặc Trang chủ. |
| **Luồng chính (Đăng nhập)** | 1. Người dùng nhập Email và Mật khẩu tại `/Account/Login`.<br>2. Hệ thống kiểm tra `IsActive == true` và kiểm tra chưa bị khóa tạm (`LockoutEnd == null || LockoutEnd <= VietnamTime.Now`).<br>3. Đối chiếu mật khẩu băm thành công: đặt `FailedLoginCount = 0`, tạo Cookie Auth.<br>4. Điều hướng về `returnUrl` (nếu hợp lệ), `/Admin/Dashboard` (nếu `Admin`), hoặc Trang chủ (nếu `Customer`). |
| **Luồng thay thế** | - **A1 – Cập nhật hồ sơ (`/Account/Profile`):** Sửa Họ tên, SĐT, Địa chỉ, Số GPLX.<br>- **A2 – Đổi mật khẩu (`/Account/ChangePassword`):** Xác thực mật khẩu hiện tại trước khi lưu mật khẩu mới.<br>- **A3 – Đăng xuất (`/Account/Logout`):** Xóa Cookie phiên làm việc và quay về Trang chủ. |
| **Luồng ngoại lệ** | - **E1 – Trùng Email/SĐT:** Báo lỗi cụ thể dưới trường bị trùng.<br>- **E2 – Sai thông tin đăng nhập:** Tăng `FailedLoginCount`, báo *"Email hoặc mật khẩu không chính xác"*.<br>- **E3 – Sai liên tiếp ≥ 5 lần (`BR-17`):** Khóa tạm 15 phút (`LockoutEnd = VietnamTime.Now.AddMinutes(15)`).<br>- **E4 – Tài khoản bị vô hiệu hóa:** Từ chối đăng nhập và báo tài khoản đã bị khóa. |
| **Quy tắc liên quan** | `FR-01`..`FR-05`, `BR-17`, `NFR-01`..`NFR-03` |

---

### 2.2. Đặc tả UC02 – Tra cứu và Xem chi tiết xe
| Mục | Nội dung chi tiết |
| --- | --- |
| **Mã & Tên Use Case** | **UC02 – Tra cứu và Xem chi tiết xe** |
| **Tác nhân chính** | Khách vãng lai, Khách hàng |
| **Tiền điều kiện** | CSDL có dữ liệu loại xe và xe. |
| **Hậu điều kiện** | Không thay đổi dữ liệu. Nếu người dùng đã lọc ngày giờ nhận/trả và bấm **Đặt thuê ngay**, khoảng thời gian được truyền thẳng sang biểu mẫu `UC03`. |
| **Luồng sự kiện chính** | 1. Người dùng mở trang **Tra cứu xe** (`/Vehicles`).<br>2. Khi chưa chọn khoảng thời gian: hệ thống hiển thị phân trang các xe có `Status = Available` kèm dòng gợi ý *"Hãy chọn Ngày & Giờ nhận - trả để kiểm tra chính xác xe còn trống lịch"*.<br>3. Người dùng nhập bộ lọc: Khoảng `Nhận dự kiến – Trả dự kiến` (`07:00–21:00`), Từ khóa, Loại xe, Hãng, Khoảng giá và nhấn **Tìm xe còn trống**.<br>4. Hệ thống loại bỏ mọi xe có đơn `Confirmed` hoặc `InProgress` giao cắt khoảng thời gian chọn theo `BR-06`, hiển thị huy hiệu xanh *"✓ Còn trống khoảng bạn chọn"* trên từng thẻ xe khớp kết quả.<br>5. Người dùng nhấn vào một xe để mở **Chi tiết xe** (`/Vehicles/Details/{id}`): xem ảnh, thông số, biển số đã che dạng `20B1-***.45` (`BR-20`), đơn giá/ngày, mức cọc, **thanh lịch mini 14–30 ngày tới** (ô xanh = trống, ô đỏ = đã giữ lịch) và nút **Đặt thuê xe này**. |
| **Luồng thay thế** | - **A1 – Trạng thái rỗng (Không có xe khớp bộ lọc):** Hiển thị khung Empty State thân thiện kèm nút **Xóa bộ lọc** và gợi ý mở Chatbot tư vấn dòng xe khác.<br>- **A2 – Truy cập link trực tiếp của xe đang `Bảo trì`:** Hiển thị nhãn `Đang bảo trì` và khóa nút Đặt thuê. |
| **Luồng ngoại lệ** | - **E1 – Khoảng ngày giờ lọc sai quy tắc (`BR-05`):** Báo lỗi ngay trên bộ lọc.<br>- **E2 – Xe không tồn tại hoặc đã `Ngừng cho thuê` (`Retired`):** Trả về trang `404`. |
| **Quy tắc liên quan** | `FR-06`..`FR-09`, `BR-01`, `BR-05`, `BR-06`, `BR-20`, `NFR-10` |

---

### 2.3. Đặc tả UC03 – Đặt thuê xe và Quản lý đơn cá nhân (Chuẩn hóa 2 luồng Hủy)
| Mục | Nội dung chi tiết |
| --- | --- |
| **Mã & Tên Use Case** | **UC03 – Đặt thuê xe và Quản lý đơn cá nhân** |
| **Tác nhân chính** | Khách hàng (`Customer`) |
| **Tiền điều kiện** | Khách hàng đã đăng nhập; xe đang ở trạng thái `Available`. |
| **Hậu điều kiện** | - *Đặt xe:* Tạo `RentalOrder` trạng thái `Pending`, lưu `UnitPriceSnapshot` & `RequiredDeposit`, ghi `OrderStatusHistory`; **chưa khóa lịch xe**.<br>- *Hủy đơn `Pending`:* Đơn chuyển ngay sang `Cancelled` (`CustomerSelfCancelled`).<br>- *Yêu cầu hủy đơn `Confirmed`:* Bản ghi `CancelRequest (Pending)` được tạo chờ Admin duyệt. |
| **Luồng chính (Đặt thuê xe)** | 1. Khách mở màn hình **Đặt thuê xe** (`GET /Booking/Create`).<br>2. Khách chọn `Ngày & Giờ nhận` và `Ngày & Giờ trả` (`07:00 – 21:00`).<br>3. Ngay khi đổi ngày giờ, trình duyệt gọi `GET /Booking/CheckAvailability`:<br>   - Nếu xe trống: báo xanh và cập nhật hộp **Tóm tắt chi phí dự kiến** (Số ngày tính theo phút nguyên `BR-02`, Đơn giá, Tiền thuê dự kiến, Mức cọc tại quầy, kèm cảnh báo *"Đơn chỉ chính thức giữ xe sau khi cửa hàng xác nhận"*).<br>   - Nếu xe trùng lịch `Confirmed`/`InProgress`: báo đỏ ngay lập tức và vô hiệu hóa nút gửi.<br>4. Khách bấm **Đặt thuê ngay** (`POST /Booking/Create` — nút tự vô hiệu hóa chống bấm đúp).<br>5. Server mở transaction `ReadCommitted`, khóa `Users(Id)` bằng `UPDLOCK, HOLDLOCK`, rồi kiểm tra lại toàn bộ điều kiện (`BR-05`, `BR-06`, tối đa 3 đơn `Pending` còn hạn và không trùng xe + giao khung giờ theo `BR-23`). Khóa theo khách được giữ đến commit để bảo vệ các request đồng thời.<br>6. Hệ thống lưu đơn `Pending` và lịch sử; snapshot giá/cọc, số ngày, tiền thuê cùng lấy từ kết quả kiểm tra khả dụng. Sau commit hiển thị thông báo thành công và hướng dẫn chờ xác nhận, mang CCCD + GPLX gốc, nộp cọc tại quầy. |
| **Luồng thay thế** | - **A1 – Chưa đăng nhập:** Chuyển sang Đăng nhập (`UC01`) kèm `returnUrl` giữ nguyên xe và ngày giờ đã chọn.<br>- **A2 – Xem "Đơn của tôi" (`/MyOrders`) & Nhận thông báo đổi trạng thái:** Khi Admin đổi trạng thái đơn, cờ `HasUnreadCustomerUpdate = true` làm hiện huy hiệu đỏ trên menu **Đơn của tôi**; khi khách mở `/MyOrders/Details/{id}`, cờ được xóa và biển số đầy đủ hiển thị (với đơn đã duyệt).<br>- **A3a – Khách tự hủy ngay đơn `Pending` (`POST /MyOrders/SelfCancel/{id}`):** Đổi thẳng trạng thái đơn sang `Cancelled` (`CancelSubType = CustomerSelfCancelled`), miễn phí 0đ.<br>- **A3b – Khách gửi yêu cầu hủy đơn `Confirmed` (`POST /MyOrders/RequestCancel/{id}`):** Nhập lý do $\rightarrow$ Tạo `CancelRequest (Pending)` để Admin xử lý (miễn phí 0đ; nếu `< 24h` có cảnh báo ghi nhận lịch sử). |
| **Luồng ngoại lệ** | - **E1 – Vi phạm khung giờ hoặc vượt giới hạn 3 đơn `Pending` (`BR-05`, `BR-23`):** Báo lỗi rõ ràng, không tạo đơn.<br>- **E2 – Xe vừa được xác nhận cho người khác ngay trước lúc bấm gửi:** Báo xung đột lịch và mời chọn lại giờ/xe.<br>- **E3 – Truy cập trái phép đơn của khách khác (`BR-16`):** Chặn ở Server trả về `403`. |
| **Quy tắc liên quan** | `FR-10`..`FR-14`, `BR-02`..`BR-07`, `BR-15`, `BR-16`, `BR-20`, `BR-23` |

---

### 2.4. Đặc tả UC04 – Quản lý danh mục Loại xe và Đội xe
| Mục | Nội dung chi tiết |
| --- | --- |
| **Mã & Tên Use Case** | **UC04 – Quản lý danh mục Loại xe và Đội xe** |
| **Tác nhân chính** | Quản trị viên (`Admin`) |
| **Tiền điều kiện** | Đã đăng nhập với quyền `Admin`. |
| **Hậu điều kiện** | Dữ liệu `VehicleType` và `Vehicle` được cập nhật; đơn cũ vẫn giữ nguyên giá snapshot (`BR-04`). |
| **Luồng sự kiện chính** | 1. Admin mở `/Admin/Vehicles`, tìm kiếm/lọc theo biển số, tên xe, loại xe, trạng thái.<br>2. Admin thêm mới hoặc chỉnh sửa xe: Loại xe, Biển số duy nhất, Hãng, Dòng xe, Năm SX, Màu, Đơn giá/ngày, Tiền cọc, Ảnh xe, Mô tả, Trạng thái (`Available` / `Maintenance` / `Retired`).<br>3. Hệ thống kiểm tra hợp lệ và lưu vào CSDL. |
| **Luồng thay thế** | - **A1 – CRUD Loại xe (`/Admin/VehicleTypes`):** Chặn xóa loại xe đang có xe trực thuộc.<br>- **A2 – Chuyển trạng thái xe nhanh (`POST /Admin/Vehicles/ChangeStatus/{id}`):** Đổi sang `Bảo trì` hoặc `Ngừng cho thuê`. |
| **Luồng ngoại lệ** | - **E1 – Trùng biển số:** Báo lỗi biển số đã tồn tại.<br>- **E2 – Xóa cứng xe đã có đơn (`FR-17`, `BR-19`):** Chặn xóa vật lý, hướng dẫn chuyển sang `Ngừng cho thuê`.<br>- **E3 – Đặt `Bảo trì` cho xe đang có đơn `Confirmed` sắp nhận:** Hiển thị cảnh báo danh sách đơn bị ảnh hưởng. |
| **Quy tắc liên quan** | `FR-15`..`FR-18`, `BR-01`, `BR-04`, `BR-19` |

---

### 2.5. Đặc tả UC05 – Xử lý đơn thuê, Giao/Trả xe, Thanh toán và Thống kê
| Mục | Nội dung chi tiết |
| --- | --- |
| **Mã & Tên Use Case** | **UC05 – Xử lý đơn thuê, Giao/Trả xe, Thanh toán và Thống kê** |
| **Tác nhân chính** | Quản trị viên (`Admin`) |
| **Tiền điều kiện** | Đã đăng nhập với quyền `Admin`. |
| **Hậu điều kiện** | Trạng thái đơn, biên bản giao/trả, sổ giao dịch 5 khoản tiền, bộ đếm uy tín khách và lịch sử trạng thái được cập nhật toàn vẹn trong Transaction. |
| **Luồng chính 1 – Xác nhận đơn (`POST /Admin/Orders/Confirm/{id}`)** | 1. Admin mở `/Admin/Orders/Details/{id}` và nhấn **Xác nhận giữ xe**.<br>2. Hệ thống mở transaction `Serializable`, khóa đơn bằng `UPDLOCK, HOLDLOCK`, đọc lại trạng thái `Pending` và kiểm tra `PickupExpectedAt`.<br>3. Với đơn còn hạn, thực hiện `UPDATE Vehicles SET LastScheduleSyncAt = ... WHERE Id = ... AND Status = Available` để giữ khóa xe và tăng `RowVersion`, rồi kiểm tra không trùng lịch `BR-06`.<br>4. Thành công: cập nhật đơn sang `Confirmed`, bật `HasUnreadCustomerUpdate = true`, ghi `OrderStatusHistory` và commit. |
| **Luồng chính 2 – Giao xe & Thu cọc (`POST /Admin/Orders/Pickup/{id}`)** | Admin đối chiếu CCCD + GPLX gốc, nhập biên bản giao xe (giờ giao thực tế, Km, xăng, tình trạng xe). Trong transaction, hệ thống khóa đơn rồi xe, yêu cầu đơn `Confirmed`, chưa có `Pickup`, xe `Available`, giờ giao không trước phút tạo đơn. Ghi biên bản, khoản `Deposit` (và `RentalFee` nếu thu trước), chuyển `InProgress` và ghi lịch sử cùng một lần commit. |
| **Luồng chính 3 – Nhận trả xe & Chốt Quyết toán (`POST /Admin/Orders/ReturnAndSettle/{id}`)** | 1. Admin nhập giờ trả thực tế; giao diện gọi `GET /Admin/Orders/PreviewSettlement` để tính gợi ý **Phí trả trễ** (`BR-13`). Admin nhập thêm phí hư hỏng/phụ kiện (nếu có).<br>2. Admin chọn thu trực tiếp hoặc **Cấn trừ tiền thuê & phí vào cọc (`DepositOffset`)**.<br>3. Preview hợp lệ hiển thị **"Cửa hàng hoàn lại khách"** hoặc **"Khách cần trả thêm"**; khi đang tải hoặc preview lỗi, nút chốt bị khóa.<br>4. Admin tích ô xác nhận và bấm **Chốt quyết toán**. Server mở transaction, khóa đơn theo cùng giao thức với `AddPayment`, yêu cầu đơn `InProgress`, chưa có `Return` và giờ trả không trước phút giao thực tế; đọc lại số dư cọc sau khóa, tính các khoản cần ghi.<br>5. Lưu biên bản `Return`, các dòng `Payment`, trạng thái `Completed` và lịch sử trong cùng transaction. Preview chỉ là tạm tính; server luôn kiểm tra lại khi chốt. |
| **Luồng chính 4 – Thống kê (`GET /Admin/Reports`)** | Lọc theo khoảng ngày, nhóm theo ngày/tháng, hiển thị tổng số đơn theo trạng thái và **Tổng Thực thu (`NetRevenue`)** trong kỳ. Số dư cọc hiện tại tính trên toàn bộ lịch sử; báo cáo và dashboard giữ nguyên tổng âm và cảnh báo cần đối soát từng đơn. |
| **Luồng thay thế** | - **A1 – Từ chối đơn (`POST /Admin/Orders/Reject/{id}`):** Nhập lý do bắt buộc $\rightarrow$ chuyển `Rejected`.<br>- **A2 – Duyệt `CancelRequest` (`POST /Admin/Orders/ProcessCancel/{id}`) hoặc Hủy chủ động (`POST /Admin/Orders/AdminCancel/{id}`):** Miễn phí 0đ; nếu khách xin hủy trước giờ nhận `< 24h` và được duyệt, tăng `LateCancelOrNoShowCount` $\rightarrow$ chuyển `Cancelled`, giải phóng lịch xe.<br>- **A3 – Xử lý khách không đến nhận xe (`POST /Admin/Orders/MarkNoShow/{id}`):** Với đơn `Confirmed` quá `PickupExpectedAt + 2 giờ`, chuyển sang `Cancelled (NoShow)`, tăng `LateCancelOrNoShowCount`, mở lại lịch xe ngay. |
| **Luồng ngoại lệ** | - **E1 – Trùng lịch hoặc xung đột đồng thời / SQL Deadlock `1205`:** Rollback, trả thông báo xung đột; kèm mã đơn giữ lịch khi đã truy vấn được.<br>- **E2 – Sai trạng thái hoặc thời gian giao/trả:** Từ chối thao tác, không ghi biên bản/tiền một phần; xe `Maintenance`/`Retired` không được giao. Mốc thời gian so sánh đến phút để phù hợp `datetime-local`.<br>- **E3 – Xác nhận đơn hết hạn:** Lưu `Cancelled/ExpiredPending`, lịch sử và cờ thông báo, commit rồi trả `ORDER_EXPIRED`, không giữ xe.<br>- **E4 – Sổ cọc âm:** Giữ nguyên số dư để cảnh báo; chặn hoàn/cấn trừ tiếp và chốt bằng `INVALID_DEPOSIT_BALANCE`. Preview trả HTTP `400` với `IsValid = false`; giao diện yêu cầu đối soát. Hoàn/cấn trừ vượt số dư bị từ chối kể cả khi request chạy đồng thời. |
| **Quy tắc liên quan** | `FR-19`..`FR-29`, `BR-06`, `BR-08`..`BR-15`, `BR-21` |

**Kiểm chứng bổ sung ngày 27/11/2026:** `BookingConcurrencyRegressionTests`, `HandoverValidationRegressionTests` và `PaymentConcurrencyRegressionTests` kiểm tra trên SQL Server với CSDL GUID riêng các trường hợp tạo trùng/vượt 3 đơn, xác nhận quá hạn, giao xe không sẵn sàng, trả trước giao, hoàn/cấn trừ/quyết toán đồng thời và số dư âm trên cả chi tiết đơn lẫn báo cáo/dashboard. Full suite Release đạt **72/72** theo [bằng chứng remediation](verification/remediation-2026-11-27.json); kết quả trình duyệt, hiệu năng/a11y và IIS xem tại `docs/06`.

---

### 2.6. Đặc tả UC06 – Hỏi đáp chính sách và Tư vấn chọn xe qua Chatbot AI
| Mục | Nội dung chi tiết |
| --- | --- |
| **Mã & Tên Use Case** | **UC06 – Hỏi đáp chính sách và Tư vấn chọn xe qua Chatbot AI** |
| **Tác nhân chính** | Khách vãng lai, Khách hàng (Hỏi đáp); Quản trị viên (Quản lý `PolicyFaq`) |
| **Tác nhân phụ** | Dịch vụ Google Gemini API (`gemini-3.5-flash-lite`) |
| **Tiền điều kiện** | CSDL có dữ liệu `PolicyFaq` và danh mục `Vehicle`. |
| **Hậu điều kiện** | Hiển thị câu trả lời văn bản thuần sạch sẽ; ghi `ChatLog`; **tuyệt đối không thay đổi dữ liệu đơn hàng hay xe**. |
| **Luồng sự kiện chính** | 1. Khách bấm nút Chat nổi (`z-index: 1030`, thu gọn thành icon tròn trên mobile).<br>2. Khách gửi câu hỏi (`<= 500` ký tự) qua `POST /Chat/Ask` kèm CSRF Token.<br>3. `ChatbotService` lấy các `PolicyFaq` đang bật + danh sách xe `Available` và ghép với System Prompt (yêu cầu trả lời văn bản thuần không chứa ký tự `**` Markdown, không bịa đặt).<br>4. Gọi `GeminiLlmClient` với Timeout 10 giây, escape HTML đầu ra và hiển thị trên khung chat. |
| **Luồng thay thế** | - **A1 – Câu hỏi thiếu dữ liệu / gia hạn / trả sớm:** Trả lời rõ chưa có thông tin trực tuyến và hướng dẫn kiểm tra tại trang Tra cứu xe / gọi trực tiếp cửa hàng (`FR-33`, `BR-22`).<br>- **A2 – Yêu cầu vượt quyền (xác nhận/hủy/sửa giá):** Lịch sự từ chối (`FR-34`).<br>- **A3 – Admin CRUD `PolicyFaq` (`/Admin/PolicyFaqs`):** Cập nhật chính sách có hiệu lực tức thời. |
| **Luồng ngoại lệ** | - **E1 – Lỗi mạng / Timeout / Hết quota / Sai khóa API (`NFR-08`):** Bắt ngoại lệ, hiển thị thông báo dự phòng kèm kết quả dò từ khóa tĩnh từ bảng `PolicyFaq`; luồng đặt xe vẫn hoạt động hoàn hảo 100%. |
| **Quy tắc liên quan** | `FR-30`..`FR-36`, `BR-18`, `BR-22`, `NFR-04`, `NFR-08`, `NFR-11` |

---

## 3. Bảng Truy vết Toàn diện Yêu cầu Chức năng (`FR-01` → `FR-36`) & Phi Chức năng (`NFR-01` → `NFR-14`)

### 3.1. Ma trận truy vết 36 Yêu cầu Chức năng
| Mã FR | Tóm tắt yêu cầu trong PRD | Ưu tiên | UC | Controller / Service thực thi | Ca kiểm thử xác minh |
| --- | --- | :---: | :---: | --- | --- |
| `FR-01` | Đăng ký khách hàng, không trùng Email/SĐT | P0 | UC01 | `AccountController` / `AuthService` | `TC-01`, `TC-02` |
| `FR-02` | Đăng nhập / Đăng xuất bằng Email + Mật khẩu | P0 | UC01 | `AccountController` / `AuthService` | `TC-01`, `TC-03` |
| `FR-03` | Phân quyền `Customer`, `Admin`; chặn trái quyền | P0 | UC01 | `AdminBaseController` + Cookie Auth | `TC-25` |
| `FR-04` | Cập nhật hồ sơ cá nhân, đổi mật khẩu | P1 | UC01 | `AccountController` / `AuthService` | `TC-04` |
| `FR-05` | Tài khoản Admin tạo sẵn (seed), không đăng ký công khai | P0 | UC01 | `DbInitializer` | `TC-25` |
| `FR-06` | Danh sách xe phân trang, ảnh, tên, loại, giá/ngày | P0 | UC02 | `VehiclesController` / `VehicleService` | `TC-05` |
| `FR-07` | Tìm kiếm từ khóa; lọc loại xe, khoảng giá, hãng | P0 | UC02 | `VehiclesController` / `VehicleService` | `TC-05` |
| `FR-08` | Lọc theo khoảng thời gian cần thuê: chỉ hiện xe trống | P0 | UC02 | `VehicleService` (`BR-06`) | `TC-06` |
| `FR-09` | Chi tiết xe: thông số, biển số che `20B1-***.45`, lịch bận | P0 | UC02 | `VehiclesController` + `LicensePlateMasker` | `TC-07` |
| `FR-10` | Chọn giờ nhận/trả (`07:00–21:00`), kiểm tra hợp lệ & AJAX | P0 | UC03 | `BookingController` / `BookingService` | `TC-10` |
| `FR-11` | Hiển thị số ngày, đơn giá, tiền thuê dự kiến, mức cọc | P0 | UC03 | `BookingController` + `RentalPriceCalculator` | `TC-08`, `TC-09` |
| `FR-12` | Tạo đơn `Chờ xác nhận`, lưu snapshot đơn giá & cọc | P0 | UC03 | `BookingService.CreateOrderAsync` | `TC-11`, `TC-12` |
| `FR-13` | "Đơn của tôi": danh sách & chi tiết đơn của chính khách | P0 | UC03 | `MyOrdersController` (`BR-16`) | `TC-26` |
| `FR-14` | Hủy ngay đơn `Pending` / Gửi `CancelRequest` đơn `Confirmed` | P0 | UC03 | `MyOrdersController` / `BookingService` | `TC-16`, `TC-17` |
| `FR-15` | CRUD loại xe và xe (biển số duy nhất, giá, cọc, ảnh...) | P0 | UC04 | `Admin/VehicleTypes`, `Admin/Vehicles` | `TC-19` |
| `FR-16` | Đặt trạng thái xe: `Sẵn sàng` / `Bảo trì` / `Ngừng thuê` | P0 | UC04 | `Admin/VehiclesController` | `TC-20` |
| `FR-17` | Không xóa cứng xe đã có đơn; dùng `Ngừng cho thuê` | P0 | UC04 | `VehicleService` + FK `Restrict` | `TC-20` |
| `FR-18` | Tìm kiếm/lọc/phân trang danh sách xe trang quản trị | P1 | UC04 | `Admin/VehiclesController` | `TC-19` |
| `FR-19` | Danh sách đơn quản trị lọc trạng thái, ngày, xe, khách | P0 | UC05 | `Admin/OrdersController` | `TC-13`, `TC-18` |
| `FR-20` | Xác nhận đơn kiểm tra trùng lịch trong Transaction | P0 | UC05 | `BookingService.ConfirmOrderAsync` | `TC-13`, `TC-15` |
| `FR-21` | Chống trùng khi xác nhận đồng thời (+ bắt Deadlock `1205`) | P0 | UC05 | `BookingService` + `Vehicle.RowVersion` + Trigger | `TC-14` |
| `FR-22` | Từ chối đơn kèm lý do bắt buộc | P0 | UC05 | `Admin/OrdersController.Reject` | `TC-13` |
| `FR-23` | Duyệt yêu cầu hủy, hủy chủ động & hủy `No-show` quá hạn | P0 | UC05 | `ProcessCancel`, `AdminCancel`, `MarkNoShow` | `TC-17`, `TC-18` |
| `FR-24` | Ghi nhận biên bản giao xe: giờ thực tế, cọc, tình trạng | P0 | UC05 | `Admin/OrdersController.Pickup` | `TC-21` |
| `FR-25` | Ghi nhận biên bản nhận trả xe: giờ thực tế, gợi ý phí trễ | P0 | UC05 | `PreviewSettlement` & `ReturnAndSettle` | `TC-22`, `TC-23` |
| `FR-26` | Ghi nhận giao dịch tiền (`RentalFee`, `Deposit`, `Surcharge`, `DepositRefund`, `Refund`) | P0 | UC05 | `PaymentService` (`Cash`, `BankTransfer`, `DepositOffset`) | `TC-21`..`TC-23` |
| `FR-27` | Hiển thị tổng hợp 5 khoản tiền & Thực thu theo đơn | P0 | UC05 | `PaymentService.GetOrderFinancialSummaryAsync` | `TC-22`, `TC-23` |
| `FR-28` | Lưu lịch sử đổi trạng thái đơn (`OrderStatusHistories`) | P1 | UC05 | `BookingService` | `TC-13`, `TC-18` |
| `FR-29` | Thống kê số đơn và Thực thu theo ngày/tháng, lọc ngày | P0 | UC05 | `Admin/ReportsController` / `ReportService` | `TC-24` |
| `FR-30` | Khung chat nổi (`z-index: 1030`); gửi/nhận bất đồng bộ | P0 | UC06 | `_ChatWidget.cshtml` + `ChatController` | `TC-29`, `TC-30` |
| `FR-31` | Giải đáp chính sách dựa trên bảng `PolicyFaq` | P0 | UC06 | `ChatbotService` | `CHAT-01`..`10` |
| `FR-32` | Tư vấn chọn xe dựa trên danh mục xe `Available` thực tế | P0 | UC06 | `ChatbotService` | `CHAT-11`..`15` |
| `FR-33` | Thiếu thông tin báo rõ chưa có dữ liệu, không bịa | P0 | UC06 | System Prompt + `ChatbotService` | `CHAT-16`..`18` |
| `FR-34` | Chatbot không tạo/sửa/xác nhận/hủy đơn hay đổi dữ liệu | P0 | UC06 | Kiến trúc Read-only + System Prompt | `CHAT-19`, `CHAT-20` |
| `FR-35` | Admin quản lý bộ hỏi đáp chính sách `PolicyFaq` (CRUD) | P1 | UC06 | `Admin/PolicyFaqsController` | `TC-29` |
| `FR-36` | Lưu nhật ký hội thoại `ChatLog` phục vụ đánh giá | P2 | UC06 | `ChatbotService` | `TC-28`, `TC-29` |

### 3.2. Ma trận truy vết 14 Yêu cầu Phi chức năng (`NFR-01` → `NFR-14`)
| Mã NFR | Yêu cầu cốt lõi | Giải pháp thiết kế tương ứng | Kiểm chứng |
| --- | --- | --- | --- |
| `NFR-01` | Phân quyền Admin & kiểm tra chủ sở hữu đơn ở Server | `[Authorize(Roles="Admin")]` + `order.UserId == currentUserId` | `TC-25`, `TC-26` |
| `NFR-02` | Băm mật khẩu & khóa tạm khi sai nhiều lần | `PasswordHasher<User>` + khóa 15 phút sau 5 lần sai (`LockoutEnd`) | `TC-01`, `TC-03` |
| `NFR-03` | Chống CSRF, XSS, SQL Injection | Anti-forgery cho mọi `POST` (gồm `/Chat/Ask`), HTML escape, EF Core LINQ | `TC-27` |
| `NFR-04` | Bảo vệ khóa API AI ở phía máy chủ | `dotnet user-secrets` / biến môi trường IIS `Gemini__ApiKey` + header `x-goog-api-key` | `docs/08`, `docs/09` |
| `NFR-05` | Validate đầu vào cả Client và Server bằng tiếng Việt | DataAnnotations tiếng Việt + kiểm tra nghiệp vụ trong Service | `TC-02`, `TC-10` |
| `NFR-06` | Trang lỗi thân thiện, ẩn stack trace | `ErrorController` (`403`, `404`, `500`) + `ILogger` phía Server | `TC-25`, `TC-26` |
| `NFR-07` | Responsive trên cả máy tính & điện thoại (kể cả Admin) | Bootstrap 5 Offline + Admin Offcanvas Sidebar + `.table-responsive` + FAB gọn | `TC-30` |
| `NFR-08` | AI lỗi/mất mạng không làm gián đoạn đặt xe | Timeout 10s, `try/catch` Fallback FAQ, thư viện CSS/JS/Font lưu cục bộ `wwwroot` | `TC-28` |
| `NFR-09` | Toàn vẹn dữ liệu CSDL | PK, FK `Restrict`, Unique, Check Constraints, Transaction + SQL Trigger | `TC-14`, `TC-19`, `TC-20` |
| `NFR-10` | Hiệu năng danh sách `< 2s` | Phân trang + 7 Composite Indexes chuyên biệt (`docs/03` Mục 6) | `TC-05`, `TC-06` |
| `NFR-11` | Chất lượng trả lời Chatbot | System Prompt khóa phạm vi, văn bản thuần không lộ `**`, `temperature = 0.2` | `CHAT-01`..`20` |
| `NFR-12` | Hỗ trợ HTTPS khi triển khai Internet | `UseHttpsRedirection()`, `UseHsts()`, hướng dẫn SSL Binding IIS | `docs/09` |
| `NFR-13` | Dễ bảo trì, tách lớp rõ ràng, quản lý Git | Tách `Controllers` – `Services` – `Data` – `ViewModels` – `Helpers` | Toàn dự án |
| `NFR-14` | Tiếng Việt, VND, múi giờ `UTC+7` | `CultureInfo("vi-VN")`, định dạng `N0 đ`, `VietnamTime.Now` (`UTC+7`) | Toàn dự án |
