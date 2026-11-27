using Microsoft.EntityFrameworkCore;
using MotoRent.Web.Models.Entities;

namespace MotoRent.Web.Data;

public class MotoRentDbContext : DbContext
{
    public MotoRentDbContext(DbContextOptions<MotoRentDbContext> options) : base(options)
    {
    }

    public DbSet<User> Users => Set<User>();
    public DbSet<VehicleType> VehicleTypes => Set<VehicleType>();
    public DbSet<Vehicle> Vehicles => Set<Vehicle>();
    public DbSet<RentalOrder> RentalOrders => Set<RentalOrder>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<HandoverRecord> HandoverRecords => Set<HandoverRecord>();
    public DbSet<CancelRequest> CancelRequests => Set<CancelRequest>();
    public DbSet<OrderStatusHistory> OrderStatusHistories => Set<OrderStatusHistory>();
    public DbSet<PolicyFaq> PolicyFaqs => Set<PolicyFaq>();
    public DbSet<ChatLog> ChatLogs => Set<ChatLog>();

    public DbSet<RentalReminder> RentalReminders => Set<RentalReminder>();
    public DbSet<RentalExtensionRequest> RentalExtensionRequests => Set<RentalExtensionRequest>();
    public DbSet<SharedRentalLocation> SharedRentalLocations => Set<SharedRentalLocation>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.Entity<RentalExtensionRequest>().HasIndex(req => req.RentalOrderId).IsUnique().HasFilter("[State] = 0");

        // 1. Users
        modelBuilder.Entity<User>(entity =>
        {
            entity.ToTable("Users", tb =>
            {
                tb.HasCheckConstraint("CK_Users_LateCancelCount", "[LateCancelOrNoShowCount] >= 0");
            });

            entity.HasIndex(u => u.Email).IsUnique().HasDatabaseName("UQ_Users_Email");
            entity.HasIndex(u => u.PhoneNumber).IsUnique().HasDatabaseName("UQ_Users_PhoneNumber");
        });

        // 2. VehicleTypes
        modelBuilder.Entity<VehicleType>(entity =>
        {
            entity.ToTable("VehicleTypes", tb =>
            {
                tb.HasCheckConstraint("CK_VehicleTypes_DefaultDeposit", "[DefaultDeposit] >= 0");
            });

            entity.Property(vt => vt.DefaultDeposit).HasPrecision(18, 0);
            entity.HasIndex(vt => vt.Name).IsUnique().HasDatabaseName("UQ_VehicleTypes_Name");
        });

