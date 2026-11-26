# Tài liệu 05: Thiết kế Giao diện Người dùng (UI/UX), Mockup Figma & Đặc tả Màn hình

| Thông tin | Chi tiết |
| --- | --- |
| **Dự án** | **MotoRent** – Ứng dụng web cho thuê xe máy trực tuyến tích hợp Chatbot hỗ trợ khách hàng |
| **Mã tài liệu** | `DOC-05-UI-UX` |
| **Phiên bản** | 1.2 (Đầy đủ Link Figma, 4 ảnh Mockup, Sơ đồ Site Map `M01..M08` / `A01..A07` & đủ 11 cải tiến UI/UX) |
| **File Figma chính thức** | https://www.figma.com/design/iLc45YxPtqc8qCMpRASNxB |
| **Chuẩn đầu ra đáp ứng** | CLO 2 – PI 2.3 (Mockup giao diện Figma); CLO 3 – PI 3.4 (`NFR-07`, `NFR-14`) |
| **Phục vụ Báo cáo đồ án** | Chương 3 – Thiết kế giao diện hệ thống |

---

## 1. Liên kết File Thiết kế Figma & Bộ Ảnh Xuất Mockup (PI 2.3)

Bộ thiết kế giao diện Figma đã được xây dựng hoàn chỉnh bằng các lớp Vector/Text/Component chỉnh sửa được 100% với font chữ tiếng Việt **`Be Vietnam Pro`** và hệ thống biến màu **`MotoRent Tokens`**:

- **Đường dẫn Figma trực tuyến:** https://www.figma.com/design/iLc45YxPtqc8qCMpRASNxB
  - **Page 1 (`01 - Design System & Components`):** Bảng biến màu sắc, bộ `StatusBadge` 6 trạng thái có gắn Icon, bộ `AppButton` (gồm cả trạng thái khóa chống bấm đúp), `CustomerNavbar` (có chấm đỏ thông báo), `VehicleCard`.
  - **Page 2 (`02 - Mockup 4 Nhóm Màn Hình (PI 2.3)`):** Đầy đủ 4 nhóm màn hình trọng tâm theo yêu cầu đề cương.
- **Bộ ảnh PNG độ phân giải cao lưu sẵn trong dự án (dùng chèn trực tiếp vào Chương 3 Báo cáo):**
  1. **Nhóm 1 – Tra cứu xe trống & Thanh lịch mini 14 ngày (`M02`, `M03`):** [01-tra-cuu-va-lich-xe.png](mockups/01-tra-cuu-va-lich-xe.png)
  2. **Nhóm 2 – Đặt thuê xe (kiểm tra AJAX, tính giá 24h) & Đơn của tôi (`M05`, `M06`, `M07`):** [02-dat-thue-va-don-cua-toi.png](mockups/02-dat-thue-va-don-cua-toi.png)
  3. **Nhóm 3 – Quản trị Đội xe, Xử lý đơn (No-show) & Quyết toán cấn trừ cọc (`A01`, `A03`, `A05`):** [03-quan-tri-xe-don-va-quyet-toan.png](mockups/03-quan-tri-xe-don-va-quyet-toan.png)
  4. **Nhóm 4 – Trợ lý Chatbot AI (Online, Chặn vượt quyền, Fallback Offline) & Mobile `390px` (`UC06`):** [04-chatbot-ai-va-mobile.png](mockups/04-chatbot-ai-va-mobile.png)

---

## 2. Sơ đồ Điều hướng Màn hình Tổng thể (Site Map – Đồng bộ 100% với `docs/08`)

