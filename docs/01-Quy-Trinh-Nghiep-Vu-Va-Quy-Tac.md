# Tài liệu 01: Quy trình Nghiệp vụ, Sơ đồ Swimlane và Quy tắc Nghiệp vụ Chuẩn hóa

| Thông tin | Chi tiết |
| --- | --- |
| **Dự án** | **MotoRent** – Ứng dụng web cho thuê xe máy trực tuyến tích hợp Chatbot hỗ trợ khách hàng |
| **Mã tài liệu** | `DOC-01-BPMN-BR` |
| **Phiên bản** | 1.2 (27/11/2026 – Đồng bộ khóa tạo đơn, xác nhận, thu chi và kiểm tra giao/trả xe) |
| **Chuẩn đầu ra đáp ứng** | CLO 1 – PI 1.1 (Mô tả quy trình nghiệp vụ), PI 1.2 (Quy tắc nghiệp vụ) |
| **Phục vụ Báo cáo đồ án** | Chương 2 – Khảo sát và phân tích hệ thống |

---

## 1. Tổng quan bài toán và Đề xuất Chuẩn hóa Giả định

### 1.1. Mô hình vận hành thực tế của cửa hàng
**MotoRent** phục vụ bài toán quản lý tập trung cho **một cửa hàng cho thuê xe máy** (Single-store model):
1. **Đặt xe trực tuyến – Giữ xe có kiểm soát**: Khách hàng tra cứu xe trống theo khoảng ngày giờ, kiểm tra lịch trực tiếp, xem trước chi phí minh bạch và gửi yêu cầu đặt thuê. Cửa hàng kiểm duyệt và khóa lịch xe an toàn.
2. **Giao nhận & Thu chi tại quầy**: Mọi giao dịch tiền bạc (thu cọc, thu tiền thuê, thu phí phát sinh, hoàn cọc) và kiểm tra giấy tờ gốc (CCCD/GPLX) diễn ra trực tiếp tại cửa hàng, được Quản trị viên ghi nhận đầy đủ vào hệ thống.
3. **Hỗ trợ tức thời 24/7 bằng Chatbot AI**: Giải đáp chính sách thuê xe và gợi ý mẫu xe phù hợp từ dữ liệu thực tế trong cơ sở dữ liệu, đảm bảo hệ thống đặt thuê vẫn hoạt động độc lập ngay cả khi mất kết nối Internet ra ngoài.

### 1.2. Bảng đề xuất chuẩn hóa cho 7 câu hỏi mở trong PRD (Mục 5 & Mục 19)
> **[Đề xuất chuẩn hóa – Chờ GVHD xác nhận]:** Các mục dưới đây là phương án thiết kế thống nhất xuyên suốt tài liệu kỹ thuật và mã nguồn dự kiến, cần báo cáo để **PGS.TS Nguyễn Văn Núi** xác nhận trong buổi duyệt thiết kế.

