using Microsoft.EntityFrameworkCore;
using MotoRent.Web.Data;
using MotoRent.Web.Models.Entities;

namespace MotoRent.Web.Services.Common;

/// <summary>
/// Mọi thao tác ghi tiền trên một đơn phải lấy khóa này trong cùng transaction,
/// trước khi đọc số dư. Pickup, ReturnAndSettle và AddPayment dùng chung khóa.
/// </summary>
public static class OrderMutationLock
{
    public static IQueryable<RentalOrder> Query(MotoRentDbContext db, int orderId)
    {
        if (!db.Database.IsRelational())
            return db.RentalOrders.Where(order => order.Id == orderId);

        if (!db.Database.IsSqlServer())
            throw new NotSupportedException("Khóa giao dịch đơn thuê yêu cầu SQL Server.");

        if (db.Database.CurrentTransaction is null)
            throw new InvalidOperationException("Phải mở transaction trước khi khóa đơn thuê.");

        return db.RentalOrders.FromSqlInterpolated(
            $"SELECT * FROM [RentalOrders] WITH (UPDLOCK, HOLDLOCK) WHERE [Id] = {orderId}");
    }
}