```mermaid
flowchart TD
    subgraph CustomerSide["Khu vực Khách vãng lai & Khách hàng (_Layout.cshtml + _ChatWidget)"]
        M01["M01: Trang chủ (/) & Chính sách (/Home/Policies)"]
        M02["M02: Tra cứu & Lọc xe trống (/Vehicles)"]
        M03["M03: Chi tiết xe & Lịch mini 14 ngày (/Vehicles/Details/{id})"]
        M04["M04: Đăng nhập / Đăng ký (/Account/Login, /Account/Register)"]
        M05["M05: Đặt thuê xe kiểm tra AJAX (/Booking/Create)"]
        M06["M06: Đơn của tôi + Nút hủy ngay Pending (/MyOrders)"]
        M07["M07: Chi tiết đơn + Gửi CancelRequest Confirmed (/MyOrders/Details/{id})"]
        M08["M08: Hồ sơ cá nhân & Đổi mật khẩu (/Account/Profile)"]
    end

    subgraph AdminSide["Khu vực Quản trị viên - Area Admin (_AdminLayout.cshtml Offcanvas)"]
        A01["A01: Dashboard Tổng quan & Cảnh báo No-show (/Admin/Dashboard)"]
        A02["A02: Quản lý Loại xe (/Admin/VehicleTypes)"]
        A03["A03: Quản lý Đội xe (/Admin/Vehicles)"]
        A04["A04: Danh sách Quản lý Đơn thuê (/Admin/Orders)"]
        A05["A05: Tác nghiệp Đơn: Xác nhận, No-show, Giao/Trả & Quyết toán (/Admin/Orders/Details/{id})"]
        A06["A06: Báo cáo Thống kê Thực thu ngày/tháng (/Admin/Reports)"]
        A07["A07: Quản lý Hỏi đáp Chatbot (/Admin/PolicyFaqs)"]
    end

    M01 --> M02 --> M03
    M03 -->|"Đã đăng nhập"| M05
    M03 -->|"Chưa đăng nhập (returnUrl)"| M04 --> M05
    M05 --> M07
    M06 --> M07
    M04 -->|"Role = Admin"| A01
    A01 --> A02 & A03 & A04 & A06 & A07
    A04 --> A05
```

---

## 3. Hệ thống Thiết kế (Design System & Độ Tương Phản WCAG AA)

### 3.1. Bảng màu thống nhất & Nguyên tắc lưu Offline
- **Thư viện cục bộ (`wwwroot/`):** Toàn bộ Bootstrap 5.3, Bootstrap Icons và font `Be Vietnam Pro` được nhúng cục bộ trong `wwwroot/lib/` và `wwwroot/fonts/` (không gọi CDN ngoài).
- **Màu sắc chuẩn hóa:**
  - **Primary duy nhất (`#1E40AF` – Xanh Navy đậm):** Dùng cho nút hành động chính (*Đặt thuê ngay*, *Xác nhận giữ xe*, *Chốt quyết toán*), chữ trắng `#FFFFFF` đạt chuẩn tương phản AAA.
  - **Accent (`#F59E0B` – Vàng Cam):** Dùng cho nút *Tìm xe còn trống* và nút mở Chatbot nổi; **bắt buộc luôn đi kèm chữ tối `#0F172A`**.
  - **Surface & Canvas:** Nền trang `#F8FAFC`, nền thẻ `#FFFFFF`, viền `#CBD5E1`, chữ chính `#0F172A`, chữ phụ `#475569`.

### 3.2. Quy ước Huy hiệu Trạng thái (Màu sắc + Icon phân biệt cho người mù màu)
| Trạng thái | Nhãn hiển thị | Icon Bootstrap | Màu nền / Màu chữ |
| --- | --- | --- | --- |
| `Pending` | `Chờ xác nhận (Chưa giữ xe)` | `bi-clock` | Nền `#FEF3C7` / Chữ nâu đậm `#92400E` |
| `Confirmed` | `Đã xác nhận (Đã giữ xe)` | `bi-check-circle` | Nền `#DBEAFE` / Chữ xanh đậm `#1E40AF` |
| `InProgress` | `Đang thuê` | `bi-bicycle` | Nền `#DCFCE7` / Chữ xanh lá đậm `#166534` |
| `Completed` | `Hoàn tất` | `bi-flag` | Nền `#E2E8F0` / Chữ xám đậm `#334155` |
| `Rejected` | `Đã từ chối` | `bi-x-circle` | Nền `#FEE2E2` / Chữ đỏ đậm `#991B1B` |
| `Cancelled` | `Đã hủy` *(kèm lý do phụ nếu No-show/Quá hạn)* | `bi-slash-circle` | Nền `#FEE2E2` / Chữ đỏ đậm `#991B1B` |

---

## 4. Đặc tả Chi tiết Đủ 11 Tiêu chuẩn Trải nghiệm UI/UX Trọng tâm