| STT | Vấn đề mở trong PRD (Mục 19) | Phương án đề xuất chuẩn hóa trong thiết kế | Lý do / Ý nghĩa thực tiễn |
| --- | --- | --- | --- |
| 1 | **Mức tiền cọc** | Cố định trên từng xe (`Vehicle.DepositAmount`, từ `1.000.000đ – 3.000.000đ`), gợi ý mặc định từ loại xe (`VehicleType.DefaultDeposit`) và lưu snapshot vào `RentalOrder.RequiredDeposit` khi đặt. | Thực tế cửa hàng định mức cọc theo giá trị tài sản xe; tách bạch rõ ràng với đơn giá thuê ngày. |
| 2 | **Luồng hủy & Chính sách phí hủy** | - **Đơn `Pending` (chưa giữ xe):** Khách tự bấm **Hủy đơn ngay lập tức** (đổi thẳng sang `Cancelled`, không qua `CancelRequest`).<br>- **Đơn `Confirmed` (đã giữ xe):** Khách gửi `CancelRequest` để Admin duyệt.<br>- **Phí hủy:** **Miễn phí hủy (0đ) cho mọi trường hợp trước khi giao xe** (vì không thu tiền trước online nên không treo công nợ ảo). Nếu khách hủy đơn `Confirmed` sát giờ (`< 24h`) hoặc không đến nhận (`No-show`), hệ thống tăng bộ đếm cảnh báo trên hồ sơ khách (`LateCancelOrNoShowCount`) để Admin lưu ý ở các lần đặt sau. | Triệt tiêu mâu thuẫn thu phí khi chưa cầm tiền của khách, đồng thời vẫn có công cụ quản trị khách hủy sát giờ / bùng đơn. |
| 3 | **Công thức Thực thu & Hạch toán Cọc** | - `DepositRefund` = **Số tiền cọc thực tế trả lại tay khách**.<br>- Khoản cấn trừ từ cọc sang tiền thuê/phí được ghi nhận bằng bút toán `RentalFee` / `Surcharge` với `PaymentMethod = DepositOffset`.<br>- `Cọc đang giữ hộ = Cọc đã thu − Cọc đã hoàn − Tổng khoản cấn trừ`.<br>- **`Thực thu = Tổng Tiền thuê đã thu + Tổng Phí phát sinh đã thu − Tổng Hoàn tiền doanh thu`**. | Nhất quán 100% giữa sổ quỹ tiền mặt tại quầy, số dư cọc giữ hộ và báo cáo doanh thu thực thu. |
| 4 | **Hiển thị biển số xe** | - **Công khai / Khách vãng lai / Đơn chưa duyệt:** Che 3 chữ số trước dấu chấm, giữ nguyên cấu trúc biển số (VD: `20B1-123.45` $\rightarrow$ `20B1-***.45`).<br>- **Admin** và **Khách sở hữu đơn** ở trạng thái `Confirmed`, `InProgress`, `Completed`: Hiển thị đầy đủ `20B1-123.45`. | Bảo vệ thông tin xe trên mạng công cộng nhưng vẫn giữ định dạng tự nhiên, dễ nhận diện khi nhận xe. |
| 5 | **Đóng đơn quá hạn (`Expired` / `No-show`), Gia hạn & Trả sớm** | Giữ đúng **6 trạng thái gốc của PRD (Mục 4.2)** kèm trường phân loại lý do đóng (`CancelSubType`):<br>- Đơn `Pending` trôi qua `PickupExpectedAt`: Tự động chuyển sang `Cancelled` (`ExpiredPending`).<br>- Đơn `Confirmed` quá `PickupExpectedAt + 2 giờ` khách chưa nhận: Hiện cảnh báo đỏ để Admin bấm **Hủy do không đến (No-show)**, giải phóng lịch xe ngay.<br>- **Gia hạn & Trả sớm:** Không làm tự động online; khách liên hệ trực tiếp cửa hàng để xử lý tại quầy. | Không để đơn treo khóa chết lịch xe vô thời hạn, đồng thời không phát sinh thêm trạng thái lệch khỏi đề cương gốc. |
| 6 | **Khung giờ nhận/trả & Chuẩn múi giờ** | - Toàn hệ thống dùng duy nhất giờ Việt Nam **`UTC+7`** (`VietnamTime.Now`).<br>- Khung giờ giao/nhận xe dự kiến: **`07:00 – 21:00`** hằng ngày.<br>- Tính ngày thuê bằng **số phút nguyên** `ceil(totalMinutes / 1440)` (tránh sai số dấu phẩy động). | Phù hợp giờ mở cửa thực tế của cửa hàng và chính xác tuyệt đối ở các ca biên tròn 24h / 48h. |
| 7 | **Mô hình LLM & Tài nguyên tĩnh** | - AI: Google Gemini API mặc định model **`gemini-3.5-flash-lite`** (cấu hình động trong `appsettings.json`, qua `ILlmClient`).<br>- Toàn bộ CSS/JS/Icons/Fonts lưu cục bộ trong `wwwroot/` (không gọi CDN ngoài). | Tránh model cũ bị giới hạn truy cập; đảm bảo khi ngắt Internet demo lỗi AI thì giao diện web vẫn nguyên vẹn 100%. |

---

## 2. Sơ đồ Quy trình Nghiệp vụ (Mermaid Swimlane / Flowcharts – PI 1.1)

