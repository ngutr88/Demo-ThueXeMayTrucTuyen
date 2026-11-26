using MotoRent.Web.Services.Common;
using MotoRent.Web.ViewModels.Admin;

namespace MotoRent.Web.Services.Interfaces;

public interface IPaymentService
{
    Task<OrderFinancialSummaryVm> GetOrderFinancialSummaryAsync(int orderId);

    Task<SettlementPreviewVm> PreviewSettlementAsync(
        int orderId,
        DateTime returnActualAt,
        decimal damageOrOtherFee,
        bool useDepositOffset);

    Task<ServiceResult> AddPaymentAsync(int orderId, int adminId, CreatePaymentVm model);
}
