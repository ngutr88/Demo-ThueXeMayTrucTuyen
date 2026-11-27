using Microsoft.EntityFrameworkCore;
using MotoRent.Web.Data;
using MotoRent.Web.Helpers;
using MotoRent.Web.Models.Entities;
using MotoRent.Web.Models.Enums;
using MotoRent.Web.Services.Common;

namespace MotoRent.Web.Services.Implementations;

public class RentalSupportService(MotoRentDbContext db)
{
    public async Task<string?> Change(int id, int? owner, Func<RentalOrder, Task<string?>> apply)
    {
        await using var tx = db.Database.IsRelational() ? await db.Database.BeginTransactionAsync() : null;
        var order = await OrderMutationLock.Query(db, id).SingleOrDefaultAsync();
        if (order == null || (owner.HasValue && order.UserId != owner)) return "Không tìm thấy đơn thuê.";
        if (order.Status != RentalOrderStatus.InProgress) return "Đơn không còn đang thuê.";
        var error = await apply(order);
        if (error != null) return error;
        await db.SaveChangesAsync();
        if (tx != null) await tx.CommitAsync();
        return null;
    }

    public static bool ValidDue(RentalOrder order, DateTime due) => due > order.ReturnExpectedAt && due > VietnamTime.Now && due < order.PickupExpectedAt.AddYears(1) && VietnamTime.IsWithinStoreHours(due);
    public static decimal Extra(RentalOrder order, DateTime due) => RentalPriceCalculator.CalculateExpectedRentalAmount(order.PickupExpectedAt, due, order.UnitPriceSnapshot) - order.ExpectedRentalAmount;

    public Task<string?> Request(int id, int owner, DateTime due) => Change(id, owner, async order => {
        if (!ValidDue(order, due)) return "Giờ mới phải sau hạn cũ và hiện tại, trong giờ mở cửa 07:00–21:00 và trong vòng một năm kể từ ngày nhận.";
        if (await db.RentalExtensionRequests.AnyAsync(req => req.RentalOrderId == id && req.State == ExtensionState.Pending)) return "Đã có yêu cầu chờ duyệt.";
        db.RentalExtensionRequests.Add(new() { RentalOrderId = id, OriginalDue = order.ReturnExpectedAt, ProposedDue = due, RequestedAt = VietnamTime.Now });
        return null;
    });

    public Task<string?> Review(int id, int requestId, int admin, bool approve) => Change(id, null, async order => {
        var req = await db.RentalExtensionRequests.SingleOrDefaultAsync(item => item.Id == requestId && item.RentalOrderId == id && item.State == ExtensionState.Pending);
        if (req == null) return "Yêu cầu không còn chờ duyệt.";
        if (approve) {
            if (order.ReturnExpectedAt != req.OriginalDue || !ValidDue(order, req.ProposedDue)) return "Giờ đề nghị không còn hợp lệ.";
            if (db.Database.IsSqlServer()) await db.Vehicles.FromSqlInterpolated($"SELECT * FROM Vehicles WITH (UPDLOCK,HOLDLOCK) WHERE Id={order.VehicleId}").AsNoTracking().SingleAsync();
            if (await db.RentalOrders.AnyAsync(other => other.Id != id && other.VehicleId == order.VehicleId && (other.Status == RentalOrderStatus.Confirmed || other.Status == RentalOrderStatus.InProgress) && other.PickupExpectedAt < req.ProposedDue && other.ReturnExpectedAt > order.PickupExpectedAt)) return "Không thể duyệt: xe đã có lịch thuê trong khoảng đề nghị.";
            order.ReturnExpectedAt = req.ProposedDue;
            order.RentalDays = RentalPriceCalculator.CalculateRentalDays(order.PickupExpectedAt, req.ProposedDue);
            order.ExpectedRentalAmount = order.RentalDays * order.UnitPriceSnapshot;
        }
        order.HasUnreadCustomerUpdate = true;
        req.State = approve ? ExtensionState.Approved : ExtensionState.Declined;
        req.ReviewerId = admin;
        req.ReviewedAt = VietnamTime.Now;
        return null;
    });

    public async Task NotifyDue(CancellationToken token = default)
    {
        var now = VietnamTime.Now;
        var until = now.AddHours(1);
        var ids = await db.RentalOrders.Where(order => order.Status == RentalOrderStatus.InProgress && order.ReturnExpectedAt > now && order.ReturnExpectedAt <= until && !db.RentalReminders.Any(r => r.RentalOrderId == order.Id && r.DueAt == order.ReturnExpectedAt)).Select(order => order.Id).ToListAsync(token);
        foreach (var id in ids) {
            token.ThrowIfCancellationRequested();
            await Change(id, null, async order => {
                if (order.ReturnExpectedAt <= VietnamTime.Now || order.ReturnExpectedAt > until || await db.RentalReminders.AnyAsync(r => r.RentalOrderId == id && r.DueAt == order.ReturnExpectedAt)) return null;
                db.RentalReminders.Add(new() { RentalOrderId = id, DueAt = order.ReturnExpectedAt });
                order.HasUnreadCustomerUpdate = true;
                return null;
            });
        }
    }
}

public class RentalReminderWorker(IServiceScopeFactory scopes, ILogger<RentalReminderWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1));
        do {
            try {
                using var scope = scopes.CreateScope();
                await scope.ServiceProvider.GetRequiredService<RentalSupportService>().NotifyDue(stoppingToken);
            } catch (Exception ex) when (!stoppingToken.IsCancellationRequested) { logger.LogError(ex, "Không thể kiểm tra nhắc trả xe."); }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