Các sơ đồ dưới đây là lưu đồ Mermaid; sơ đồ phân vai dùng nhóm swimlane để mô tả trách nhiệm. Dự án chưa có mô hình/ký pháp BPMN 2.0 đầy đủ hoặc tệp nguồn `.bpmn`/`.bpmn2`. Nếu GVHD yêu cầu BPMN chuẩn cho hồ sơ học thuật, cần chuyển đổi và xác nhận riêng; mã tài liệu `DOC-01-BPMN-BR` được giữ để ổn định tham chiếu.

### 2.1. Quy trình 1: Đặt thuê xe, Kiểm tra AJAX và Xác nhận đơn chống trùng lịch
```mermaid
flowchart TD
    subgraph Customer["Khách hàng"]
        C1(["Bắt đầu"]) --> C2["Tra cứu xe & Lọc theo khoảng ngày giờ (07:00 - 21:00)"]
        C2 --> C3["Xem chi tiết xe (20B1-***.45) & Thanh lịch mini 14 ngày"]
        C3 --> C4{"Đã đăng nhập?"}
        C4 -- "Chưa" --> C5["Đăng nhập / Đăng ký (giữ returnUrl)"]
        C5 --> C6["Chọn giờ nhận - giờ trả trên màn hình Đặt thuê"]
        C4 -- "Rồi" --> C6
        C8_View["Xem Số ngày (tính theo phút nguyên), Tiền thuê dự kiến & Cọc"] --> C9["Bấm Gửi yêu cầu đặt thuê (Khóa nút chống bấm đúp)"]
    end

    subgraph System["Hệ thống MotoRent"]
        C6 --> S1{"AJAX & Server kiểm tra giờ hợp lệ, lịch xe & giới hạn <= 3 đơn Pending"}
        S1 -- "Vi phạm / Xe đã kín lịch" --> S2["Báo đỏ trực tiếp & Khóa nút gửi để khách chọn lại"]
        S2 --> C6
        S1 -- "Hợp lệ" --> S3["Tính RentalDays = ceil(totalMinutes / 1440) & Tiền dự kiến"]
        S3 --> C8_View
        C9 --> S4["Transaction + Khóa User + Kiểm tra lại trùng/giới hạn Pending + Lưu snapshot giá/cọc"]
        S4 --> S5["Hiển thị hướng dẫn nhận xe (CCCD + GPLX, Cọc tại quầy, Hotline)"]
    end

    subgraph Admin["Quản trị viên"]
        S5 --> A1["Xem chi tiết đơn Chờ xác nhận"]
        A1 --> A2{"Quyết định xử lý?"}
        A2 -- "Quá giờ nhận dự kiến" --> S_Exp["Tự động đóng sang Đã hủy (ExpiredPending)"]
        A2 -- "Từ chối" --> A3["Nhập lý do từ chối -> Chuyển Đã từ chối"]
        A2 -- "Xác nhận" --> A4["Bấm Xác nhận giữ xe"]
    end

    subgraph ConcurrencyGuard["Tầng Giao dịch CSDL (Chống trùng lịch đồng thời)"]
        A4 --> T1["BEGIN TRAN Serializable + Khóa RentalOrder + Kiểm tra còn hạn + UPDATE Vehicle.LastScheduleSyncAt"]
        T1 --> T2{"Có đơn Confirmed / InProgress trùng khoảng [Nhận, Trả)?"}
        T2 -- "Trùng lịch / Deadlock 1205 / Concurrency" --> T3["Rollback & Báo xung đột thân thiện kèm mã đơn giữ lịch"]
        T3 --> A1
        T2 -- "Không trùng" --> T4["Chuyển sang Đã xác nhận + Bật cờ thông báo cho Khách + Commit"]
        T4 --> EndConfirm(["Kết thúc (Xe đã khóa lịch)"])
    end
```

---

