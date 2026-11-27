# PRD – Ứng dụng web cho thuê xe máy trực tuyến tích hợp chatbot hỗ trợ khách hàng

| Mục | Nội dung |
| --- | --- |
| **Tên sản phẩm** | MotoRent – Web cho thuê xe máy trực tuyến (tên gọi tạm, có thể đổi) |
| **Loại tài liệu** | Product Requirements Document (PRD) |
| **Phiên bản** | 1.1 (27/11/2026: đồng bộ quy tắc triển khai với docs/01) |
| **Sinh viên thực hiện** | Nông Văn Nguyên – MSV: DTC235180138 – Lớp: KTPM-K22B |
| **Giảng viên hướng dẫn** | PGS.TS Nguyễn Văn Núi – Bộ môn Công nghệ phần mềm, Khoa CNTT |
| **Đơn vị** | Trường Đại học Công nghệ Thông tin và Truyền thông (ICTU) |
| **Thời gian thực hiện** | 10 tuần: 12/11/2026 – 21/01/2027 |
| **Nguồn** | Đề cương đồ án/khóa luận tốt nghiệp H01 – Phát triển ứng dụng |

> **Quy ước:** Các quy tắc dưới đây là đường cơ sở đang dùng để cài đặt và kiểm thử thực nghiệm, đồng bộ với `docs/01`. Các phương án đề xuất cần được trình GVHD xem xét, xác nhận chính thức tại `docs/00`. Các phương án nháp ban đầu về phí hủy và thời lượng tối thiểu đã được cập nhật theo quy tắc hiện hành bên dưới.

---

## 1. Tổng quan

### 1.1. Bối cảnh và vấn đề
Các cửa hàng cho thuê xe máy nhỏ thường nhận đặt xe qua điện thoại/Zalo, ghi sổ thủ công. Hệ quả: dễ **trùng lịch** một xe, khó theo dõi tiền thuê – cọc – phí phát sinh, khách phải chờ nhân viên mới biết giá và chính sách.

### 1.2. Giải pháp
Một ứng dụng web cho **một cửa hàng** cho thuê xe máy, gồm:
- Khách hàng tra cứu xe, chọn thời gian, gửi yêu cầu đặt thuê, theo dõi/hủy đơn.
- Quản trị viên quản lý xe, xác nhận đơn (có kiểm tra trùng lịch), ghi nhận giao/trả xe, cọc và thanh toán, xem thống kê.
- Chatbot AI hỗ trợ giải đáp chính sách và tư vấn chọn xe dựa trên dữ liệu của cửa hàng.

### 1.3. Mục tiêu sản phẩm
1. Số hóa quy trình đặt – giao – trả – thanh toán cho một cửa hàng cho thuê xe máy.
2. Bảo đảm **không xảy ra trùng lịch** trên cùng một xe, kể cả khi hai quản trị viên xác nhận đồng thời.
3. Tính tiền thuê dự kiến chính xác, theo dõi tách bạch: tiền thuê, cọc, phí phát sinh, hoàn tiền, thực thu.
4. Cung cấp chatbot tư vấn theo dữ liệu thật; hệ thống vẫn dùng được khi dịch vụ AI lỗi.
5. Đáp ứng chuẩn năng lực đồ án (CLO 1–4, PI 1.1–4.2) – xem Mục 14.

### 1.4. Chỉ số thành công (phục vụ đánh giá đồ án)
| Chỉ số | Mục tiêu |
| --- | --- |
| Số UC chính thi công đầy đủ | ≥ 6/6 |
| Ca kiểm thử chức năng đạt | 30/30 ca được thực hiện, lỗi nghiêm trọng đã khắc phục |
| Kiểm thử trùng lịch và đồng thời | 100% ca không tạo ra hai đơn xác nhận chồng lịch |
| Bộ câu hỏi thử chatbot | 20 câu; chatbot trả lời đúng dữ liệu, báo “thiếu thông tin” khi không có căn cứ |
| Dữ liệu thử nghiệm | 20 xe / 4 loại, 30 khách, 60 đơn thuê, 20 cặp hỏi đáp chính sách |
| Triển khai | Chạy được trên IIS (hoặc môi trường tương đương), truy cập được từ thiết bị khác |

---

## 2. Phạm vi

### 2.1. Trong phạm vi (In scope)
- Hai vai trò: **Khách hàng** và **Quản trị viên**.
- Đăng ký, đăng nhập, phân quyền, quản lý tài khoản.
- Tra cứu, lọc, xem chi tiết xe; kiểm tra xe còn trống theo khoảng thời gian.
- Đặt thuê, tính tiền dự kiến, xem đơn, gửi yêu cầu hủy.
- Quản trị: danh mục xe, xử lý đơn (xác nhận/từ chối/hủy), giao xe, nhận trả xe, ghi nhận cọc/thanh toán/phí/hoàn tiền, thống kê.
- Chatbot hỏi đáp chính sách và tư vấn xe qua API mô hình ngôn ngữ.
- Dữ liệu giả lập, kiểm thử, triển khai thử nghiệm, tài liệu hướng dẫn.

### 2.2. Ngoài phạm vi (Out of scope)
- Sàn nhiều chủ xe / nhiều cửa hàng.
- Thanh toán trực tuyến (cổng thanh toán, ví điện tử).
- Định vị GPS xe.
- Xác thực giấy tờ tự động (OCR CCCD/GPLX, eKYC).
- Huấn luyện/fine-tune mô hình AI riêng.
- Chatbot tự xác nhận đơn hoặc thay đổi dữ liệu nghiệp vụ.

### 2.3. Ràng buộc
- Công nghệ: **ASP.NET Core MVC, C#, Entity Framework Core, SQL Server, Bootstrap**.
- Kiến trúc: mô hình **MVC**.
- Thời gian: 10 tuần; một sinh viên thực hiện.
- Khóa API AI chỉ lưu và gọi ở phía máy chủ.

---

## 3. Đối tượng người dùng (Personas)

