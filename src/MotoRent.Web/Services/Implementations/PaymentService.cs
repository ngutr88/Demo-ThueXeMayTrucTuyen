using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Options;
using MotoRent.Web.Data;
using MotoRent.Web.Helpers;
using MotoRent.Web.Models.Entities;
using MotoRent.Web.Models.Enums;
using MotoRent.Web.Models.Options;
using MotoRent.Web.Services.Common;
using MotoRent.Web.Services.Interfaces;
using MotoRent.Web.ViewModels.Admin;

namespace MotoRent.Web.Services.Implementations;

public class PaymentService : IPaymentService
{
    private readonly MotoRentDbContext _db;
    private readonly RentalPolicyOptions _policy;

    public PaymentService(MotoRentDbContext db, IOptions<RentalPolicyOptions> policyOptions)
    {
        _db = db;
        _policy = policyOptions.Value;
    }

    public async Task<OrderFinancialSummaryVm> GetOrderFinancialSummaryAsync(int orderId)
    {
        var payments = await _db.Payments
            .AsNoTracking()
            .Include(p => p.RecordedByAdmin)
            .Where(p => p.RentalOrderId == orderId)
            .OrderBy(p => p.PaidAt)
            .ThenBy(p => p.Id)
            .ToListAsync();

        decimal rentalFeeCollected = payments
            .Where(p => p.PaymentType == PaymentType.RentalFee)
            .Sum(p => p.Amount);

        decimal surchargeCollected = payments
            .Where(p => p.PaymentType == PaymentType.Surcharge)
            .Sum(p => p.Amount);

        decimal depositCollected = payments
            .Where(p => p.PaymentType == PaymentType.Deposit)
            .Sum(p => p.Amount);

        decimal depositRefunded = payments
            .Where(p => p.PaymentType == PaymentType.DepositRefund)
            .Sum(p => p.Amount);

        decimal revenueRefunded = payments
            .Where(p => p.PaymentType == PaymentType.Refund)
            .Sum(p => p.Amount);

        decimal depositOffsetAmount = payments
            .Where(p => p.PaymentMethod == PaymentMethod.DepositOffset
                     && (p.PaymentType == PaymentType.RentalFee || p.PaymentType == PaymentType.Surcharge))
            .Sum(p => p.Amount);

        // Giữ nguyên số dư âm để phát hiện sổ cọc bất nhất, không che lỗi bằng 0.
        decimal depositHeld = depositCollected - depositRefunded - depositOffsetAmount;
        decimal netRevenue = rentalFeeCollected + surchargeCollected - revenueRefunded;

        return new OrderFinancialSummaryVm
        {
            OrderId = orderId,
            RentalFeeCollected = rentalFeeCollected,
            SurchargeCollected = surchargeCollected,
            DepositCollected = depositCollected,
            DepositRefunded = depositRefunded,
            RevenueRefunded = revenueRefunded,
            DepositOffsetAmount = depositOffsetAmount,
            DepositHeld = depositHeld,
            NetRevenue = netRevenue,
            Payments = payments
        };
    }