### 2.2. Quy trình 2: Hủy đơn (2 luồng tách bạch), Xử lý No-show, Giao – Trả & Quyết toán
```mermaid
flowchart TD
    StartP(["Đơn đang Chờ xác nhận (Pending)"]) --> P_Act{"Sự kiện trước khi duyệt?"}
    P_Act -- "Khách bấm Hủy đơn ngay" --> P_Self["Chuyển thẳng sang Đã hủy (CustomerSelfCancelled - 0đ)"]
    P_Act -- "Trôi qua Giờ nhận dự kiến" --> P_Exp["Hệ thống tự đóng sang Đã hủy (ExpiredPending)"]
    P_Act -- "Admin duyệt" --> StartC(["Đơn Đã xác nhận (Confirmed - Đang giữ xe)"])

    StartC --> C_Act{"Sự kiện trước/tại ngày nhận xe?"}
    C_Act -- "Khách gửi CancelRequest" --> H1["Admin xem xét yêu cầu hủy (Miễn phí 0đ)"]
    H1 --> H2{"Admin đồng ý hủy?"}
    H2 -- "Từ chối hủy" --> H3["Giữ nguyên Đã xác nhận + Phản hồi lý do"]
    H2 -- "Đồng ý hủy" --> H4["Nếu hủy < 24h: Tăng bộ đếm cảnh báo hủy sát giờ trên hồ sơ khách"]
    H4 --> H5["Chuyển sang Đã hủy (Giải phóng lịch xe ngay)"]

    C_Act -- "Quá giờ nhận > 2 giờ khách không đến" --> NS1["Admin bấm Hủy do không đến (No-show) + Tăng bộ đếm cảnh báo"]
    NS1 --> H5

    C_Act -- "Khách đến nhận xe đúng hẹn" --> G1["Đối chiếu CCCD + GPLX gốc tại quầy"]
    G1 --> G2["Lập Biên bản Giao xe + Ghi nhận Thu cọc (Deposit) -> Chuyển Đang thuê"]
    G2 --> R1["Khách mang xe trả tại quầy"]
    R1 --> R2["Nhập Giờ trả thực tế -> Tự tính gợi ý Phí trả trễ (sau 30p ân hạn)"]
    R2 --> R3["Nhập Phí hư hỏng/phụ kiện (nếu có) & Chọn có/không Cấn trừ vào cọc (DepositOffset)"]
    R3 --> R4["Bước Xem lại & Xác nhận trước khi chốt (Hiển thị rõ Số tiền hoàn lại / Thu thêm)"]
    R4 --> R5["Lưu Biên bản Trả + Ghi các bút toán Payment + Chuyển Hoàn tất (Giải phóng xe)"]
```

---

### 2.3. Quy trình 3: Tư vấn khách hàng qua Chatbot AI (Văn bản thuần & Chịu lỗi Offline)
```mermaid
flowchart TD
    U1(["Khách mở khung Chat (z-index: 1030) & Gửi câu hỏi"]) --> V1{"Kiểm tra <= 500 ký tự & Rate-limit"}
    V1 -- "Không hợp lệ" --> V2["Nhắc khách nhập câu hỏi ngắn gọn"]
    V1 -- "Hợp lệ" --> R1["Truy xuất PolicyFaq đang bật + Danh sách Xe đang Available từ SQL Server"]
    R1 --> P1["Dựng Prompt: System Prompt (bắt buộc trả văn bản thuần, cấm bịa, cấm đổi dữ liệu) + Ngữ cảnh + Câu hỏi"]
    P1 --> A1["Gọi Google Gemini API (gemini-3.5-flash-lite, Timeout = 10s)"]
    A1 --> A2{"API phản hồi thành công?"}
    A2 -- "Lỗi mạng / Timeout / Quota 429" --> F1["Ghi Log cảnh báo + Tìm nhanh FAQ khớp từ khóa trong CSDL nội bộ"]
    F1 --> F2["Hiển thị hộp Dự phòng thân thiện + Kết quả FAQ tĩnh (Luồng đặt xe vẫn chạy bình thường)"]
    A2 -- "Thành công" --> S1["Escape HTML chống XSS, giữ xuống dòng sạch sẽ & Hiển thị"]
    F2 --> Log["Lưu ChatLog"]
    S1 --> Log
```

---

## 3. Vòng đời Trạng thái Đơn thuê (6 Trạng thái Chuẩn PRD + Đóng Quá hạn)