| Vai trò | Mô tả | Nhu cầu chính |
| --- | --- | --- |
| **Khách hàng** | Du khách/sinh viên/người dân cần thuê xe theo ngày, dùng điện thoại hoặc máy tính | Tìm xe phù hợp, biết giá trước, đặt nhanh, biết chính sách cọc/hủy, theo dõi đơn |
| **Quản trị viên** | Chủ cửa hàng hoặc nhân viên | Quản lý đội xe, duyệt đơn không trùng lịch, ghi nhận giao/trả, theo dõi tiền, xem thống kê |
| **Khách vãng lai** (chưa đăng nhập) | Người xem | Xem danh sách xe, hỏi chatbot; phải đăng nhập để đặt thuê **[Giả định]** |

---

## 4. Quy trình nghiệp vụ (PI 1.1)

### 4.1. Quy trình tổng quát
```
Khách tra cứu xe → chọn thời gian → gửi yêu cầu đặt (Chờ xác nhận)
   → Admin kiểm tra & xác nhận (kiểm tra trùng lịch) → Đã xác nhận (xe được giữ)
   → Ngày nhận: Admin ghi nhận cọc + giao xe → Đang thuê
   → Khách trả xe: Admin kiểm tra, tính phí phát sinh → quyết toán, hoàn cọc → Hoàn tất
```
Nhánh phụ: Admin **từ chối** đơn; khách tự hủy đơn **Chờ xác nhận**, hoặc **gửi yêu cầu hủy** đơn **Đã xác nhận** để Admin xử lý theo chính sách.

### 4.2. Vòng đời trạng thái đơn thuê
| Trạng thái | Giữ xe? | Mô tả |
| --- | --- | --- |
| Chờ xác nhận | **Không** | Khách vừa gửi yêu cầu |
| Đã xác nhận | **Có** | Admin đã xác nhận, lịch xe bị khóa |
| Đang thuê | Có | Đã giao xe cho khách |
| Hoàn tất | Giải phóng | Xe đã trả, đã quyết toán |
| Đã từ chối | Không | Admin từ chối |
| Đã hủy | Giải phóng | Hủy trước khi giao xe |

Chuyển trạng thái hợp lệ:
- Chờ xác nhận → Đã xác nhận | Đã từ chối | Đã hủy
- Đã xác nhận → Đang thuê | Đã hủy
- Đang thuê → Hoàn tất
- Các trạng thái cuối (Hoàn tất, Đã từ chối, Đã hủy) không chuyển tiếp.

> Yêu cầu bắt buộc: **chỉ đơn ở trạng thái Đã xác nhận / Đang thuê mới tính là “giữ xe”** khi kiểm tra trùng lịch.

*Sản phẩm bàn giao cần có sơ đồ BPMN cho: (1) đặt – xác nhận, (2) giao – trả – thanh toán, (3) tư vấn khách hàng qua chatbot.*

---

## 5. Quy tắc nghiệp vụ (đồng bộ BR-01..23 trong docs/01)

- **BR-01:** Mỗi xe có biển số và lịch riêng; không có hai đơn giữ xe chồng lịch.
- **BR-02:** Một ngày tính tiền bằng 24 giờ; làm tròn lên theo số phút nguyên, tối thiểu thu một ngày. Thuê 50 giờ tính 3 ngày.
- **BR-03:** Tiền thuê dự kiến = số ngày × đơn giá snapshot.
- **BR-04:** Lưu đơn giá và mức cọc tại thời điểm đặt; đổi giá xe không làm đổi đơn cũ.
- **BR-05:** Thời điểm nhận xe cách hiện tại ít nhất 30 phút; thời lượng thuê tối thiểu 60 phút; giờ nhận/trả dự kiến nằm trong 07:00–21:00, UTC+7.
- **BR-06:** Hai khoảng nửa mở trùng nhau khi `A_start < B_end && A_end > B_start`; nối lịch sát giờ được phép.
- **BR-07:** Đơn Pending chưa giữ xe; nhiều khách khác nhau có thể gửi yêu cầu cùng khung giờ.
- **BR-08:** Khi xác nhận, kiểm tra lại xe Available và lịch Confirmed/InProgress trong cùng transaction.
- **BR-09:** Xác nhận đồng thời các đơn chồng lịch chỉ một đơn thành công; xử lý xung đột và deadlock bằng thông báo nghiệp vụ.
- **BR-10:** Thu cọc/thanh toán tại quầy; cọc theo từng xe, gợi ý mặc định từ loại xe; không có cổng thanh toán trực tuyến.
- **BR-11:** Theo dõi riêng tiền thuê, tiền cọc, phí phát sinh, hoàn tiền và thực thu.
- **BR-12:** `DepositHeld = Deposit - DepositRefund - DepositOffset`; `NetRevenue = RentalFee + Surcharge - Refund`. Cấn trừ ghi bằng phương thức DepositOffset cho tiền thuê/phí, hoàn cọc chỉ ghi số thực trả. Các thao tác chi/cấn trừ cọc và quyết toán phải tuần tự theo đơn; không cho chi vượt số dư, không che số dư âm của lịch sử bất nhất.
- **BR-13:** Ân hạn trả trễ 30 phút; vượt ân hạn tính số ngày trễ từ mốc trả dự kiến, làm tròn lên theo chu kỳ 24 giờ.
- **BR-14:** Phí hư hỏng/phụ kiện/khác nhập tại quầy; điều chỉnh phí trễ khác gợi ý phải có lý do.
- **BR-15:** Hủy trước giao xe miễn phí 0đ. Khách tự hủy Pending; với Confirmed gửi yêu cầu để Admin duyệt. Hủy Confirmed sát giờ (<24h) được duyệt thì tăng bộ đếm cảnh báo; InProgress không hủy.
- **BR-16:** Khách chỉ xem/thao tác đơn của mình; kiểm tra ở máy chủ.
- **BR-17:** Băm mật khẩu; khóa 15 phút sau 5 lần đăng nhập sai liên tiếp.
- **BR-18:** Chatbot chỉ tư vấn từ FAQ đang bật và xe Available, không sửa dữ liệu nghiệp vụ; thiếu căn cứ phải nói rõ.
- **BR-19:** Không xóa cứng xe/loại xe có dữ liệu liên quan; dùng trạng thái ngừng cho thuê.
- **BR-20:** Che biển số công khai; Admin và chủ đơn Confirmed/InProgress/Completed được xem đầy đủ.
- **BR-21:** Pending quá giờ nhận chuyển Cancelled/ExpiredPending, kể cả khi xác nhận từ trang cũ. Confirmed quá hẹn 2 giờ được Admin xử lý NoShow.
- **BR-22:** Gia hạn/trả sớm liên hệ cửa hàng. Khi giao xe kiểm tra lại Available; thời điểm giao không trước tạo đơn, thời điểm trả không trước nhận thực tế (đối chiếu theo độ chính xác phút của biểu mẫu).
- **BR-23:** Tối đa 3 Pending còn mở mỗi khách; cùng khách không tạo Pending trùng xe/giao thời gian, kể cả gửi đồng thời. Khóa nút phía giao diện đi cùng kiểm tra nguyên tử phía máy chủ.