1. **Chấm đỏ thông báo trên `CustomerNavbar` & Trang gửi đơn thành công:** Hiển thị huy hiệu **`● N mới`** tại mục *Đơn của tôi* khi `HasUnreadCustomerUpdate == true`; ngay sau khi gửi đơn thành công trên `M05`/`M07`, hiển thị khung hướng dẫn bước tiếp theo (chờ cửa hàng xác nhận, mang CCCD gắn chip + GPLX gốc, nộp cọc tại quầy, số Hotline).
2. **Thẻ xe thông minh theo ngữ cảnh lọc ngày (`M01`, `M02`):** Khi chưa chọn ngày giờ, hiển thị dòng gợi ý *"Hãy chọn Ngày & Giờ nhận - trả để kiểm tra chính xác xe còn trống lịch"*; khi đã chọn ngày giờ, hiện huy hiệu xanh *"✓ Còn trống khoảng bạn chọn"*; che biển số giữ nguyên dấu chấm (`20B1-***.45`) và bảo toàn query string khi phân trang.
3. **Thanh lịch mini 14–30 ngày trên Chi tiết xe (`M03`):** Hiển thị dải ô ngày trực quan (xanh = trống, đỏ = đã giữ lịch) thay vì chỉ liệt kê chữ đơn điệu; kèm tùy chọn mức P2 mở rộng bảng Timeline `Xe × Ngày` cho Admin.
4. **Kiểm tra xe bận tức thời bằng AJAX ngay trên `M05` (`/Booking/CheckAvailability`):** Báo đỏ và khóa nút gửi ngay khi khách chọn trúng khung giờ xe đã được giữ lịch, đồng thời tính realtime số ngày theo phút nguyên `ceil(totalMinutes / 1440)`.
5. **Chống bấm đúp (Double-submit Guard) & Trạng thái Loading:** Vô hiệu hóa nút và hiện spinner *"⏳ Đang xử lý..."* ngay sau cú nhấp đầu tiên trên các biểu mẫu Đặt thuê, Xác nhận đơn, Giao xe, Chốt quyết toán.
6. **Tách bạch trực quan 2 nút Hủy đơn trên `M06` / `M07`:** Đơn `Pending` hiện nút **`Hủy đơn ngay (Miễn phí)`** (`POST /MyOrders/SelfCancel/{id}`); đơn `Confirmed` hiện nút **`Gửi yêu cầu hủy`** mở Modal nhập lý do (`POST /MyOrders/RequestCancel/{id}`).
7. **Trạng thái rỗng (Empty States) thân thiện:** Thiết kế khung Empty State kèm nút hành động gợi ý cho `M06` (khi khách mới chưa có đơn thuê nào), `M02` (khi không có xe khớp bộ lọc) và `A04`.
8. **Responsive toàn diện cho trang Quản trị trên Điện thoại (`NFR-07`):** Sidebar quản trị tự động chuyển thành **Bootstrap Offcanvas Drawer** ở màn hình `< 992px`; mọi bảng danh sách bọc trong `.table-responsive`.
9. **Thanh cảnh báo đỏ & Nút xử lý `No-show` quá hạn (`A01`, `A04`, `A05`):** Nổi bật các đơn `Confirmed` quá giờ nhận `>= 2 giờ` để Admin bấm **`Hủy do không đến (No-show) & Mở lịch xe`** (`POST /Admin/Orders/MarkNoShow/{id}`), kèm huy hiệu cảnh báo nếu khách có `LateCancelOrNoShowCount > 0`.
10. **Màn Quyết toán `A05` an toàn không thể bấm nhầm:** Có công tắc **`Cấn trừ vào tiền cọc (DepositOffset)`**, hiển thị 1 con số lớn **`CỬA HÀNG HOÀN LẠI KHÁCH`** / **`KHÁCH CẦN TRẢ THÊM`** (cập nhật qua `/Admin/Orders/PreviewSettlement`), và bắt buộc tích ô xác nhận trước khi chốt `Completed`.
11. **Khung Chatbot nổi chuẩn `z-index: 1030`, Mobile FAB gọn & Văn bản thuần:** Luôn nằm dưới lớp nền Bootstrap Modal (`1050`); trên mobile thu gọn thành nút tròn `48×48px` nằm trên thanh CTA đáy màn hình; hiển thị văn bản thuần sạch sẽ và có hộp chế độ Dự phòng (`Fallback`) màu vàng dịu mắt.