### 3.1. Sơ đồ chuyển trạng thái đơn thuê (Nhất quán 100%)
```mermaid
stateDiagram-v2
    [*] --> Pending : Khách gửi yêu cầu đặt thuê (Chưa giữ xe)

    Pending --> Confirmed : Admin xác nhận (Kiểm tra không trùng lịch -> Khóa lịch xe)
    Pending --> Rejected : Admin từ chối (Kèm lý do)
    Pending --> Cancelled : Khách tự hủy ngay (0đ) | Admin hủy | Quá giờ nhận (ExpiredPending)

    Confirmed --> InProgress : Admin lập biên bản giao xe & thu cọc (Đang giữ xe)
    Confirmed --> Cancelled : Admin duyệt CancelRequest | Admin hủy chủ động | Khách không đến (NoShow)

    InProgress --> Completed : Admin nhận trả xe, xác nhận chốt quyết toán & hoàn cọc

    Rejected --> [*]
    Cancelled --> [*]
    Completed --> [*]
```

### 3.2. Bảng định nghĩa trạng thái & Quy tắc giữ xe
| Mã Enum | Tên hiển thị | Icon + Màu Badge | Giữ xe? | Chuyển tiếp hợp lệ | Ai thực hiện? |
| --- | --- | --- | :---: | --- | --- |
| `Pending` (0) | Chờ xác nhận | `bi-clock` • Vàng nền sáng chữ tối | **Không** | `Confirmed`, `Rejected`, `Cancelled` | Khách tự hủy ngay; Hệ thống tự đóng khi quá giờ; Admin duyệt/từ chối/hủy |
| `Confirmed` (1) | Đã xác nhận | `bi-check-circle` • Xanh dương | **CÓ** | `InProgress`, `Cancelled` | Admin (Giao xe, Duyệt `CancelRequest`, hoặc Hủy `NoShow`) |
| `InProgress` (2) | Đang thuê | `bi-bicycle` • Xanh lá | **CÓ** | `Completed` | Admin (khi hoàn tất biên bản nhận trả & chốt quyết toán) |
| `Completed` (3) | Hoàn tất | `bi-flag` • Xám trung tính | Giải phóng | *(Trạng thái cuối)* | — |
| `Rejected` (4) | Đã từ chối | `bi-x-circle` • Đỏ | Không | *(Trạng thái cuối)* | — |
| `Cancelled` (5) | Đã hủy | `bi-slash-circle` • Đỏ | Giải phóng | *(Trạng thái cuối)* | — |

### 3.3. Điều kiện ghi nhận giao/trả xe
- **Giao xe:** Đơn phải là `Confirmed`, chưa có biên bản `Pickup`, xe còn `Available`. Hệ thống khóa đơn rồi khóa bản ghi xe bằng `UPDLOCK, HOLDLOCK` trong transaction trước khi kiểm tra và lưu biên bản/tiền cọc. Xe `Maintenance` hoặc `Retired` bị từ chối giao.
- **Thời gian thực tế:** Giờ giao không được trước phút tạo đơn; giờ trả không được trước phút giao thực tế. Mốc so sánh bỏ phần giây để tương thích trường nhập `datetime-local` chính xác đến phút. Trả xe cần có `PickupActualAt` hoặc biên bản giao hợp lệ.
- **Nhận trả:** Đơn phải là `InProgress`, chưa có biên bản `Return`. Biên bản trả, các khoản thu/hoàn/cấn trừ cọc, trạng thái `Completed` và lịch sử được lưu trong cùng transaction; thao tác không hợp lệ không ghi một phần dữ liệu.

---

## 4. Hệ thống Quy tắc Nghiệp vụ Chuẩn hóa (`BR-01` → `BR-23`)