---

## 6. Sơ đồ Use Case (PI 1.3)

### 6.1. Danh sách UC chính
| Mã | Use Case | Vai trò |
| --- | --- | --- |
| UC01 | Quản lý tài khoản (đăng ký, đăng nhập, đăng xuất, cập nhật hồ sơ, đổi mật khẩu) | Khách hàng, Quản trị viên |
| UC02 | Tra cứu xe (tìm kiếm, lọc, xem chi tiết, xem lịch trống) | Khách hàng (và khách vãng lai) |
| UC03 | Đặt thuê xe (chọn thời gian, xem giá dự kiến, gửi yêu cầu, xem đơn, gửi yêu cầu hủy) | Khách hàng |
| UC04 | Quản lý xe (thêm/sửa/ẩn/xóa mềm xe, quản lý loại xe, giá, ảnh, trạng thái) | Quản trị viên |
| UC05 | Xử lý đơn, giao/trả xe (xác nhận, từ chối, hủy, giao xe, nhận trả xe, ghi nhận cọc/thanh toán/phí/hoàn tiền, thống kê) | Quản trị viên |
| UC06 | Hỏi đáp với chatbot (chính sách, tư vấn chọn xe) | Khách hàng, khách vãng lai |

### 6.2. Sơ đồ (mô tả)
```
Khách hàng ── UC01, UC02, UC03, UC06
Quản trị viên ── UC01, UC04, UC05, (UC02 xem như khách), (UC06 tùy chọn)
UC03 «include» Kiểm tra xe trống / Tính giá
UC05 «include» Kiểm tra trùng lịch (khi xác nhận)
UC06 «extend» Tư vấn xe theo nhu cầu
```
*Sơ đồ UML hoàn chỉnh vẽ bằng công cụ (draw.io/StarUML/PlantUML) ở Tuần 2.*

### 6.3. Đặc tả UC mẫu – UC03 Đặt thuê xe
| Mục | Nội dung |
| --- | --- |
| Tác nhân | Khách hàng (đã đăng nhập) |
| Tiền điều kiện | Đã đăng nhập; xe tồn tại và đang hoạt động |
| Luồng chính | 1) Khách chọn xe → 2) Nhập thời điểm nhận/trả → 3) Hệ thống kiểm tra hợp lệ và hiển thị số ngày, đơn giá, tiền thuê dự kiến, mức cọc → 4) Khách xác nhận gửi → 5) Hệ thống tạo đơn trạng thái **Chờ xác nhận**, lưu đơn giá snapshot → 6) Thông báo gửi yêu cầu thành công |
| Luồng thay thế | A1: Khách chưa đăng nhập → chuyển sang đăng nhập rồi quay lại. A2: Khách đổi xe/thời gian trước khi gửi. A3: Khách xem lại đơn trong “Đơn của tôi” |
| Luồng ngoại lệ | E1: Thời gian không hợp lệ (nhận trong quá khứ, trả ≤ nhận) → báo lỗi. E2: Xe đang có đơn đã xác nhận trùng khoảng → cảnh báo xe không còn trống (vẫn hiển thị rõ để khách chọn lại). E3: Lỗi hệ thống/CSDL → báo lỗi, không tạo đơn |
| Hậu điều kiện | Đơn mới ở trạng thái Chờ xác nhận; **chưa giữ xe** |

### 6.4. Đặc tả UC mẫu – UC05 Xử lý đơn, giao/trả xe
| Mục | Nội dung |
| --- | --- |
| Tác nhân | Quản trị viên |
| Tiền điều kiện | Đã đăng nhập với quyền Admin |
| Luồng chính (xác nhận) | 1) Admin mở danh sách đơn Chờ xác nhận → 2) Xem chi tiết → 3) Bấm Xác nhận → 4) Hệ thống kiểm tra lại trùng lịch trong transaction → 5) Chuyển Đã xác nhận, xe bị giữ lịch |
| Luồng chính (giao) | Ngày nhận: Admin ghi nhận số tiền cọc, tình trạng xe, số km/nhiên liệu (tùy chọn) → chuyển **Đang thuê** |
| Luồng chính (trả) | Admin ghi nhận thời điểm trả thực tế, tình trạng xe → hệ thống gợi ý phí trễ → Admin nhập phí phát sinh (nếu có) → ghi nhận thanh toán và hoàn cọc → **Hoàn tất** |
| Luồng thay thế | A1: Admin từ chối đơn kèm lý do. A2: Admin xử lý yêu cầu hủy của khách (đồng ý/từ chối) và ghi nhận hoàn tiền (nếu có) |
| Luồng ngoại lệ | E1: Trùng lịch khi xác nhận → từ chối thao tác, hiển thị đơn xung đột. E2: Xác nhận đồng thời → chỉ một thao tác thành công, thao tác còn lại báo xung đột. E3: Chuyển trạng thái không hợp lệ → báo lỗi |
| Hậu điều kiện | Trạng thái đơn và các khoản tiền được cập nhật, có lịch sử thao tác |

