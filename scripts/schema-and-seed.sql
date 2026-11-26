-- MotoRent schema deployment (idempotent). Select an empty target database in SSMS first.
-- This file contains schema, constraints, indexes and the overlap trigger only.
-- Start MotoRent.Web after applying it; DbInitializer adds the demo data idempotently
-- (1 admin, 30 customers, 4 vehicle types, 20 vehicles, 60 rental orders and 20 FAQs).
-- Regenerate schema with: dotnet ef migrations script --idempotent --project src/MotoRent.Web

IF OBJECT_ID(N'[__EFMigrationsHistory]') IS NULL
BEGIN
    CREATE TABLE [__EFMigrationsHistory] (
        [MigrationId] nvarchar(150) NOT NULL,
        [ProductVersion] nvarchar(32) NOT NULL,
        CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
    );
END;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126152516_InitialCreate'
)
BEGIN
    CREATE TABLE [PolicyFaqs] (
        [Id] int NOT NULL IDENTITY,
        [Category] nvarchar(80) NOT NULL,
        [Question] nvarchar(300) NOT NULL,
        [Answer] nvarchar(1500) NOT NULL,
        [Keywords] nvarchar(300) NULL,
        [DisplayOrder] int NOT NULL,
        [IsActive] bit NOT NULL,
        [UpdatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_PolicyFaqs] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126152516_InitialCreate'
)
BEGIN
    CREATE TABLE [Users] (
        [Id] int NOT NULL IDENTITY,
        [FullName] nvarchar(100) NOT NULL,
        [Email] nvarchar(150) NOT NULL,
        [PhoneNumber] nvarchar(20) NOT NULL,
        [Address] nvarchar(250) NULL,
        [DriverLicenseNo] nvarchar(30) NULL,
        [PasswordHash] nvarchar(500) NOT NULL,
        [Role] int NOT NULL,
        [IsActive] bit NOT NULL,
        [FailedLoginCount] int NOT NULL,
        [LockoutEnd] datetime2 NULL,
        [LateCancelOrNoShowCount] int NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_Users] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_Users_LateCancelCount] CHECK ([LateCancelOrNoShowCount] >= 0)
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126152516_InitialCreate'
)
BEGIN
    CREATE TABLE [VehicleTypes] (
        [Id] int NOT NULL IDENTITY,
        [Name] nvarchar(80) NOT NULL,
        [DefaultDeposit] decimal(18,0) NOT NULL,
        [Description] nvarchar(300) NULL,
        [IsActive] bit NOT NULL,
        CONSTRAINT [PK_VehicleTypes] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_VehicleTypes_DefaultDeposit] CHECK ([DefaultDeposit] >= 0)
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126152516_InitialCreate'
)
BEGIN
    CREATE TABLE [ChatLogs] (
        [Id] int NOT NULL IDENTITY,
        [UserId] int NULL,
        [SessionId] nvarchar(100) NOT NULL,
        [UserQuestion] nvarchar(500) NOT NULL,
        [BotAnswer] nvarchar(3000) NOT NULL,
        [Status] int NOT NULL,
        [LatencyMs] int NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_ChatLogs] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_ChatLogs_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [Users] ([Id]) ON DELETE SET NULL
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126152516_InitialCreate'
)
BEGIN
    CREATE TABLE [Vehicles] (
        [Id] int NOT NULL IDENTITY,
        [VehicleTypeId] int NOT NULL,
        [LicensePlate] nvarchar(20) NOT NULL,
        [Brand] nvarchar(50) NOT NULL,
        [ModelName] nvarchar(100) NOT NULL,
        [ManufactureYear] int NOT NULL,
        [Color] nvarchar(50) NOT NULL,
        [DailyPrice] decimal(18,0) NOT NULL,
        [DepositAmount] decimal(18,0) NOT NULL,
        [ImageUrl] nvarchar(300) NULL,
        [Description] nvarchar(1000) NULL,
        [Status] int NOT NULL,
        [LastScheduleSyncAt] datetime2 NULL,
        [CreatedAt] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_Vehicles] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_Vehicles_DailyPrice] CHECK ([DailyPrice] > 0),
        CONSTRAINT [CK_Vehicles_Deposit] CHECK ([DepositAmount] >= 0),
        CONSTRAINT [CK_Vehicles_Year] CHECK ([ManufactureYear] BETWEEN 2010 AND 2035),
        CONSTRAINT [FK_Vehicles_VehicleTypes_VehicleTypeId] FOREIGN KEY ([VehicleTypeId]) REFERENCES [VehicleTypes] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126152516_InitialCreate'
)
BEGIN
    CREATE TABLE [RentalOrders] (
        [Id] int NOT NULL IDENTITY,
        [OrderCode] nvarchar(30) NOT NULL,
        [UserId] int NOT NULL,
        [VehicleId] int NOT NULL,
        [PickupExpectedAt] datetime2 NOT NULL,
        [ReturnExpectedAt] datetime2 NOT NULL,
        [RentalDays] int NOT NULL,
        [UnitPriceSnapshot] decimal(18,0) NOT NULL,
        [ExpectedRentalAmount] decimal(18,0) NOT NULL,
        [RequiredDeposit] decimal(18,0) NOT NULL,
        [Status] int NOT NULL,
        [CancelSubType] int NOT NULL,
        [HasUnreadCustomerUpdate] bit NOT NULL,
        [CustomerNote] nvarchar(500) NULL,
        [RejectOrCancelReason] nvarchar(500) NULL,
        [PickupActualAt] datetime2 NULL,
        [ReturnActualAt] datetime2 NULL,
        [CreatedAt] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_RentalOrders] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_RentalOrders_Dates] CHECK ([ReturnExpectedAt] > [PickupExpectedAt]),
        CONSTRAINT [CK_RentalOrders_ExpectedAmount] CHECK ([ExpectedRentalAmount] >= 0),
        CONSTRAINT [CK_RentalOrders_RentalDays] CHECK ([RentalDays] >= 1),
        CONSTRAINT [CK_RentalOrders_RequiredDeposit] CHECK ([RequiredDeposit] >= 0),
        CONSTRAINT [CK_RentalOrders_UnitPrice] CHECK ([UnitPriceSnapshot] > 0),
        CONSTRAINT [FK_RentalOrders_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_RentalOrders_Vehicles_VehicleId] FOREIGN KEY ([VehicleId]) REFERENCES [Vehicles] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126152516_InitialCreate'
)
BEGIN
    CREATE TABLE [CancelRequests] (
        [Id] int NOT NULL IDENTITY,
        [RentalOrderId] int NOT NULL,
        [Reason] nvarchar(500) NOT NULL,
        [Status] int NOT NULL,
        [IsWithin24Hours] bit NOT NULL,
        [RequestedAt] datetime2 NOT NULL,
        [ProcessedAt] datetime2 NULL,
        [ProcessedByAdminId] int NULL,
        [AdminResponseNote] nvarchar(500) NULL,
        CONSTRAINT [PK_CancelRequests] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_CancelRequests_RentalOrders_RentalOrderId] FOREIGN KEY ([RentalOrderId]) REFERENCES [RentalOrders] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_CancelRequests_Users_ProcessedByAdminId] FOREIGN KEY ([ProcessedByAdminId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126152516_InitialCreate'
)
BEGIN
    CREATE TABLE [HandoverRecords] (
        [Id] int NOT NULL IDENTITY,
        [RentalOrderId] int NOT NULL,
        [HandoverType] int NOT NULL,
        [HandoverAt] datetime2 NOT NULL,
        [OdometerKm] int NULL,
        [FuelLevel] nvarchar(50) NULL,
        [VehicleCondition] nvarchar(500) NOT NULL,
        [Note] nvarchar(500) NULL,
        [AdminId] int NOT NULL,
        CONSTRAINT [PK_HandoverRecords] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_HandoverRecords_Odometer] CHECK ([OdometerKm] IS NULL OR [OdometerKm] >= 0),
        CONSTRAINT [FK_HandoverRecords_RentalOrders_RentalOrderId] FOREIGN KEY ([RentalOrderId]) REFERENCES [RentalOrders] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_HandoverRecords_Users_AdminId] FOREIGN KEY ([AdminId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126152516_InitialCreate'
)
BEGIN
    CREATE TABLE [OrderStatusHistories] (
        [Id] int NOT NULL IDENTITY,
        [RentalOrderId] int NOT NULL,
        [OldStatus] int NULL,
        [NewStatus] int NOT NULL,
        [ChangedByUserId] int NULL,
        [Note] nvarchar(500) NULL,
        [ChangedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_OrderStatusHistories] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_OrderStatusHistories_RentalOrders_RentalOrderId] FOREIGN KEY ([RentalOrderId]) REFERENCES [RentalOrders] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_OrderStatusHistories_Users_ChangedByUserId] FOREIGN KEY ([ChangedByUserId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126152516_InitialCreate'
)
BEGIN
    CREATE TABLE [Payments] (
        [Id] int NOT NULL IDENTITY,
        [RentalOrderId] int NOT NULL,
        [PaymentType] int NOT NULL,
        [SurchargeCategory] int NULL,
        [Amount] decimal(18,0) NOT NULL,
        [PaymentMethod] int NOT NULL,
        [PaidAt] datetime2 NOT NULL,
        [Note] nvarchar(500) NULL,
        [RecordedByAdminId] int NOT NULL,
        CONSTRAINT [PK_Payments] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_Payments_Amount] CHECK ([Amount] > 0),
        CONSTRAINT [FK_Payments_RentalOrders_RentalOrderId] FOREIGN KEY ([RentalOrderId]) REFERENCES [RentalOrders] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Payments_Users_RecordedByAdminId] FOREIGN KEY ([RecordedByAdminId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126152516_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_CancelRequests_ProcessedByAdminId] ON [CancelRequests] ([ProcessedByAdminId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126152516_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_CancelRequests_RentalOrderId] ON [CancelRequests] ([RentalOrderId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126152516_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_ChatLogs_UserId] ON [ChatLogs] ([UserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126152516_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_HandoverRecords_AdminId] ON [HandoverRecords] ([AdminId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126152516_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [UQ_Handover_Order_Type] ON [HandoverRecords] ([RentalOrderId], [HandoverType]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126152516_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_OrderStatusHistories_ChangedByUserId] ON [OrderStatusHistories] ([ChangedByUserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126152516_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_OrderStatusHistories_RentalOrderId] ON [OrderStatusHistories] ([RentalOrderId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126152516_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Payments_Order_Type_Method] ON [Payments] ([RentalOrderId], [PaymentType], [PaymentMethod]) INCLUDE ([Amount]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126152516_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Payments_PaidAt_Type] ON [Payments] ([PaidAt], [PaymentType]) INCLUDE ([Amount]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126152516_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Payments_RecordedByAdminId] ON [Payments] ([RecordedByAdminId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126152516_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_PolicyFaqs_Active_Category] ON [PolicyFaqs] ([IsActive], [Category], [DisplayOrder]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126152516_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_RentalOrders_ExpirationCheck] ON [RentalOrders] ([Status], [PickupExpectedAt]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126152516_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_RentalOrders_ScheduleLookup] ON [RentalOrders] ([VehicleId], [Status], [PickupExpectedAt], [ReturnExpectedAt]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126152516_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_RentalOrders_User_Status] ON [RentalOrders] ([UserId], [Status], [CreatedAt] DESC);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126152516_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [UQ_RentalOrders_OrderCode] ON [RentalOrders] ([OrderCode]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126152516_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [UQ_Users_Email] ON [Users] ([Email]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126152516_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [UQ_Users_PhoneNumber] ON [Users] ([PhoneNumber]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126152516_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Vehicles_Filter] ON [Vehicles] ([Status], [VehicleTypeId], [DailyPrice]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126152516_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Vehicles_VehicleTypeId] ON [Vehicles] ([VehicleTypeId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126152516_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [UQ_Vehicles_LicensePlate] ON [Vehicles] ([LicensePlate]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126152516_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [UQ_VehicleTypes_Name] ON [VehicleTypes] ([Name]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126152516_InitialCreate'
)
BEGIN

    EXEC(N'
    CREATE OR ALTER TRIGGER [dbo].[TRG_RentalOrders_PreventOverlap]
    ON [dbo].[RentalOrders]
    AFTER INSERT, UPDATE
    AS
    BEGIN
        SET NOCOUNT ON;

        IF EXISTS (
            SELECT 1
            FROM [inserted] i
            INNER JOIN [dbo].[RentalOrders] existing
                ON existing.[VehicleId] = i.[VehicleId]
                AND existing.[Id] <> i.[Id]
            WHERE i.[Status] IN (1, 2)
              AND existing.[Status] IN (1, 2)
              AND i.[PickupExpectedAt] < existing.[ReturnExpectedAt]
              AND i.[ReturnExpectedAt] > existing.[PickupExpectedAt]
        )
        BEGIN
            THROW 50001, N''Xung đột lịch thuê xe: Đã có đơn Đã xác nhận hoặc Đang thuê trùng khoảng thời gian trên xe này.'', 1;
        END
    END;
    ');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126152516_InitialCreate'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261126152516_InitialCreate', N'10.0.15');
END;

COMMIT;
GO