### 4.1. Thời gian thuê, Múi giờ và Tính giá (`BR-01` → `BR-05`)
- **BR-01 (Định danh & Lịch xe độc lập):** Mỗi xe có biển số duy nhất và lịch thuê riêng; không được tồn tại hai đơn cùng ở trạng thái `Confirmed` hoặc `InProgress` chồng khoảng thời gian trên một xe.
- **BR-02 (Tính số ngày thuê bằng số phút nguyên – Tránh sai số số thực):**
  - Mọi mốc thời gian trong hệ thống được chuẩn hóa theo múi giờ Việt Nam **`UTC+7`** (`SE Asia Standard Time`).
  - Mỗi ngày thuê = **1.440 phút (24 giờ)**; mọi số phút lẻ vượt quá bội số của 1.440 phút được làm tròn lên thành 1 ngày:
    $$\text{TotalMinutes} = \left\lceil (\text{ReturnAt} - \text{PickupAt}).\text{TotalMinutes} \right\rceil, \quad \text{RentalDays} = \max\left(1, \left\lceil \frac{\text{TotalMinutes}}{1440} \right\rceil\right)$$
  - Trong C#, cài đặt bằng phép chia số nguyên an toàn: `int days = Math.Max(1, (totalMinutes + 1439) / 1440);`.
  - *Ví dụ:* Đúng 48 giờ = `2.880 phút` $\rightarrow (2880 + 1439) / 1440 = 2\text{ ngày}$ (không bao giờ bị lệch thành `2.0000000001` ngày); 50 giờ = `3.000 phút` $\rightarrow 3\text{ ngày}$.
- **BR-03 (Tiền thuê dự kiến):** $\text{ExpectedRentalAmount} = \text{RentalDays} \times \text{UnitPriceSnapshot}$.
- **BR-04 (Snapshot đơn giá & mức cọc):** Lưu cứng `UnitPriceSnapshot` và `RequiredDeposit` ngay lúc tạo đơn; thay đổi giá/cọc của xe về sau không làm đổi số tiền của các đơn cũ.
- **BR-05 (Ràng buộc khung giờ nhận/trả):** `PickupExpectedAt >= VietnamTime.Now.AddMinutes(30)`; `ReturnExpectedAt >= PickupExpectedAt.AddHours(1)`; giờ trong ngày của cả hai mốc nằm trong khung mở cửa **`07:00 – 21:00`**.

### 4.2. Kiểm tra trùng lịch, Chống bấm đúp & Đồng thời (`BR-06` → `BR-09`, `BR-23`)
- **BR-06 (Giao khoảng nửa mở `[Start, End)`):** Hai khoảng $[A_{\text{start}}, A_{\text{end}})$ và $[B_{\text{start}}, B_{\text{end}})$ trùng nhau khi và chỉ khi $A_{\text{start}} < B_{\text{end}}$ **và** $A_{\text{end}} > B_{\text{start}}$. Đơn A trả `10:00` và Đơn B nhận `10:00` là **hợp lệ, không trùng**.
- **BR-07 (Đơn `Pending` chưa giữ xe):** Nhiều khách hàng khác nhau có thể gửi yêu cầu `Pending` cho cùng một xe trong khung giờ giao nhau (nếu chưa có đơn `Confirmed`/`InProgress` khóa lịch đó).
- **BR-08 (Tái kiểm tra khi xác nhận):** Bắt buộc kiểm tra lại xe đang `Available` và không trùng lịch với các đơn `Confirmed`/`InProgress` ngay trong Transaction khi Admin bấm Xác nhận.
- **BR-09 (Chống xác nhận đồng thời & Bắt lỗi Deadlock):** Trong transaction `Serializable`, khóa `RentalOrders(Id)` bằng `UPDLOCK, HOLDLOCK` và đọc lại trạng thái đơn; sau khi kiểm tra còn hạn, thực hiện `UPDATE Vehicles SET LastScheduleSyncAt = ... WHERE Id = ... AND Status = Available`. Lệnh cập nhật giữ khóa xe đến cuối transaction và làm tăng `Vehicle.RowVersion`, trước khi truy vấn lịch trùng. Tầng dịch vụ bắt `DbUpdateConcurrencyException`, SQL `1205` (Deadlock), `50001` (Trigger bảo vệ) và lỗi khóa duy nhất; rollback và trả thông báo xung đột.
- **BR-23 (Chống bấm đúp & Giới hạn đơn chờ mỗi khách):** Phía giao diện khóa nút ngay sau lần bấm đầu. Phía máy chủ mở transaction `ReadCommitted`, khóa `Users(Id)` bằng `UPDLOCK, HOLDLOCK` rồi mới kiểm tra và tạo đơn, để các yêu cầu cùng khách chạy tuần tự. Chặn 2 đơn `Pending` còn hạn trùng xe + giao thời gian và giới hạn tối đa **03 đơn `Pending` còn hạn** trên mỗi tài khoản. Snapshot giá, cọc và tiền thuê dùng cùng kết quả kiểm tra khả dụng tại bước tạo đơn.

