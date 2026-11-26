# Tài liệu 08: Đặc tả MVC Routes, Internal AJAX JSON APIs & Tích hợp Gemini REST API

| Thông tin | Chi tiết |
| --- | --- |
| **Dự án** | **MotoRent** – Ứng dụng web cho thuê xe máy trực tuyến tích hợp Chatbot hỗ trợ khách hàng |
| **Mã tài liệu** | `DOC-08-API-ROUTES` |
| **Phiên bản** | 1.2 (Bổ sung đầy đủ Route `AdminCancel`, đồng bộ 100% tên Controllers/Actions với `docs/02`, `04`, `05`) |
| **Chuẩn đầu ra đáp ứng** | CLO 2 – PI 2.2 (Thiết kế giao diện lập trình & tích hợp); CLO 3 – PI 3.2, PI 3.4 (Thi công MVC, AJAX & Bảo mật) |
| **Phục vụ Báo cáo đồ án** | Chương 3 (Thiết kế chi tiết Controller/Endpoint & Tích hợp LLM API) |

---

## 1. Tổng quan Kiến trúc Giao tiếp HTTP trong MotoRent

Theo ràng buộc đề cương (**ASP.NET Core 10 MVC**), hệ thống kết hợp **3 nhóm giao tiếp HTTP** rõ ràng:
1. **MVC Server-Rendered Actions (`text/html`):** Điều hướng trang, hiển thị Razor Views và xử lý biểu mẫu nghiệp vụ theo mẫu `POST-Redirect-Get` kèm `[ValidateAntiForgeryToken]` cho mọi phương thức `POST`.
2. **Internal JSON / AJAX Endpoints (`application/json`):** Phục vụ 3 tương tác tức thời không tải lại trang (`CheckAvailability`, `Chat/Ask`, `PreviewSettlement`).
3. **External Outbound REST API (`Server-to-Server HTTPS`):** `GeminiLlmClient` gọi tới Google Gemini API (`gemini-3.5-flash-lite`) từ phía máy chủ; trình duyệt khách hàng không bao giờ gọi trực tiếp ra API ngoài.

---

## 2. Đặc tả Chi tiết 3 Internal AJAX JSON APIs

### 2.1. API 1: Kiểm tra lịch xe trống & Tính giá dự kiến (`M05`)
- **Method & URL:** `GET /Booking/CheckAvailability`
- **Quyền truy cập:** `[AllowAnonymous]` (chỉ đọc dữ liệu, không cần CSRF token).
- **Query Parameters:** `vehicleId` (`int > 0`), `pickupAt` (`ISO 8601 local UTC+7`), `returnAt` (`ISO 8601 local UTC+7`).
- **Response `200 OK` (Xe hợp lệ và còn trống lịch):**
```json
{
  "isValidInput": true,
  "isAvailable": true,
  "message": "Xe còn trống lịch từ 08:00 28/11/2026 đến 10:00 30/11/2026.",
  "totalMinutes": 3000,
  "rentalDays": 3,
  "unitPrice": 150000,
  "expectedRentalAmount": 450000,
  "requiredDeposit": 2000000
}
```
- **Response `200 OK` (Trùng lịch với đơn `Confirmed` / `InProgress`):**
```json
{
  "isValidInput": true,
  "isAvailable": false,
  "errorCode": "VEHICLE_SCHEDULE_CONFLICT",
  "message": "Xe đã có lịch được giữ từ 08:00 29/11/2026 đến 18:00 30/11/2026. Vui lòng chọn khung giờ khác.",
  "conflictWindow": {
    "from": "2026-11-29T08:00:00",
    "to": "2026-11-30T18:00:00"
  }
}
```
- **Response `400 Bad Request` (Vi phạm quy tắc khung giờ `07:00–21:00` hoặc thời gian quá khứ `BR-05`):**
```json
{
  "isValidInput": false,
  "isAvailable": false,
  "errorCode": "INVALID_TIME_RANGE",
  "message": "Giờ nhận và trả xe phải nằm trong khung mở cửa 07:00 – 21:00 và cách thời điểm hiện tại ít nhất 30 phút."
}
```

---

