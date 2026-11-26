using MotoRent.Web.Models.Entities;
using MotoRent.Web.Models.Enums;
using MotoRent.Web.Services.Common;
using MotoRent.Web.ViewModels.Admin;
using MotoRent.Web.ViewModels.Booking;

namespace MotoRent.Web.Services.Interfaces;

public interface IBookingService
{
    // --- Kiểm tra lịch trống & Đặt thuê phía Khách hàng (UC03) ---
    Task<AvailabilityCheckResultVm> CheckAvailabilityAsync(int vehicleId, DateTime pickupAt, DateTime returnAt);

    Task<CreateBookingVm?> PrepareCreateBookingVmAsync(int vehicleId, int userId, DateTime? pickupAt, DateTime? returnAt);

    Task PopulateCreateBookingDisplayAsync(CreateBookingVm model, int userId);

    Task<ServiceResult<RentalOrder>> CreateOrderAsync(int userId, CreateBookingVm model);

    Task<MyOrderListVm> GetCustomerOrdersAsync(int userId, RentalOrderStatus? statusFilter);

    Task<ServiceResult<MyOrderDetailVm>> GetCustomerOrderDetailAsync(int orderId, int userId, bool bookingJustCreated = false);

    Task<ServiceResult> SelfCancelPendingAsync(int orderId, int userId);

    Task<ServiceResult> SubmitCancelRequestAsync(int orderId, int userId, string reason);

    // --- Tác vụ tự động đóng đơn quá hạn & Nghiệp vụ Quản trị viên (UC05) ---
    Task<int> ExpireOverduePendingOrdersAsync();

    Task<AdminOrderListResultVm> GetAdminOrdersAsync(AdminOrderFilterVm filter);

    Task<AdminOrderDetailVm?> GetAdminOrderDetailAsync(int orderId);

    Task<ServiceResult> ConfirmOrderAsync(int orderId, int adminId);

    Task<ServiceResult> RejectOrderAsync(int orderId, int adminId, string reason);

    Task<ServiceResult> ProcessCancelRequestAsync(int orderId, int adminId, bool approve, string? adminNote);

    Task<ServiceResult> AdminCancelOrderAsync(int orderId, int adminId, string reason);

    Task<ServiceResult> MarkNoShowAsync(int orderId, int adminId);

    Task<ServiceResult> RecordPickupAsync(int orderId, int adminId, HandoverPickupVm model);

    Task<ServiceResult> RecordReturnAndSettleAsync(int orderId, int adminId, HandoverReturnVm model);
}