### 4.3. Cọc, Cấn trừ, Thực thu, Hủy đơn & Quá hạn (`BR-10` → `BR-15`, `BR-21`, `BR-22`)
- **BR-10 (Thu chi trực tiếp tại quầy):** Không thanh toán trực tuyến; Admin kiểm đếm tiền mặt/chuyển khoản tại quầy và ghi vào sổ `Payments`.
- **BR-11 & BR-12 (Quy tắc nhất quán cho 5 chỉ tiêu tài chính & Cấn trừ cọc):**
  - `RentalFee`: Tiền thuê đã thu (tiền mặt, chuyển khoản, hoặc cấn trừ từ cọc `PaymentMethod = DepositOffset`).
  - `Surcharge`: Phí phát sinh đã thu (trả trễ, hư hỏng/mất phụ kiện, khác — thu trực tiếp hoặc `DepositOffset`).
  - `Deposit`: Tiền cọc khách nộp khi nhận xe.
  - `DepositRefund`: **Số tiền cọc thực tế cửa hàng chi trả lại cho khách** khi tất toán (không bao gồm phần đã cấn trừ!).
  - `Refund`: Khoản hoàn giảm doanh thu tiền thuê/phí (nếu cửa hàng giảm trừ sau khi đã thu).
  - **Công thức số dư Cọc đang giữ hộ:**
    $$\text{DepositHeld} = \sum \text{Deposit} - \sum \text{DepositRefund} - \sum_{\text{Method}=\text{DepositOffset}} (\text{RentalFee} + \text{Surcharge})$$
  - **Công thức Thực thu (`NetRevenue`):**
    $$\text{NetRevenue} = \sum \text{RentalFee} + \sum \text{Surcharge} - \sum \text{Refund}$$
  - **Thu/hoàn/cấn trừ đồng thời:** `AddPayment`, giao xe và quyết toán dùng chung khóa `RentalOrders(Id)` trong transaction trước khi đọc sổ tiền. Hai thao tác hoàn cọc, hoặc hoàn cọc đối đầu cấn trừ/quyết toán, phải tính trên số dư sau thao tác đã commit; không được chi cùng số dư hai lần.
  - **Sổ cọc bất nhất:** Chi tiết tài chính của đơn giữ nguyên số dư âm, hiển thị cảnh báo và từ chối hoàn/cấn trừ tiếp hoặc chốt quyết toán với `INVALID_DEPOSIT_BALANCE`. Preview trả HTTP `400`; giao diện khóa nút chốt khi preview lỗi hoặc đang cập nhật. Admin phải đối soát lịch sử trước khi tiếp tục. Luồng thêm bút toán riêng chỉ nhận số nguyên VND từ `1` đến `1.000.000.000` và giá trị enum hợp lệ.
  - **Tổng cọc trên báo cáo/dashboard:** Tính trên toàn bộ lịch sử, giữ nguyên giá trị âm và cảnh báo nếu tổng âm. Đây là tổng toàn cửa hàng; khi đối soát vẫn cần kiểm tra sổ từng đơn vì số dư dương của đơn khác có thể bù số âm trong tổng.
  - *Ví dụ chuẩn:* Khách đặt cọc `2.000.000đ`. Khi trả xe, tổng tiền thuê (`300.000đ`) + phí trả trễ/hư gương (`250.000đ`) = `550.000đ`. Admin bật công tắc **Cấn trừ vào tiền cọc** $\rightarrow$ Hệ thống ghi: `RentalFee = 300.000đ (DepositOffset)`, `Surcharge = 250.000đ (DepositOffset)`, và `DepositRefund = 1.450.000đ (Cash)` trả lại tay khách. Kết quả: `DepositHeld = 2.000k − 1.450k − 550k = 0đ`, **`NetRevenue = 550.000đ`**!