### 2.2. API 2: Hỏi đáp Trợ lý Chatbot AI (`UC06`)
- **Method & URL:** `POST /Chat/Ask`
- **Quyền truy cập:** `[AllowAnonymous]` + `[ValidateAntiForgeryToken]` + **Rate Limit: tối đa 10 câu hỏi / phút / IP hoặc Session**.
- **Headers bắt buộc:** `Content-Type: application/json`, `RequestVerificationToken: <AntiForgeryToken>`.
- **Request Body:** `{ "question": "Mình có khoảng 130k/ngày cần xe đi học tiết kiệm xăng, tiền cọc bao nhiêu?" }` (`1..500` ký tự).
- **Response `200 OK` (Thành công):**
```json
{
  "success": true,
  "isFallback": false,
  "reply": "Hiện cửa hàng đang có các mẫu xe sẵn sàng phù hợp ngân sách của bạn:\n- Honda Wave Alpha 110: 100.000 đ/ngày (Cọc tại quầy: 1.000.000 đ)\n- Yamaha Sirius FI: 110.000 đ/ngày (Cọc tại quầy: 1.000.000 đ)\n- VinFast Evo200: 130.000 đ/ngày (Cọc tại quầy: 1.500.000 đ)",
  "latencyMs": 1120
}
```
- **Response `200 OK` (Khi dịch vụ AI lỗi / Timeout / Mất mạng – `Fallback Mode`):**
```json
{
  "success": true,
  "isFallback": true,
  "errorCode": "AI_TEMPORARILY_UNAVAILABLE",
  "reply": "Trợ lý AI tạm thời không khả dụng lúc này. Bạn vẫn có thể tra cứu và đặt thuê xe trực tiếp trên website bình thường!",
  "matchedFaqs": [
    {
      "category": "TienCoc",
      "question": "Mức tiền đặt cọc thuê xe là bao nhiêu?",
      "answer": "Tiền cọc từ 1.000.000 đ – 3.000.000 đ tùy dòng xe, nộp tại quầy khi nhận xe và hoàn trả ngay khi trả xe."
    }
  ]
}
```
- **Response `400 Bad Request` / `429 Too Many Requests`:** `{ "success": false, "errorCode": "RATE_LIMITED", "reply": "..." }`.

---

### 2.3. API 3: Xem trước tính toán Phí trả trễ & Quyết toán Cọc (`A05`)
- **Method & URL:** `GET /Admin/Orders/PreviewSettlement`
- **Quyền truy cập:** `[Area("Admin"), Authorize(Roles = "Admin")]`
- **Query Parameters:** `orderId` (`int`), `returnActualAt` (`string`), `damageOrOtherFee` (`decimal`, mặc định `0`), `useDepositOffset` (`bool`, mặc định `true`).
- **Response `200 OK`:**
```json
{
  "orderId": 101,
  "lateMinutes": 240,
  "graceMinutes": 30,
  "lateDays": 1,
  "suggestedLateFee": 150000,
  "expectedRentalAmount": 300000,
  "alreadyPaidRental": 0,
  "depositCollected": 2000000,
  "totalPayableNow": 550000,
  "depositOffsetAmount": 550000,
  "cashRefundToCustomer": 1450000,
  "additionalCashFromCustomer": 0,
  "projectedNetRevenue": 550000,
  "projectedDepositHeldAfterSettle": 0
}
```

---

## 3. Bảng Định tuyến Toàn bộ MVC Controllers & Actions (Routing Matrix)

