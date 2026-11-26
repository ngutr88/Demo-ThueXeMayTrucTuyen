using System.ComponentModel.DataAnnotations;

namespace MotoRent.Web.Models.Enums;

public enum UserRole
{
    [Display(Name = "Khách hàng")]
    Customer = 0,

    [Display(Name = "Quản trị viên")]
    Admin = 1
}

public enum VehicleStatus
{
    [Display(Name = "Sẵn sàng")]
    Available = 0,

    [Display(Name = "Đang bảo trì")]
    Maintenance = 1,

    [Display(Name = "Ngừng cho thuê")]
    Retired = 2
}

public enum RentalOrderStatus
{
    [Display(Name = "Chờ xác nhận")]
    Pending = 0,

    [Display(Name = "Đã xác nhận")]
    Confirmed = 1,

    [Display(Name = "Đang thuê")]
    InProgress = 2,

    [Display(Name = "Hoàn tất")]
    Completed = 3,

    [Display(Name = "Đã từ chối")]
    Rejected = 4,

    [Display(Name = "Đã hủy")]
    Cancelled = 5
}

public enum CancelSubType
{
    [Display(Name = "Không")]
    None = 0,

    [Display(Name = "Khách tự hủy đơn chờ")]
    CustomerSelfCancelled = 1,

    [Display(Name = "Duyệt yêu cầu hủy của khách")]
    ApprovedCancelRequest = 2,

    [Display(Name = "Cửa hàng chủ động hủy")]
    AdminCancelled = 3,

    [Display(Name = "Tự đóng do quá giờ nhận dự kiến")]
    ExpiredPending = 4,

    [Display(Name = "Khách không đến nhận xe (No-show)")]
    NoShow = 5
}

public enum PaymentType
{
    [Display(Name = "Thu tiền thuê")]
    RentalFee = 0,

    [Display(Name = "Thu tiền cọc giữ hộ")]
    Deposit = 1,

    [Display(Name = "Thu phí phát sinh")]
    Surcharge = 2,

    [Display(Name = "Hoàn trả tiền cọc")]
    DepositRefund = 3,

    [Display(Name = "Hoàn trả doanh thu")]
    Refund = 4
}

public enum SurchargeCategory
{
    [Display(Name = "Phí trả xe trễ hạn")]
    LateFee = 0,

    [Display(Name = "Hư hỏng / Mất phụ kiện")]
    DamageOrLoss = 1,

    [Display(Name = "Phụ phí khác")]
    Other = 2
}

public enum PaymentMethod
{
    [Display(Name = "Tiền mặt tại quầy")]
    Cash = 0,

    [Display(Name = "Chuyển khoản tại quầy")]
    BankTransfer = 1,

    [Display(Name = "Cấn trừ từ tiền cọc")]
    DepositOffset = 2
}

public enum HandoverType
{
    [Display(Name = "Giao xe")]
    Pickup = 0,

    [Display(Name = "Nhận trả xe")]
    Return = 1
}

public enum CancelRequestStatus
{
    [Display(Name = "Chờ xử lý")]
    Pending = 0,

    [Display(Name = "Đồng ý hủy")]
    Approved = 1,

    [Display(Name = "Từ chối hủy")]
    Rejected = 2
}

public enum ChatLogStatus
{
    [Display(Name = "Thành công")]
    Success = 0,

    [Display(Name = "Chế độ dự phòng (Lỗi AI)")]
    FallbackError = 1,

    [Display(Name = "Giới hạn tần suất")]
    RateLimited = 2
}