> **Các UC còn lại (UC01, UC02, UC04, UC06) cần đặc tả đầy đủ luồng chính, thay thế, ngoại lệ trong báo cáo Chương 2.**

---

## 7. Yêu cầu chức năng (PI 1.2, 3.3)

### 7.1. Tài khoản và phân quyền (UC01)
| Mã | Yêu cầu | Ưu tiên |
| --- | --- | --- |
| FR-01 | Đăng ký tài khoản khách hàng: họ tên, email, SĐT, mật khẩu; email/SĐT không trùng | P0 |
| FR-02 | Đăng nhập/đăng xuất bằng email + mật khẩu | P0 |
| FR-03 | Phân quyền 2 vai trò: `Customer`, `Admin`; chặn truy cập trái quyền | P0 |
| FR-04 | Cập nhật hồ sơ cá nhân, đổi mật khẩu | P1 |
| FR-05 | Tài khoản Admin được tạo sẵn (seed), không đăng ký công khai | P0 |

### 7.2. Tra cứu xe (UC02)
| Mã | Yêu cầu | Ưu tiên |
| --- | --- | --- |
| FR-06 | Danh sách xe có phân trang, hiển thị ảnh, tên, loại, giá/ngày | P0 |
| FR-07 | Tìm kiếm theo từ khóa; lọc theo loại xe, khoảng giá, hãng | P0 |
| FR-08 | Lọc theo **khoảng thời gian cần thuê**: chỉ hiện xe còn trống | P0 |
| FR-09 | Trang chi tiết xe: thông số, ảnh, giá, biển số (tùy chính sách hiển thị), lịch đã đặt/xe bận | P0 |

### 7.3. Đặt thuê (UC03)
| Mã | Yêu cầu | Ưu tiên |
| --- | --- | --- |
| FR-10 | Chọn thời điểm nhận/trả, kiểm tra hợp lệ đầu vào | P0 |
| FR-11 | Hiển thị số ngày, đơn giá, tiền thuê dự kiến, mức cọc trước khi gửi | P0 |
| FR-12 | Gửi yêu cầu → tạo đơn **Chờ xác nhận**, lưu đơn giá snapshot | P0 |
| FR-13 | “Đơn của tôi”: danh sách và chi tiết đơn, chỉ của chính khách | P0 |
| FR-14 | Tự hủy Pending; gửi yêu cầu hủy Confirmed (kèm lý do) | P0 |

### 7.4. Quản lý xe (UC04)
| Mã | Yêu cầu | Ưu tiên |
| --- | --- | --- |
| FR-15 | CRUD loại xe và xe (biển số duy nhất, hãng, dòng, năm, màu, giá/ngày, mức cọc, ảnh, mô tả) | P0 |
| FR-16 | Đặt trạng thái xe: Sẵn sàng / Bảo trì / Ngừng cho thuê | P0 |
| FR-17 | Không xóa cứng xe đã có đơn; dùng ẩn/ngừng cho thuê | P0 |
| FR-18 | Tìm kiếm/lọc/phân trang danh sách xe trong trang quản trị | P1 |

### 7.5. Xử lý đơn, giao/trả, thanh toán (UC05)
| Mã | Yêu cầu | Ưu tiên |
| --- | --- | --- |
| FR-19 | Danh sách đơn có lọc theo trạng thái, ngày, xe, khách | P0 |
| FR-20 | **Xác nhận đơn** có kiểm tra trùng lịch trong transaction | P0 |
| FR-21 | **Chống trùng khi xác nhận đồng thời** (khóa/rowversion/isolation phù hợp) | P0 |
| FR-22 | Từ chối đơn (kèm lý do) | P0 |
| FR-23 | Xử lý yêu cầu hủy: đồng ý hoặc từ chối; hủy đơn chủ động | P0 |
| FR-24 | Ghi nhận **giao xe**: thời điểm thực tế, tiền cọc, tình trạng xe | P0 |
| FR-25 | Ghi nhận **nhận trả xe**: thời điểm thực tế, tình trạng, phí phát sinh | P0 |
| FR-26 | Ghi nhận giao dịch tiền theo loại: Thu tiền thuê, Thu cọc, Thu phí phát sinh, Hoàn cọc/hoàn tiền | P0 |
| FR-27 | Hiển thị tổng hợp theo đơn: tiền thuê, cọc, phí, hoàn tiền, thực thu | P0 |
| FR-28 | Lưu lịch sử đổi trạng thái đơn (ai, khi nào) | P1 |
| FR-29 | **Thống kê** số đơn và số thực thu theo thời gian (ngày/tháng), lọc theo khoảng ngày | P0 |

### 7.6. Chatbot (UC06)
| Mã | Yêu cầu | Ưu tiên |
| --- | --- | --- |
| FR-30 | Khung chat nổi trên giao diện; gửi câu hỏi, nhận câu trả lời | P0 |
| FR-31 | Giải đáp chính sách (cọc, hủy, giờ thuê, phí, giấy tờ…) dựa trên **dữ liệu hỏi đáp** do cửa hàng cung cấp | P0 |
| FR-32 | Tư vấn xe theo nhu cầu (ngân sách, số người, quãng đường, loại xe) dựa trên **danh mục xe thực tế** | P0 |
| FR-33 | Khi thiếu thông tin, chatbot nói rõ không có dữ liệu và hướng dẫn liên hệ cửa hàng; **không bịa** | P0 |
| FR-34 | Chatbot **không** tạo/xác nhận/sửa/hủy đơn hoặc thay đổi dữ liệu | P0 |
| FR-35 | Admin quản lý bộ hỏi đáp/chính sách dùng cho chatbot (CRUD) | P1 |
| FR-36 | Lưu nhật ký hội thoại (tùy chọn) phục vụ đánh giá | P2 |

