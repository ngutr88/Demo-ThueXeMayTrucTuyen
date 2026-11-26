# MotoRent – Ứng dụng Web Cho Thuê Xe Máy Trực Tuyến Tích Hợp Chatbot Hỗ Trợ Khách Hàng

> **Đồ án / Khóa luận tốt nghiệp Công nghệ Phần mềm** — Trường Đại học Công nghệ Thông tin và Truyền thông (ICTU)  
> **Sinh viên thực hiện:** Nông Văn Nguyên (`DTC235180138` – Lớp `KTPM-K22B`)  
> **Giảng viên hướng dẫn:** PGS.TS Nguyễn Văn Núi  
> **Thời gian thực hiện:** 10 tuần (`12/11/2026 – 21/01/2027`)

---

## 1. Giới thiệu Dự án & Điểm Nhấn Thiết Kế

**MotoRent** là ứng dụng web quản lý và đặt thuê xe máy trực tuyến cho **một cửa hàng**, số hóa khép kín quy trình *Tra cứu xe trống – Đặt thuê – Xác nhận chống trùng lịch đồng thời – Giao/Trả xe – Quyết toán 5 khoản tiền – Thống kê Thực thu*, tích hợp **Trợ lý Chatbot AI** tư vấn chính sách & chọn xe dựa trên dữ liệu thực tế của cửa hàng.

### Công nghệ & Quyết định Kỹ thuật Cốt lõi
- **Nền tảng:** ASP.NET Core 10 MVC (`C#`, `.NET SDK 10.0.401`), kiến trúc phân tầng `Controller -> Service Layer -> EF Core DbContext`, thống nhất giờ Việt Nam **`UTC+7`** (`VietnamTime.Now`).
- **Cơ sở dữ liệu:** SQL Server (`SQLEXPRESS01` / `LocalDB`), chống trùng lịch đồng thời 2 lớp (`Serializable Transaction` + khóa dòng / `RowVersion` trên `Vehicle` có bắt cả SQL Deadlock `1205` + SQL Trigger `TRG_RentalOrders_PreventOverlap`).
- **Nghiệp vụ chặt chẽ:** Tính ngày thuê bằng số phút nguyên `(totalMinutes + 1439) / 1440`; tách bạch khách tự hủy ngay đơn `Pending` và gửi `CancelRequest` cho đơn `Confirmed`; xử lý đơn quá hạn nhận (`ExpiredPending` & `No-show`); hạch toán nhất quán tiền cọc thực hoàn (`DepositRefund`) và cấn trừ cọc (`DepositOffset`).
- **Giao diện Offline-ready:** Bootstrap 5.3, Bootstrap Icons và font `Be Vietnam Pro` nhúng cục bộ 100% trong `wwwroot/` (không phụ thuộc CDN ngoài).
- **Chatbot AI:** Google Gemini API (`gemini-3.5-flash-lite` qua `ILlmClient`, Timeout 10s, trả lời văn bản thuần sạch sẽ, tự động chuyển sang chế độ dự phòng FAQ nội bộ khi mất mạng/hết quota).

---

## 2. Thiết kế Mockup Figma (PI 2.3 – Đã hoàn thành Tuần 3)

- **File Figma trực tuyến:** https://www.figma.com/design/iLc45YxPtqc8qCMpRASNxB
- **Ảnh chụp màn hình xuất sẵn từ Figma (`docs/mockups/`):**
  - [01-tra-cuu-va-lich-xe.png](docs/mockups/01-tra-cuu-va-lich-xe.png) — Tra cứu xe trống & Lịch mini 14 ngày (`M02`, `M03`)
  - [02-dat-thue-va-don-cua-toi.png](docs/mockups/02-dat-thue-va-don-cua-toi.png) — Đặt thuê kiểm tra AJAX, tính giá 24h & Đơn của tôi tách 2 luồng hủy (`M05`, `M06`, `M07`)
  - [03-quan-tri-xe-don-va-quyet-toan.png](docs/mockups/03-quan-tri-xe-don-va-quyet-toan.png) — Quản trị xe/đơn, xử lý No-show & Quyết toán cấn trừ cọc (`A01`, `A03`, `A05`)
  - [04-chatbot-ai-va-mobile.png](docs/mockups/04-chatbot-ai-va-mobile.png) — Chatbot AI (Online, Chặn vượt quyền, Fallback Offline) & Mobile `390px` (`UC06`)