- **BR-13 & BR-14 (Phí trả trễ & Phí phát sinh):** Cho phép thời gian ân hạn **30 phút**; nếu `ReturnActualAt > ReturnExpectedAt.AddMinutes(30)`, số ngày trễ gợi ý tính theo số phút nguyên vượt mốc hẹn trả: `lateDays = (lateMinutes + 1439) / 1440`, `SuggestedLateFee = lateDays * UnitPriceSnapshot`. Admin có thể giữ nguyên hoặc điều chỉnh số tiền kèm lý do bắt buộc.
- **BR-15 (Quy tắc Hủy đơn 2 luồng tách bạch – Miễn phí hủy):**
  - Đơn `Pending`: Khách bấm **Hủy đơn ngay** $\rightarrow$ chuyển thẳng sang `Cancelled` (`CancelSubType = CustomerSelfCancelled`), miễn phí 0đ.
  - Đơn `Confirmed`: Khách gửi `CancelRequest` $\rightarrow$ Admin duyệt hủy (`Approved` $\rightarrow$ `Cancelled`, miễn phí 0đ, giải phóng lịch xe ngay; nếu thời điểm gửi yêu cầu cách `PickupExpectedAt` `< 24 giờ` thì cộng `+1` vào `User.LateCancelOrNoShowCount`). Đơn `InProgress` không hủy được.
- **BR-21 (Xử lý đơn quá hạn nhận xe – `ExpiredPending` & `NoShow`):**
  - Đơn `Pending` có `PickupExpectedAt < VietnamTime.Now`: Chuyển sang `Cancelled` (`CancelSubType = ExpiredPending`) khi gọi xử lý đơn hết hạn. Ngay trong `ConfirmOrderAsync`, hệ thống kiểm tra lại sau khi khóa đơn; nếu hết hạn thì lưu hủy, lịch sử và thông báo chưa đọc, commit rồi trả `ORDER_EXPIRED`. Vì vậy gọi trực tiếp lệnh xác nhận cũng không giữ xe cho đơn hết hạn.
  - Đơn `Confirmed` có `PickupExpectedAt.AddHours(2) < VietnamTime.Now` mà khách chưa nhận xe: Hiển thị cảnh báo quá hạn nổi bật để Admin bấm **Hủy do không đến nhận (`NoShow`)**, chuyển đơn sang `Cancelled`, giải phóng lịch xe ngay và cộng `+1` vào `User.LateCancelOrNoShowCount`.
- **BR-22 (Gia hạn thuê & Trả xe sớm):** Khách hàng có nhu cầu gia hạn thêm ngày hoặc trả xe sớm hơn dự kiến phải liên hệ trực tiếp hotline/quầy cửa hàng; hệ thống không tự động sửa ngày trên đơn đang chạy từ phía khách.

### 4.4. Quy tắc Phân quyền, Bảo mật & Chatbot (`BR-16` → `BR-20`)
- **BR-16 (Quyền sở hữu đơn):** Khách chỉ xem và thao tác được trên đơn có `UserId == CurrentUserId` (kiểm tra ở tầng Server, trả về `403` nếu vi phạm).
- **BR-17 (Mật khẩu & Khóa tạm):** Băm mật khẩu bằng `PasswordHasher<User>`; khóa tạm 15 phút sau 5 lần đăng nhập sai liên tiếp.
- **BR-18 (Giới hạn Chatbot):** Chatbot chỉ đọc `PolicyFaq` đang bật và xe `Available`; trả lời bằng văn bản thuần (không xuất Markdown thô), báo thiếu thông tin khi ngoài dữ liệu, và từ chối mọi yêu cầu xác nhận/hủy/sửa đơn.
- **BR-19 (Xóa mềm xe đã có đơn):** Tuyệt đối không xóa vật lý xe/loại xe đã có bản ghi trong `RentalOrders`; chỉ chuyển sang `Ngừng cho thuê` (`Retired`).
- **BR-20 (Che biển số giữ nguyên dấu chấm):** Che 3 ký tự số trước dấu chấm (VD: `20B1-123.45` $\rightarrow$ `20B1-***.45`) với khách vãng lai, danh sách tra cứu và đơn chưa được xác nhận; hiển thị đầy đủ với Admin và chủ đơn đã `Confirmed` / `InProgress` / `Completed`.