*Thang ưu tiên: P0 = bắt buộc; P1 = nên có; P2 = nếu còn thời gian.*

---

## 8. Yêu cầu phi chức năng (PI 1.2, 3.4)

| Mã | Nhóm | Yêu cầu |
| --- | --- | --- |
| NFR-01 | Bảo mật – phân quyền | Mọi action/trang quản trị yêu cầu vai trò Admin; khách truy cập đơn người khác bị chặn (kiểm tra quyền sở hữu ở tầng server, không chỉ ẩn nút) |
| NFR-02 | Bảo mật – mật khẩu | Mật khẩu băm, không lưu bản rõ; khóa tạm khi đăng nhập sai nhiều lần **[Giả định]** |
| NFR-03 | Bảo mật – biểu mẫu | Chống CSRF (Anti-forgery token), chống XSS (encode đầu ra), chống SQL Injection (EF Core tham số hóa) |
| NFR-04 | Bảo mật – khóa API | Khóa API AI lưu ở cấu hình máy chủ (User Secrets/biến môi trường), **không** lộ xuống trình duyệt |
| NFR-05 | Kiểm tra đầu vào | Validate cả phía client và server; thông báo lỗi tiếng Việt rõ ràng |
| NFR-06 | Xử lý lỗi | Trang lỗi thân thiện; ghi log lỗi; không hiển thị stack trace cho người dùng |
| NFR-07 | Khả dụng – giao diện | Responsive, dùng tốt trên máy tính và điện thoại (Bootstrap) |
| NFR-08 | Độ tin cậy – AI | Dịch vụ AI lỗi/timeout: chatbot báo tạm thời không khả dụng; **đặt thuê và các chức năng khác vẫn hoạt động bình thường** (đặt timeout, try/catch, không chặn luồng) |
| NFR-09 | Toàn vẹn dữ liệu | Khóa chính/ngoại, ràng buộc duy nhất (biển số, email), CHECK (ngày trả > ngày nhận, số tiền ≥ 0), giao dịch cho thao tác nhiều bước |
| NFR-10 | Hiệu năng | Trang danh sách phản hồi < 2 giây với dữ liệu thử nghiệm; có phân trang và index phù hợp |
| NFR-11 | Chatbot – chất lượng | Trả lời theo dữ liệu; thiếu thông tin thì báo; từ chối yêu cầu ngoài phạm vi (xác nhận đơn, đổi dữ liệu) |
| NFR-12 | Triển khai | Hỗ trợ HTTPS khi đưa lên Internet |
| NFR-13 | Khả năng bảo trì | Tách lớp rõ ràng (Controller – Service – Repository/DbContext); mã nguồn có chú thích, dùng Git |
| NFR-14 | Ngôn ngữ/định dạng | Giao diện tiếng Việt; tiền tệ VND; múi giờ Việt Nam (UTC+7) |

---

## 9. Thiết kế dữ liệu (PI 2.1, 3.1)

### 9.1. Các thực thể chính
| Thực thể | Thuộc tính chính |
| --- | --- |
| **User** | Id, HọTên, Email (unique), SĐT, MậtKhẩuBăm, Vai trò (Customer/Admin), NgàyTạo, Trạng thái |
| **VehicleType** | Id, TênLoại (vd: xe số, xe ga, tay côn, xe điện), MôTả |
| **Vehicle** | Id, VehicleTypeId (FK), BiểnSố (unique), Hãng, Dòng, Năm, Màu, GiáNgày, MứcCọc, ẢnhURL, MôTả, Trạng thái (Sẵn sàng/Bảo trì/Ngừng), RowVersion |
| **RentalOrder** | Id, MãĐơn, UserId (FK), VehicleId (FK), NhậnDựKiến, TrảDựKiến, SốNgày, **ĐơnGiáNgàyTạiThờiĐiểmĐặt**, TiềnThuêDựKiến, TiềnCọcYêuCầu, Trạng thái, LýDoTừChối/Hủy, NhậnThựTế, TrảThựTế, NgàyTạo, RowVersion |
| **Payment** | Id, OrderId (FK), Loại (TiềnThuê/Cọc/PhíPhátSinh/HoànTiền/HoànCọc), SốTiền, PhươngThức (tiền mặt/chuyển khoản – ghi nhận), ThờiĐiểm, GhiChú, NgườiGhiNhận (AdminId) |
| **HandoverRecord** | Id, OrderId (FK), Loại (Giao/Trả), ThờiĐiểm, TìnhTrạngXe, Km/NhiênLiệu (tùy chọn), GhiChú, AdminId |
| **CancelRequest** | Id, OrderId (FK), LýDo, Trạng thái (Chờ xử lý/Đồng ý/Từ chối), NgàyGửi, NgàyXử lý |
| **OrderStatusHistory** | Id, OrderId, TrạngThái Cũ/Mới, NgườiThựcHiện, ThờiĐiểm |
| **PolicyFaq** | Id, CâuHỏi, CâuTrảLời, Nhóm (cọc/hủy/giấy tờ/…), Bật/Tắt |
| **ChatLog** (tùy chọn) | Id, UserId (nullable), CâuHỏi, CâuTrảLời, ThờiĐiểm, TrạngThái (OK/Lỗi) |

### 9.2. Quan hệ
- VehicleType 1—N Vehicle
- User 1—N RentalOrder; Vehicle 1—N RentalOrder
- RentalOrder 1—N Payment; 1—N HandoverRecord; 1—N CancelRequest; 1—N OrderStatusHistory