    public async Task<SettlementPreviewVm> PreviewSettlementAsync(
        int orderId,
        DateTime returnActualAt,
        decimal damageOrOtherFee,
        bool useDepositOffset)
    {
        var order = await _db.RentalOrders
            .AsNoTracking()
            .FirstOrDefaultAsync(o => o.Id == orderId);

        int graceMinutes = _policy.LateReturnGraceMinutes;
        if (order is null)
        {
            return new SettlementPreviewVm
            {
                IsValid = false,
                ErrorCode = "NOT_FOUND",
                Message = "Không tìm thấy đơn thuê.",
                OrderId = 0,
                GraceMinutes = graceMinutes
            };
        }

        var summary = await GetOrderFinancialSummaryAsync(orderId);

        if (summary.DepositHeld < 0)
        {
            return new SettlementPreviewVm
            {
                IsValid = false,
                ErrorCode = "INVALID_DEPOSIT_BALANCE",
                Message = "Sổ tiền cọc có số dư âm. Vui lòng đối soát các giao dịch trước khi chốt quyết toán.",
                OrderId = order.Id,
                GraceMinutes = graceMinutes,
                DepositCollected = summary.DepositHeld,
                ProjectedDepositHeldAfterSettle = summary.DepositHeld
            };
        }

        int lateMinutes = returnActualAt > order.ReturnExpectedAt
            ? (int)Math.Ceiling((returnActualAt - order.ReturnExpectedAt).TotalMinutes)
            : 0;

        int lateDays = RentalPriceCalculator.CalculateLateDays(
            order.ReturnExpectedAt,
            returnActualAt,
            graceMinutes);

        decimal suggestedLateFee = RentalPriceCalculator.CalculateSuggestedLateFee(
            order.ReturnExpectedAt,
            returnActualAt,
            order.UnitPriceSnapshot,
            graceMinutes);

        decimal expectedRentalAmount = order.ExpectedRentalAmount;
        decimal alreadyPaidRental = summary.RentalFeeCollected;
        decimal depositHeldBalance = summary.DepositHeld;
        decimal safeExtraFee = Math.Max(0m, damageOrOtherFee);

        decimal remainingRental = Math.Max(0m, expectedRentalAmount - alreadyPaidRental);
        decimal totalPayableNow = remainingRental + suggestedLateFee + safeExtraFee;

        decimal depositOffsetAmount;
        decimal cashRefundToCustomer;
        decimal additionalCashFromCustomer;

        if (useDepositOffset)
        {
            depositOffsetAmount = Math.Min(depositHeldBalance, totalPayableNow);
            cashRefundToCustomer = Math.Max(0m, depositHeldBalance - depositOffsetAmount);
            additionalCashFromCustomer = Math.Max(0m, totalPayableNow - depositOffsetAmount);
        }
        else
        {
            depositOffsetAmount = 0m;
            cashRefundToCustomer = depositHeldBalance;
            additionalCashFromCustomer = totalPayableNow;
        }

        decimal projectedNetRevenue = summary.NetRevenue + totalPayableNow;

        return new SettlementPreviewVm
        {
            OrderId = order.Id,
            LateMinutes = lateMinutes,
            GraceMinutes = graceMinutes,
            LateDays = lateDays,
            SuggestedLateFee = suggestedLateFee,
            ExpectedRentalAmount = expectedRentalAmount,
            AlreadyPaidRental = alreadyPaidRental,
            DepositCollected = depositHeldBalance,
            TotalPayableNow = totalPayableNow,
            DepositOffsetAmount = depositOffsetAmount,
            CashRefundToCustomer = cashRefundToCustomer,
            AdditionalCashFromCustomer = additionalCashFromCustomer,
            ProjectedNetRevenue = projectedNetRevenue,
            ProjectedDepositHeldAfterSettle = 0m
        };
    }

    public async Task<ServiceResult> AddPaymentAsync(int orderId, int adminId, CreatePaymentVm model)
    {
        if (model.Amount <= 0 || model.Amount > 1_000_000_000m || decimal.Truncate(model.Amount) != model.Amount)
        {
            return ServiceResult.Fail("Số tiền giao dịch phải là số nguyên VND từ 1 đến 1.000.000.000 đồng.", "INVALID_AMOUNT");
        }

        if (!Enum.IsDefined(model.PaymentType) || !Enum.IsDefined(model.PaymentMethod)
            || (model.SurchargeCategory.HasValue && !Enum.IsDefined(model.SurchargeCategory.Value)))
        {
            return ServiceResult.Fail("Loại giao dịch hoặc phương thức thanh toán không hợp lệ.", "INVALID_PAYMENT_TYPE");
        }

        await using IDbContextTransaction? tx = _db.Database.IsRelational()
            ? await _db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted)
            : null;

