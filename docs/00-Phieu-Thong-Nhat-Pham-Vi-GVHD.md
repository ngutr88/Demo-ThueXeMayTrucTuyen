# Phiếu Thống Nhất Phạm Vi & Đề Xuất Chuẩn Hóa Quy Tắc Nghiệp Vụ Với GVHD (`G1.8`)

| Thông tin | Nội dung |
| --- | --- |
| **Tên đề tài** | Ứng dụng web cho thuê xe máy trực tuyến tích hợp chatbot hỗ trợ khách hàng (**MotoRent**) |
| **Sinh viên thực hiện** | Nông Văn Nguyên – MSV: `DTC235180138` – Lớp: `KTPM-K22B` |
| **Giảng viên hướng dẫn** | PGS.TS Nguyễn Văn Núi – Bộ môn Công nghệ Phần mềm, Khoa CNTT – ICTU |
| **Mốc báo cáo** | Chốt phân tích yêu cầu, thiết kế CSDL, kiến trúc & Mockup Figma (Tuần 3) |
| **Link Figma Mockup (PI 2.3)** | https://www.figma.com/design/iLc45YxPtqc8qCMpRASNxB |

---

## Bảng Tổng hợp 7 Đề xuất Chuẩn hóa Kính trình GVHD Xác nhận

Các nội dung dưới đây trong Đề cương gốc để mở (`[Giả định]` tại Mục 5 & Mục 19 PRD). Em xin đề xuất phương án chuẩn hóa thống nhất để đưa vào cài đặt (các tham số ngưỡng giờ và giới hạn đều được tách vào `RentalPolicyOptions` trong `appsettings.json` để có thể điều chỉnh linh hoạt):

| STT | Nội dung cần chốt | Phương án đề xuất áp dụng | Ghi chú ý kiến GVHD |
| :---: | --- | --- | --- |
| **1** | **Mức tiền cọc** | Cố định theo từng xe (`1.000.000đ – 3.000.000đ`), gợi ý mặc định từ Loại xe và chụp cứng (snapshot) vào đơn lúc đặt. | `[ ] Đồng ý` / `[ ] Điều chỉnh: ...` |
| **2** | **Luồng hủy & Phí hủy** | - Đơn `Chờ xác nhận`: Khách tự hủy ngay lập tức trên web (0đ).<br>- Đơn `Đã xác nhận`: Khách gửi yêu cầu hủy để Admin duyệt; **miễn phí hủy 0đ trước khi giao xe** (do không thu tiền online). Nếu hủy sát giờ `< 24h`, ghi nhận bộ đếm cảnh báo trên hồ sơ khách. | `[ ] Đồng ý` / `[ ] Điều chỉnh: ...` |
| **3** | **Công thức Thực thu & Cấn trừ cọc** | - `Thực thu = Tiền thuê đã thu + Phí phát sinh đã thu − Hoàn tiền doanh thu` (không cộng tiền cọc giữ hộ).<br>- Khi khách đồng ý trừ tiền thuê/phí vào cọc: ghi `PaymentMethod = DepositOffset`, `DepositRefund` chỉ ghi đúng số tiền mặt thực trả lại khách (`Cọc đang giữ = Cọc thu − Cọc hoàn − Cấn trừ`). | `[ ] Đồng ý` / `[ ] Điều chỉnh: ...` |
| **4** | **Hiển thị biển số xe** | Khách vãng lai / danh sách công khai hiển thị che 3 số `20B1-***.45`; Admin và chủ đơn đã xác nhận xem đầy đủ `20B1-123.45`. | `[ ] Đồng ý` / `[ ] Điều chỉnh: ...` |
| **5** | **Đóng đơn quá hạn, Gia hạn & Trả sớm** | - Đơn `Chờ xác nhận` quá giờ nhận: tự đóng sang `Đã hủy (Quá giờ nhận)`.<br>- Đơn `Đã xác nhận` quá giờ nhận `>= 2 giờ`: Admin có nút hủy diện `Khách không đến (No-show)` để giải phóng lịch xe.<br>- Gia hạn / Trả xe sớm: khách liên hệ trực tiếp cửa hàng xử lý tại quầy. | `[ ] Đồng ý` / `[ ] Điều chỉnh: ...` |
| **6** | **Khung giờ mở cửa & Tính ngày** | Khung giờ nhận/trả dự kiến `07:00 – 21:00` (`UTC+7`); tính số ngày theo chu kỳ 24h bằng số phút nguyên `ceil(totalMinutes / 1440)`. | `[ ] Đồng ý` / `[ ] Điều chỉnh: ...` |
| **7** | **Dịch vụ LLM cho Chatbot** | Google Gemini API (`gemini-3.5-flash-lite`), lưu khóa ở máy chủ, trả lời văn bản thuần theo dữ liệu `PolicyFaq` + danh mục xe sẵn sàng, có chế độ dự phòng khi mất kết nối AI. | `[ ] Đồng ý` / `[ ] Điều chỉnh: ...` |