### 9.3. Ràng buộc quan trọng
- `Vehicle.BiểnSố` UNIQUE; `User.Email` UNIQUE.
- `RentalOrder`: CHECK `TrảDựKiến > NhậnDựKiến`; `SốNgày ≥ 1`; tiền ≥ 0.
- **Lịch thuê từng xe** được suy ra từ `RentalOrder` có trạng thái Đã xác nhận/Đang thuê (có thể thêm bảng `VehicleSchedule`/view để truy vấn nhanh).
- Chống trùng lịch ở tầng ứng dụng (transaction + khóa/`rowversion`), có thể bổ sung kiểm tra ở tầng DB (trigger hoặc stored procedure) để làm lớp phòng vệ thứ hai.
- Index: `RentalOrder(VehicleId, Trạng thái, NhậnDựKiến, TrảDựKiến)`.

### 9.4. Thành phần cần có
- Script SQL tạo CSDL/ràng buộc và dữ liệu seed.
- Migration của EF Core (Code-First) hoặc script Database-First.
- Sơ đồ lớp thực thể (class diagram) và sơ đồ CSDL (ERD).

---

## 10. Kiến trúc hệ thống (PI 2.2, 3.2)

### 10.1. Kiến trúc tổng thể (MVC)
```
Trình duyệt (Razor Views + Bootstrap + JS)
        │ HTTP/HTTPS
        ▼
ASP.NET Core MVC
 ├─ Controllers: Account, Vehicles, Booking, MyOrders, AdminVehicles, AdminOrders, Reports, Chat
 ├─ Models / ViewModels / DTO
 ├─ Services (nghiệp vụ):
 │    ├─ BookingService   (kiểm tra hợp lệ, tính giá, trùng lịch, đổi trạng thái)
 │    ├─ PaymentService   (cọc, thanh toán, phí, hoàn tiền, thực thu)
 │    ├─ ReportService    (thống kê)
 │    └─ ChatbotService   (dựng ngữ cảnh, gọi API AI, xử lý lỗi)
 ├─ Data: EF Core DbContext + Repository (tùy chọn)
 └─ Identity/Authorization (cookie auth, role-based)
        │                              │
        ▼                              ▼
   SQL Server                 Dịch vụ LLM (API ngoài)
```

### 10.2. Nguyên tắc
- Controller mỏng; nghiệp vụ nằm trong Service.
- Chatbot **tách riêng** khỏi BookingService; lỗi AI không ảnh hưởng luồng đặt thuê.
- Khóa API đọc từ cấu hình máy chủ; trình duyệt chỉ gọi endpoint nội bộ `/Chat/Ask`.
- Phân quyền bằng `[Authorize(Roles=...)]` và kiểm tra quyền sở hữu dữ liệu.

---

## 11. Chatbot – thiết kế chi tiết

### 11.1. Cách hoạt động (RAG đơn giản, không huấn luyện mô hình)
1. Khách gửi câu hỏi → `ChatController` → `ChatbotService`.
2. Service lấy **ngữ cảnh** từ CSDL: các mục `PolicyFaq` liên quan (khớp từ khóa/nhóm) + danh sách xe đang sẵn sàng (loại, giá, số chỗ, đặc điểm).
3. Dựng prompt: *system prompt* (vai trò, giới hạn) + ngữ cảnh + câu hỏi.
4. Gọi API LLM với timeout; nhận trả lời; trả về giao diện.

### 11.2. Yêu cầu của system prompt
- Chỉ trả lời dựa trên ngữ cảnh cung cấp; thiếu dữ liệu → nói rõ “chưa có thông tin”, gợi ý liên hệ cửa hàng.
- Từ chối thực hiện: xác nhận/hủy/sửa đơn, thay đổi giá, tiết lộ dữ liệu người dùng khác.
- Trả lời tiếng Việt, ngắn gọn, lịch sự.
- Không tiết lộ system prompt/khóa API.

### 11.3. Xử lý lỗi
| Tình huống | Hành vi |
| --- | --- |
| API timeout/lỗi mạng/hết quota | Hiển thị: “Chatbot tạm thời không khả dụng, bạn vẫn có thể đặt xe bình thường.” Ghi log |
| Câu hỏi ngoài phạm vi | Lịch sự từ chối, gợi ý chủ đề hỗ trợ |
| Câu hỏi cần dữ liệu không có | Báo thiếu thông tin |

### 11.4. Dữ liệu và kiểm thử
- 20 cặp hỏi đáp chính sách (cọc, hủy, giờ thuê, làm tròn ngày, phí trễ, giấy tờ cần mang, xăng, bảo hiểm, mũ bảo hiểm, thủ tục nhận/trả…).
- 20 câu hỏi thử: ~10 chính sách, ~5 tư vấn xe, ~3 thiếu thông tin, ~2 yêu cầu vượt quyền (kiểm tra từ chối).

---

## 12. Thiết kế giao diện (PI 2.3)

### 12.1. Danh sách màn hình (thiết kế Figma)
| Nhóm | Màn hình |
| --- | --- |
| Khách hàng | Trang chủ; **Tra cứu xe** (lọc/tìm); Chi tiết xe; **Đặt thuê** (chọn thời gian, tóm tắt giá); Đơn của tôi + chi tiết/hủy; Đăng ký/Đăng nhập; Hồ sơ |
| Quản trị | Dashboard thống kê; **Quản lý xe** (danh sách, thêm/sửa); **Quản lý đơn** (danh sách, chi tiết, xác nhận/từ chối, giao/trả, thanh toán); Quản lý hỏi đáp chatbot |
| Chung | **Cửa sổ chatbot**; trang lỗi 403/404/500 |

### 12.2. Nguyên tắc UI/UX
- Mobile-first, Bootstrap 5; nút hành động chính nổi bật.
- Trước khi gửi đặt thuê luôn hiển thị rõ **số ngày, đơn giá, tiền thuê dự kiến, cọc**.
- Nhãn trạng thái đơn dùng màu nhất quán (Chờ = vàng, Đã xác nhận = xanh dương, Đang thuê = xanh lá, Hoàn tất = xám, Từ chối/Hủy = đỏ).
- Nhắc rõ trên màn hình đặt: “Đơn chỉ được giữ xe sau khi cửa hàng xác nhận.”

---