### 3.1. Khu vực Khách vãng lai & Khách hàng (`Root Area`)
| Controller | Method | Đường dẫn Route | Phân quyền | Đầu vào chính | Kết quả trả về |
| --- | :---: | --- | --- | --- | --- |
| `Home` | `GET` | `/` | Công khai | — | Trang chủ `M01` + danh sách xe tiêu biểu |
| `Home` | `GET` | `/Home/Policies` | Công khai | — | Trang tổng hợp chính sách thuê xe từ `PolicyFaqs` |
| `Account` | `GET/POST` | `/Account/Register` | Công khai | `RegisterVm` | Tạo `User(Customer)`, cấp Cookie Auth, redirect |
| `Account` | `GET/POST` | `/Account/Login` | Công khai | `LoginVm`, `returnUrl` | Kiểm tra mật khẩu băm & `LockoutEnd`, cấp Cookie |
| `Account` | `POST` | `/Account/Logout` | Đã đăng nhập | CSRF Token | Xóa Cookie Auth, redirect `/` |
| `Account` | `GET/POST` | `/Account/Profile` | Đã đăng nhập | `ProfileVm` | Xem & cập nhật Họ tên, SĐT, Địa chỉ, GPLX (`M08`) |
| `Account` | `POST` | `/Account/ChangePassword`| Đã đăng nhập | `ChangePasswordVm` | Đổi mật khẩu an toàn (`M08`) |
| `Vehicles` | `GET` | `/Vehicles` | Công khai | `VehicleFilterVm` (`page`, ngày giờ, loại, giá) | Danh sách xe `M02` (che biển số `20B1-***.45`) |
| `Vehicles` | `GET` | `/Vehicles/Details/{id}`| Công khai | `id`, khoảng ngày đang lọc | Chi tiết xe `M03` + lịch mini 14 ngày |
| `Booking` | `GET` | `/Booking/CheckAvailability` | Công khai | `vehicleId`, `pickupAt`, `returnAt` | JSON kiểm tra lịch trống & giá tạm tính |
| `Booking` | `GET` | `/Booking/Create` | `Customer` | `vehicleId`, `pickupAt`, `returnAt` | Biểu mẫu đặt thuê `M05` |
| `Booking` | `POST` | `/Booking/Create` | `Customer` | `CreateBookingVm` | Kiểm tra `<= 3` đơn `Pending`, lưu đơn `Pending` + snapshot giá, redirect tới chi tiết đơn |
| `MyOrders` | `GET` | `/MyOrders` | `Customer` | `status` (tab lọc) | Danh sách đơn của chính khách (`M06`) |
| `MyOrders` | `GET` | `/MyOrders/Details/{id}`| `Customer` | `id` (kiểm tra `UserId`, sai trả `403`) | Chi tiết đơn `M07` + xóa cờ `HasUnreadCustomerUpdate` |
| `MyOrders` | `POST` | `/MyOrders/SelfCancel/{id}`| `Customer` | `id` (chỉ áp dụng khi `Status == Pending`) | Đổi thẳng sang `Cancelled (CustomerSelfCancelled)` |
| `MyOrders` | `POST` | `/MyOrders/RequestCancel/{id}`| `Customer` | `id`, `reason` (chỉ khi `Status == Confirmed`) | Tạo `CancelRequest (Pending)` chờ Admin duyệt |
| `Chat` | `POST` | `/Chat/Ask` | Công khai | `ChatAskRequestVm` | JSON câu trả lời văn bản thuần hoặc Fallback |
| `Error` | `GET` | `/Error/{statusCode}` | Công khai | `403`, `404`, `500` | Trang thông báo lỗi tiếng Việt thân thiện |

---

### 3.2. Khu vực Quản trị viên (`Area = "Admin"`, `[Authorize(Roles = "Admin")]`)
| Controller | Method | Đường dẫn Route | Đầu vào & Ràng buộc Nghiệp vụ | Hành vi & CSDL cập nhật |
| --- | :---: | --- | --- | --- |
| `Dashboard` | `GET` | `/Admin/Dashboard` | Khoảng ngày mặc định (tháng hiện tại) | Màn `A01`: 4 thẻ KPI (`Thực thu`, `Cọc giữ hộ`, `Đơn chờ`, `Xe sẵn sàng`) + cảnh báo `No-show` |
| `VehicleTypes` | `GET/POST` | `/Admin/VehicleTypes/...` | `Index`, `Create`, `Edit/{id}`, `Delete/{id}` | Màn `A02`: CRUD loại xe; chặn xóa nếu đang có xe trực thuộc |
| `Vehicles` | `GET/POST` | `/Admin/Vehicles/...` | `Index`, `Create`, `Edit/{id}`, `ChangeStatus/{id}`, `Delete/{id}` | Màn `A03`: CRUD xe + upload ảnh; chặn xóa cứng nếu xe đã có đơn (`BR-19`) |
| `Orders` | `GET` | `/Admin/Orders` | Lọc theo `status`, `fromDate`, `toDate`, `vehicleId`, `keyword` | Tự đóng đơn `Pending` quá hạn (`BR-21`) trước khi trả danh sách `A04` |
| `Orders` | `GET` | `/Admin/Orders/Details/{id}` | `id` | Màn tác nghiệp `A05` + sổ 5 khoản tiền + lịch sử trạng thái |
| `Orders` | `POST` | `/Admin/Orders/Confirm/{id}` | `id` (`Status == Pending`) | Transaction `Serializable` + khóa `Vehicle` + bắt Deadlock `1205` $\rightarrow$ `Confirmed` |
| `Orders` | `POST` | `/Admin/Orders/Reject/{id}` | `id`, `reason` bắt buộc (`Status == Pending`) | Chuyển `Rejected` + bật cờ thông báo cho khách |
| `Orders` | `POST` | `/Admin/Orders/ProcessCancel/{id}` | `id`, `approve` (`bool`), `adminNote` | Duyệt/từ chối `CancelRequest` trên đơn `Confirmed`; nếu duyệt và `< 24h` thì cộng `LateCancelOrNoShowCount` |
| `Orders` | `POST` | `/Admin/Orders/AdminCancel/{id}` | `id`, `reason` bắt buộc (`Pending` hoặc `Confirmed`) | Admin chủ động hủy đơn (`CancelSubType = AdminCancelled`), miễn phí 0đ, giải phóng lịch xe |
| `Orders` | `POST` | `/Admin/Orders/MarkNoShow/{id}` | `id` (`Confirmed` & quá giờ nhận `>= 2h`) | Chuyển `Cancelled (NoShow)` + giải phóng lịch xe + cộng `LateCancelOrNoShowCount` |
| `Orders` | `POST` | `/Admin/Orders/Pickup/{id}` | `HandoverPickupVm` (`Confirmed`) | Lưu `HandoverRecord(Pickup)` + `Payment(Deposit)` $\rightarrow$ `InProgress` |
| `Orders` | `GET` | `/Admin/Orders/PreviewSettlement` | Tham số giờ trả thực tế & phụ phí | JSON xem trước số tiền hoàn cọc / thu thêm |
| `Orders` | `POST` | `/Admin/Orders/ReturnAndSettle/{id}` | `HandoverReturnVm` (`InProgress`, tích xác nhận chốt) | Lưu `HandoverRecord(Return)` + các dòng `Payment` (`DepositOffset` / `DepositRefund`) $\rightarrow$ `Completed` |
| `Orders` | `POST` | `/Admin/Orders/AddPayment/{id}` | `CreatePaymentVm` | Ghi bổ sung một giao dịch thu/chi lẻ |
| `Reports` | `GET` | `/Admin/Reports` | `fromDate`, `toDate`, `groupBy` (`day`/`month`) | Màn `A06`: Bảng & thanh tiến độ số đơn và `Thực thu` theo kỳ (`FR-29`) |
| `PolicyFaqs` | `GET/POST` | `/Admin/PolicyFaqs/...` | `Index`, `Create`, `Edit/{id}`, `Toggle/{id}`, `Delete/{id}` | Màn `A07`: Quản trị kho hỏi đáp chính sách cho Chatbot (`FR-35`) |