---

## 3. Danh mục Trọn bộ 9 Tài liệu Dự án Đã Đồng Bộ (`v1.2`)

| STT | Tài liệu | Nội dung trọng tâm | Ánh xạ Báo cáo Đồ án |
| :---: | --- | --- | --- |
| **00** | [PRD.md](PRD.md) | Tài liệu yêu cầu sản phẩm gốc (Product Requirements Document) | Đề cương & Tổng quan |
| **01** | [01-Quy-Trinh-Nghiep-Vu-Va-Quy-Tac.md](docs/01-Quy-Trinh-Nghiep-Vu-Va-Quy-Tac.md) | Đề xuất chuẩn hóa (chờ GVHD xác nhận); 3 sơ đồ BPMN; Vòng đời 6 trạng thái + `No-show`/`Expired`; `BR-01`..`BR-23` | **Chương 2** (PI 1.1, PI 1.2) |
| **02** | [02-Dac-Ta-Use-Case-Va-Yeu-Cau.md](docs/02-Dac-Ta-Use-Case-Va-Yeu-Cau.md) | Sơ đồ Use Case; Đặc tả chi tiết đủ 6 Use Case (`UC01`–`UC06`); Ma trận truy vết đầy đủ `FR-01..36` & `NFR-01..14` | **Chương 2** (PI 1.2, PI 1.3) |
| **03** | [03-Thiet-Ke-Co-So-Du-Lieu.md](docs/03-Thiet-Ke-Co-So-Du-Lieu.md) | ERD 10 bảng; Bảng Từ điển dữ liệu đầy đủ cả 10 thực thể; Hạch toán `DepositOffset`; Khóa đồng thời & Deadlock `1205` | **Chương 3** (PI 2.1, PI 3.1) |
| **04** | [04-Thiet-Ke-Kien-Truc-Va-Chatbot.md](docs/04-Thiet-Ke-Kien-Truc-Va-Chatbot.md) | Kiến trúc MVC phân tầng; Class Diagram; Sequence Diagrams; Offline `wwwroot`; Thiết kế Chatbot `gemini-3.5-flash-lite` | **Chương 1 & 3** (PI 2.2, PI 3.2, PI 3.4) |
| **05** | [05-Thiet-Ke-Giao-Dien-UI-UX.md](docs/05-Thiet-Ke-Giao-Dien-UI-UX.md) | Link Figma & 4 ảnh Mockup; Site Map `M01..M08` / `A01..A07`; Design System WCAG; Đủ 11 tiêu chuẩn UI/UX | **Chương 3** (PI 2.3) |
| **06** | [06-Ke-Hoach-Kiem-Thu-Va-Du-Lieu-Mau.md](docs/06-Ke-Hoach-Kiem-Thu-Va-Du-Lieu-Mau.md) | **30 ca kiểm thử chi tiết** (`TC-01..30`); **20 câu hỏi kiểm thử Chatbot** (`CHAT-01..20`); Seed Data ngày tương đối | **Chương 4** (PI 4.2) |
| **07** | [07-Ke-Hoach-Trien-Khai-Chi-Tiet.md](docs/07-Ke-Hoach-Trien-Khai-Chi-Tiet.md) | **Kế hoạch triển khai chi tiết 8 Giai đoạn (`G1` → `G8`)** cấp độ File/Task/CLI/Test Gate + Kế hoạch cắt giảm P2 an toàn | **Lộ trình thi công toàn dự án** |
| **08** | [08-Dac-Ta-Endpoints-AJAX-Va-API.md](docs/08-Dac-Ta-Endpoints-AJAX-Va-API.md) | Đặc tả JSON Schema cho 3 Internal AJAX APIs, Bảng 34 MVC Routes/Actions (Khách & Admin) & Gemini REST API Contract | **Chương 3** (PI 2.2, PI 3.2) |
| **09** | [09-Huong-Dan-Cai-Dat-Sao-Luu-Va-Su-Dung.md](docs/09-Huong-Dan-Cai-Dat-Sao-Luu-Va-Su-Dung.md) | Hướng dẫn cài đặt Dev & IIS LAN, xuất Script SQL, lệnh Backup/Restore `.bak`, HDSD & Danh sách tài khoản thử | **Chương 4 & Phụ lục** (PI 4.1) |