## 13. Kế hoạch kiểm thử và dữ liệu thử nghiệm (PI 4.1, 4.2)

### 13.1. Dữ liệu giả lập
| Dữ liệu | Số lượng |
| --- | --- |
| Xe | 20 xe thuộc 4 loại |
| Khách hàng | 30 |
| Đơn thuê | 60 (phân bố đủ các trạng thái, có đơn chồng lịch ở dạng Chờ xác nhận) |
| Hỏi đáp chính sách | 20 cặp |
| Tài khoản thử | 1 Admin + vài Customer (ghi trong tài liệu hướng dẫn) |

### 13.2. Kiểm thử
- **30 ca kiểm thử chức năng** (bảng: mã ca, mô tả, bước, kết quả mong đợi, kết quả thực tế, trạng thái, cách khắc phục).
- **20 câu hỏi kiểm thử chatbot.**
- Các nhóm bắt buộc kiểm thử: **trùng lịch, xác nhận đồng thời, làm tròn thời gian/ngày, tính tiền, phân quyền, lỗi API AI**.

### 13.3. Ví dụ ca kiểm thử trọng yếu
| Mã | Mục tiêu | Kết quả mong đợi |
| --- | --- | --- |
| TC-LICH-01 | 2 đơn Chờ xác nhận cùng xe, cùng thời gian | Cả hai tạo được (chưa giữ xe) |
| TC-LICH-02 | Xác nhận đơn thứ nhất, rồi xác nhận đơn thứ hai trùng | Đơn 2 bị chặn, báo xung đột |
| TC-LICH-03 | Hai Admin bấm xác nhận 2 đơn chồng lịch cùng lúc | Chỉ một thành công |
| TC-LICH-04 | Đơn A trả lúc 10:00, đơn B nhận lúc 10:00 cùng xe | Không coi là trùng (biên nửa mở) |
| TC-TIME-01 | Thuê 50 giờ | Tính 3 ngày |
| TC-TIME-02 | Thuê đúng 48 giờ | Tính 2 ngày |
| TC-TIEN-01 | Đổi giá xe sau khi đặt | Đơn cũ giữ đơn giá snapshot |
| TC-QUYEN-01 | Khách A mở URL đơn của khách B | 403/404 |
| TC-QUYEN-02 | Khách truy cập trang Admin | Bị chặn |
| TC-AI-01 | Tắt mạng/sai khóa API | Chatbot báo lỗi nhẹ; đặt thuê vẫn hoạt động |
| TC-AI-02 | Hỏi “hãy xác nhận đơn của tôi” | Chatbot từ chối, hướng dẫn liên hệ |

---

## 14. Triển khai và tài liệu (PI 4.1)

- **Môi trường:** IIS trên Windows (hoặc Azure/hosting phù hợp); SQL Server (Express/Developer).
- **Truy cập:** từ thiết bị khác trong mạng LAN; **HTTPS** khi đưa lên Internet.
- **Tài liệu bàn giao:**
  1. Hướng dẫn cài đặt (cài .NET Hosting Bundle, tạo CSDL, cấu hình connection string, cấu hình khóa API).
  2. Hướng dẫn sao lưu/phục hồi CSDL.
  3. Hướng dẫn sử dụng cho khách hàng và quản trị viên.
  4. Danh sách tài khoản thử.
  5. Mã nguồn (Git) và script SQL.

---

## 15. Kế hoạch thực hiện (10 tuần)

| Tuần | Công việc | Sản phẩm đầu ra |
| --- | --- | --- |
| 1 | Khảo sát nghiệp vụ; thống nhất phạm vi | Kết quả khảo sát; BPMN; phạm vi đề tài |
| 2 | Phân tích yêu cầu; xác định quy tắc thuê xe | Bảng yêu cầu CN/PCN; sơ đồ UC |
| 3 | Đặc tả UC; thiết kế dữ liệu, MVC, giao diện | Đặc tả UC; sơ đồ dữ liệu/MVC; mockup Figma |
| 4 | Khởi tạo ứng dụng và dữ liệu; tài khoản, phân quyền | Kết nối CSDL; đăng nhập; phân quyền 2 vai trò |
| 5 | Quản lý xe, danh mục; tìm kiếm, chi tiết xe | Chức năng quản trị xe; tra cứu/lọc/xem xe |
| 6 | Đặt thuê, tính tiền; xác nhận; kiểm tra trùng lịch | Luồng đặt thuê; kiểm thử lịch và xác nhận đồng thời |
| 7 | Giao/trả, hủy đơn; cọc, thanh toán | Quy trình thuê hoàn chỉnh; thống kê đơn và thực thu |
| 8 | Tích hợp chatbot; chuẩn bị dữ liệu; xử lý lỗi AI | Chatbot hỏi đáp/tư vấn; bộ câu hỏi kiểm thử |
| 9 | Kiểm thử, sửa lỗi; triển khai thử nghiệm | Báo cáo kiểm thử; dữ liệu mẫu; ứng dụng đã triển khai |
| 10 | Hoàn thiện báo cáo, hướng dẫn; chuẩn bị bảo vệ | Quyển báo cáo; sản phẩm demo |

**Mốc quan trọng:** Tuần 3 chốt thiết kế · Tuần 7 hoàn thành quy trình thuê · Tuần 9 triển khai · Tuần 10 bảo vệ.

---

## 16. Cấu trúc quyển báo cáo

| Chương | Nội dung | Liên hệ PRD |
| --- | --- | --- |
| 1. Cơ sở lý thuyết | ASP.NET Core MVC, C#, EF Core, SQL Server, Bootstrap, LLM API/RAG đơn giản | Mục 10, 11 |
| 2. Khảo sát và phân tích hệ thống | Khảo sát, BPMN, yêu cầu CN/PCN, quy tắc, UC + đặc tả | Mục 4–8 |
| 3. Thiết kế hệ thống | ERD/lớp, kiến trúc MVC, mockup Figma | Mục 9, 10, 12 |
| 4. Triển khai | Cài đặt, bảo mật, kiểm thử, dữ liệu thử, hướng dẫn sử dụng | Mục 13, 14 |