        // 3. Vehicles
        modelBuilder.Entity<Vehicle>(entity =>
        {
            entity.ToTable("Vehicles", tb =>
            {
                tb.HasCheckConstraint("CK_Vehicles_DailyPrice", "[DailyPrice] > 0");
                tb.HasCheckConstraint("CK_Vehicles_Deposit", "[DepositAmount] >= 0");
                tb.HasCheckConstraint("CK_Vehicles_Year", "[ManufactureYear] BETWEEN 2010 AND 2035");
            });

            entity.Property(v => v.DailyPrice).HasPrecision(18, 0);
            entity.Property(v => v.DepositAmount).HasPrecision(18, 0);
            entity.Property(v => v.RowVersion).IsRowVersion();

            entity.HasIndex(v => v.LicensePlate).IsUnique().HasDatabaseName("UQ_Vehicles_LicensePlate");
            entity.HasIndex(v => new { v.Status, v.VehicleTypeId, v.DailyPrice }).HasDatabaseName("IX_Vehicles_Filter");

            entity.HasOne(v => v.VehicleType)
                .WithMany(vt => vt.Vehicles)
                .HasForeignKey(v => v.VehicleTypeId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // 4. RentalOrders (Khai báo HasTrigger để EF Core tương thích OUTPUT clause với SQL Trigger chống trùng lịch)
        modelBuilder.Entity<RentalOrder>(entity =>
        {
            entity.ToTable("RentalOrders", tb =>
            {
                tb.HasTrigger("TRG_RentalOrders_PreventOverlap");
                tb.HasCheckConstraint("CK_RentalOrders_Dates", "[ReturnExpectedAt] > [PickupExpectedAt]");
                tb.HasCheckConstraint("CK_RentalOrders_RentalDays", "[RentalDays] >= 1");
                tb.HasCheckConstraint("CK_RentalOrders_UnitPrice", "[UnitPriceSnapshot] > 0");
                tb.HasCheckConstraint("CK_RentalOrders_ExpectedAmount", "[ExpectedRentalAmount] >= 0");
                tb.HasCheckConstraint("CK_RentalOrders_RequiredDeposit", "[RequiredDeposit] >= 0");
            });

            entity.Property(o => o.UnitPriceSnapshot).HasPrecision(18, 0);
            entity.Property(o => o.ExpectedRentalAmount).HasPrecision(18, 0);
            entity.Property(o => o.RequiredDeposit).HasPrecision(18, 0);
            entity.Property(o => o.RowVersion).IsRowVersion();

            entity.HasIndex(o => o.OrderCode).IsUnique().HasDatabaseName("UQ_RentalOrders_OrderCode");
            entity.HasIndex(o => new { o.VehicleId, o.Status, o.PickupExpectedAt, o.ReturnExpectedAt })
                .HasDatabaseName("IX_RentalOrders_ScheduleLookup");
            entity.HasIndex(o => new { o.UserId, o.Status, o.CreatedAt })
                .IsDescending(false, false, true)
                .HasDatabaseName("IX_RentalOrders_User_Status");
            entity.HasIndex(o => new { o.Status, o.PickupExpectedAt })
                .HasDatabaseName("IX_RentalOrders_ExpirationCheck");

            entity.HasOne(o => o.User)
                .WithMany(u => u.RentalOrders)
                .HasForeignKey(o => o.UserId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(o => o.Vehicle)
                .WithMany(v => v.RentalOrders)
                .HasForeignKey(o => o.VehicleId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // 5. Payments
        modelBuilder.Entity<Payment>(entity =>
        {
            entity.ToTable("Payments", tb =>
            {
                tb.HasCheckConstraint("CK_Payments_Amount", "[Amount] > 0");
            });

            entity.Property(p => p.Amount).HasPrecision(18, 0);

            entity.HasIndex(p => new { p.RentalOrderId, p.PaymentType, p.PaymentMethod })
                .IncludeProperties(p => p.Amount)
                .HasDatabaseName("IX_Payments_Order_Type_Method");

            entity.HasIndex(p => new { p.PaidAt, p.PaymentType })
                .IncludeProperties(p => p.Amount)
                .HasDatabaseName("IX_Payments_PaidAt_Type");

            entity.HasOne(p => p.RentalOrder)
                .WithMany(o => o.Payments)
                .HasForeignKey(p => p.RentalOrderId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(p => p.RecordedByAdmin)
                .WithMany(u => u.RecordedPayments)
                .HasForeignKey(p => p.RecordedByAdminId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // 6. HandoverRecords
        modelBuilder.Entity<HandoverRecord>(entity =>
        {
            entity.ToTable("HandoverRecords", tb =>
            {
                tb.HasCheckConstraint("CK_HandoverRecords_Odometer", "[OdometerKm] IS NULL OR [OdometerKm] >= 0");
            });

            entity.HasIndex(h => new { h.RentalOrderId, h.HandoverType })
                .IsUnique()
                .HasDatabaseName("UQ_Handover_Order_Type");

            entity.HasOne(h => h.RentalOrder)
                .WithMany(o => o.HandoverRecords)
                .HasForeignKey(h => h.RentalOrderId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(h => h.Admin)
                .WithMany(u => u.HandoverRecords)
                .HasForeignKey(h => h.AdminId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // 7. CancelRequests
        modelBuilder.Entity<CancelRequest>(entity =>
        {
            entity.ToTable("CancelRequests");

            entity.HasOne(c => c.RentalOrder)
                .WithMany(o => o.CancelRequests)
                .HasForeignKey(c => c.RentalOrderId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(c => c.ProcessedByAdmin)
                .WithMany(u => u.ProcessedCancelRequests)
                .HasForeignKey(c => c.ProcessedByAdminId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // 8. OrderStatusHistories
        modelBuilder.Entity<OrderStatusHistory>(entity =>
        {
            entity.ToTable("OrderStatusHistories");

            entity.HasOne(h => h.RentalOrder)
                .WithMany(o => o.StatusHistories)
                .HasForeignKey(h => h.RentalOrderId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(h => h.ChangedByUser)
                .WithMany(u => u.ChangedStatusHistories)
                .HasForeignKey(h => h.ChangedByUserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // 9. PolicyFaqs
        modelBuilder.Entity<PolicyFaq>(entity =>
        {
            entity.ToTable("PolicyFaqs");
            entity.HasIndex(f => new { f.IsActive, f.Category, f.DisplayOrder })
                .HasDatabaseName("IX_PolicyFaqs_Active_Category");
        });

        // 10. ChatLogs
        modelBuilder.Entity<ChatLog>(entity =>
        {
            entity.ToTable("ChatLogs");
            entity.HasOne(c => c.User)
                .WithMany(u => u.ChatLogs)
                .HasForeignKey(c => c.UserId)
                .OnDelete(DeleteBehavior.SetNull);
        });
    }
}