---

## 4. Đặc tả Tích hợp Dịch vụ Ngoài: Google Gemini REST API (`ILlmClient`)

### 4.1. Cấu hình Request HTTP từ `GeminiLlmClient`
- **Endpoint:** `POST https://generativelanguage.googleapis.com/v1beta/models/{Model}:generateContent` *(mặc định `{Model}` = `gemini-3.5-flash-lite`)*.
- **Headers:** `Content-Type: application/json`, `x-goog-api-key: <Server-side Secret Key>`.
- **Timeout:** `HttpClient.Timeout = TimeSpan.FromSeconds(10)`.
- **JSON Request Payload chuẩn:**
```json
{
  "system_instruction": {
    "parts": [{ "text": "<Nội dung System Prompt chuẩn từ Mục 5.2 Tài liệu 04>" }]
  },
  "contents": [
    {
      "role": "user",
      "parts": [{ "text": "[DỮ LIỆU CỬA HÀNG]\n...PolicyFaqs + Xe Available...\n\n[CÂU HỎI KHÁCH HÀNG]\n..." }]
    }
  ],
  "generationConfig": {
    "temperature": 0.2,
    "maxOutputTokens": 600
  }
}
```

### 4.2. Đọc JSON Response & Bảng Ánh xạ Xử lý Lỗi
| Tình huống lỗi từ Gemini / Mạng | Ngoại lệ / HTTP Status | Hành vi của Hệ thống MotoRent |
| --- | --- | --- |
| Chưa cấu hình `Gemini:ApiKey` hoặc sai khóa | Chuỗi rỗng / `HTTP 400, 401, 403` | Ghi `LogWarning`, trả `isFallback = true` kèm kết quả tìm từ khóa trong `PolicyFaqs` |
| Vượt giới hạn tần suất / hết hạn mức | `HTTP 429 Too Many Requests` | Ghi `LogWarning("Gemini quota exceeded")`, kích hoạt ngay chế độ `Fallback` |
| Dịch vụ Google lỗi tạm thời | `HTTP 500, 502, 503, 504` | Kích hoạt ngay chế độ `Fallback` |
| Mất mạng Internet hoặc phản hồi quá 10 giây | `HttpRequestException` / `TaskCanceledException` | Ngắt chờ sau đúng 10s, kích hoạt `Fallback`; luồng đặt xe vẫn chạy bình thường |