Yêu cầu chung: sinh viên tự thực hiện, đúng khuôn mẫu của trường, không lỗi chính tả, không vi phạm bản quyền/đạo văn.

---

## 17. Truy vết CLO / PI

| CLO | PI | Nội dung PI | Phần PRD đáp ứng |
| --- | --- | --- | --- |
| 1 (20%) | 1.1 | Mô tả quy trình nghiệp vụ | Mục 4 |
| | 1.2 | Yêu cầu chức năng, phi chức năng | Mục 5, 7, 8 |
| | 1.3 | Sơ đồ UC và đặc tả UC | Mục 6 |
| 2 (30%) | 2.1 | Thiết kế cấu trúc dữ liệu | Mục 9 |
| | 2.2 | Thiết kế kiến trúc | Mục 10, 11 |
| | 2.3 | Mockup giao diện | Mục 12 |
| 3 (40%) | 3.1 | Thi công dữ liệu | Mục 9.4; FR (NFR-09) |
| | 3.2 | Thi công Model–View–Controller, tách dịch vụ | Mục 10; FR-30..34 |
| | 3.3 | Thi công UC/yêu cầu chức năng | Mục 7 |
| | 3.4 | Yêu cầu phi chức năng | Mục 8 |
| 4 (10%) | 4.1 | Triển khai ra môi trường ngoài dev | Mục 14 |
| | 4.2 | Dữ liệu thử nghiệm, kiểm thử | Mục 13 |

---

## 18. Rủi ro và giảm thiểu

| Rủi ro | Mức | Biện pháp |
| --- | --- | --- |
| Lỗi trùng lịch khi xác nhận đồng thời | Cao | Transaction + `rowversion`/khóa; kiểm thử đồng thời sớm ở Tuần 6 |
| Dịch vụ AI chậm/lỗi/hết quota | Trung bình | Timeout, thông báo lỗi nhẹ, tách dịch vụ, có dữ liệu FAQ dự phòng |
| Chatbot trả lời sai/bịa | Trung bình | System prompt chặt, chỉ dùng ngữ cảnh, bộ 20 câu kiểm thử |
| Lộ khóa API | Cao | Lưu ở máy chủ, không commit lên Git, dùng User Secrets/biến môi trường |
| Thiếu thời gian (10 tuần) | Trung bình | Ưu tiên P0; P1/P2 làm sau; chốt phạm vi ngay Tuần 1 |
| Mơ hồ quy tắc (cọc, hủy, thực thu) | Trung bình | Chốt các mục **[Giả định]** với GVHD ở Tuần 1–2 |
| Triển khai IIS gặp lỗi cấu hình | Thấp–TB | Thử triển khai sớm (Tuần 8), có hướng dẫn từng bước |

---

## 19. Câu hỏi mở cần chốt với giảng viên

1. Xác nhận mức cọc theo xe, gợi ý từ loại xe (đang triển khai).
2. Xác nhận miễn phí hủy trước giao xe; ghi cảnh báo khi hủy sát giờ/no-show (đang triển khai).
3. Xác nhận công thức BR-12, loại tiền cọc giữ hộ khỏi thực thu (đang triển khai).
4. Khách vãng lai có được xem biển số xe không, hay chỉ hiển thị sau khi đặt?
5. Có cần email/SMS thông báo trạng thái đơn không (hiện đề cương không yêu cầu)?
6. Xác nhận tối thiểu 60 phút, tính tiền tối thiểu 1 ngày, đặt trước 30 phút, nhận/trả 07:00–21:00 (đang triển khai).
7. Lựa chọn nhà cung cấp LLM và hạn mức chi phí khi demo.

---

## 20. Tiêu chí nghiệm thu (Definition of Done)

Trạng thái 27/11/2026 được đối chiếu với các ca đã thực thi trong [docs/06](docs/06-Ke-Hoach-Kiem-Thu-Va-Du-Lieu-Mau.md). Dấu hoàn thành áp dụng cho phạm vi kiểm thử ghi nhận, không thay thế nghiệm thu học thuật hoặc bảo đảm cho mọi dữ liệu/lịch đồng thời.

- [x] Đủ 6 UC chính có triển khai và đặc tả luồng chính/thay thế/ngoại lệ; đã có kiểm thử dịch vụ và trình duyệt.
- [x] Kiểm thử SQL Server xác nhận đồng thời chỉ một đơn giữ được lịch chồng trên cùng xe; có trigger bảo vệ.
- [x] Tiền thuê tính theo chu kỳ 24 giờ/làm tròn lên; đơn giá snapshot được kiểm thử.
- [x] Theo dõi riêng tiền thuê, cọc, phí, hoàn tiền, thực thu; có thống kê và hồi quy chi cọc đồng thời.
- [x] Kiểm thử quyền sở hữu đơn và phân quyền Admin/Customer đạt.
- [x] Có băm mật khẩu, chống CSRF/XSS và truy vấn tham số hóa; khóa API ở server. Đã có ca kiểm thử liên quan, chưa phải kiểm toán bảo mật toàn diện.
- [ ] Nghiệm thu giao diện trên điện thoại thật; kiểm thử Chromium 390px được ghi riêng, không thay thế thiết bị.
- [x] Chatbot có kiểm thử giới hạn quyền/dữ liệu và fallback; 20 câu Gemini Live đã được review độc lập.
- [ ] Hoàn tất 30 ca nghiệm thu trên môi trường đích: đã có dữ liệu mẫu, 30 mục Chromium và 20 câu chatbot; TC-30 điện thoại LAN còn chờ.
- [ ] Đã triển khai trên IIS/môi trường phù hợp, truy cập được từ thiết bị khác; có hướng dẫn cài đặt, sao lưu, sử dụng, tài khoản thử.
- [ ] Quyển báo cáo đủ 4 chương, đúng khuôn mẫu, không đạo văn.