        try
        {
            // Khóa đơn trước khi đọc Payments; khóa được giữ tới sau khi ghi/commit.
            var order = await OrderMutationLock.Query(_db, orderId).FirstOrDefaultAsync();
            if (order is null)
            {
                return ServiceResult.Fail("Không tìm thấy đơn thuê cần ghi nhận thanh toán.", "NOT_FOUND");
            }

            var summary = await GetOrderFinancialSummaryAsync(orderId);

            if (summary.DepositHeld < 0
                && (model.PaymentType == PaymentType.DepositRefund || model.PaymentMethod == PaymentMethod.DepositOffset))
            {
                return ServiceResult.Fail(
                    "Sổ tiền cọc đang có số dư âm. Vui lòng đối soát các giao dịch trước khi tiếp tục hoàn hoặc cấn trừ cọc.",
                    "INVALID_DEPOSIT_BALANCE");
            }

            if (model.PaymentMethod == PaymentMethod.DepositOffset)
            {
                if (model.PaymentType is not (PaymentType.RentalFee or PaymentType.Surcharge))
                {
                    return ServiceResult.Fail(
                        "Phương thức Cấn trừ tiền cọc chỉ áp dụng cho khoản Tiền thuê hoặc Phí phát sinh.",
                        "INVALID_OFFSET_TYPE");
                }

                if (model.Amount > summary.DepositHeld)
                {
                    return ServiceResult.Fail(
                        $"Số tiền cấn trừ vượt quá số dư cọc đang giữ hộ ({summary.DepositHeld:N0} đ).",
                        "INSUFFICIENT_DEPOSIT");
                }
            }

            if (model.PaymentType == PaymentType.DepositRefund)
            {
                if (model.PaymentMethod == PaymentMethod.DepositOffset)
                {
                    return ServiceResult.Fail(
                        "Hoàn trả tiền cọc phải thực hiện bằng Tiền mặt hoặc Chuyển khoản tại quầy.",
                        "INVALID_PAYMENT_METHOD");
                }

                if (model.Amount > summary.DepositHeld)
                {
                    return ServiceResult.Fail(
                        $"Số tiền hoàn cọc không được vượt quá số dư cọc đang giữ ({summary.DepositHeld:N0} đ).",
                        "INSUFFICIENT_DEPOSIT");
                }
            }

            SurchargeCategory? surchargeCategory = model.PaymentType == PaymentType.Surcharge
                ? (model.SurchargeCategory ?? SurchargeCategory.Other)
                : null;

            var payment = new Payment
            {
                RentalOrderId = orderId,
                PaymentType = model.PaymentType,
                SurchargeCategory = surchargeCategory,
                Amount = model.Amount,
                PaymentMethod = model.PaymentMethod,
                PaidAt = VietnamTime.Now,
                Note = string.IsNullOrWhiteSpace(model.Note)
                    ? null
                    : (model.Note.Trim().Length <= 500 ? model.Note.Trim() : model.Note.Trim()[..500]),
                RecordedByAdminId = adminId
            };

            _db.Payments.Add(payment);
            await _db.SaveChangesAsync();
            if (tx is not null)
                await tx.CommitAsync();

            return ServiceResult.Ok($"Đã ghi nhận bút toán {model.Amount:N0} đ vào sổ thanh toán của đơn {order.OrderCode}.");
        }
        catch (DbUpdateConcurrencyException)
        {
            await RollbackAsync(tx);
            _db.ChangeTracker.Clear();
            return PaymentConcurrencyConflict();
        }
        catch (SqlException ex) when (ex.Number == 1205)
        {
            await RollbackAsync(tx);
            _db.ChangeTracker.Clear();
            return PaymentConcurrencyConflict();
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 1205 })
        {
            await RollbackAsync(tx);
            _db.ChangeTracker.Clear();
            return PaymentConcurrencyConflict();
        }
    }

    private static ServiceResult PaymentConcurrencyConflict() => ServiceResult.Fail(
        "Đơn thuê vừa được xử lý ở phiên khác. Vui lòng tải lại sổ thanh toán và kiểm tra số dư trước khi thử lại.",
        "CONCURRENCY_CONFLICT");

    private static async Task RollbackAsync(IDbContextTransaction? tx)
    {
        if (tx is null) return;
        try { await tx.RollbackAsync(); }
        catch (InvalidOperationException) { /* SQL Server đã kết thúc giao dịch do deadlock. */ }
        catch (SqlException) { /* Giao dịch đã bị SQL Server rollback. */ }
    }
}
