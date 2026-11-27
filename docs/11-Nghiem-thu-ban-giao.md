# Nghiệm thu bản giao xe và Google Maps

Ngày 27/11/2026: bộ test Release với SQL Server đạt 73/73. Không dùng kết quả tự động thay cho biên bản thiết bị thật.

## Kịch bản demo 15 phút

| Phút | Thao tác | Kết quả cần thấy |
| --- | --- | --- |
| 0–3 | Khách xem bản đồ và tìm xe theo giờ | Địa điểm đúng, có giá thuê |
| 3–6 | Gửi đơn rồi xác nhận bằng tài khoản admin | Pending chưa giữ lịch; Confirmed giữ lịch |
| 6–10 | Chuẩn bị hai đơn A, B cho cùng xe với lịch nối tiếp. Giao A rồi thử giao B | B vẫn Confirmed; không sinh biên bản hay cọc cho B |
| 10–13 | Quyết toán A rồi giao B | A hoàn tất, B giao đúng một lần |
| 13–15 | Đối chiếu đơn và báo cáo | Trạng thái, tiền thu/hoàn đúng biên bản |

## Minh chứng cần thu

- [ ] Triển khai đúng bản sửa lên IIS. Trên điện thoại thật cùng Wi-Fi, mở địa chỉ LAN của máy chủ; ghi thiết bị, trình duyệt và giờ thử.
- [ ] Kiểm tra ghim cửa hàng trên Google Maps; từ chối quyền vị trí vẫn mở được chỉ đường. Tìm xe và gửi đơn trên điện thoại; lưu ảnh đã che thông tin cá nhân.
- [ ] Diễn tập trực tiếp theo kịch bản, ghi thời lượng và lỗi thực tế.
- [ ] Đối chiếu mẫu báo cáo trường, kiểm tra trích dẫn và nhận xác nhận phạm vi từ GVHD.
