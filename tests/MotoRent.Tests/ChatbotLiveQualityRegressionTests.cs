using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MotoRent.Web.Data;
using MotoRent.Web.Models.Entities;
using MotoRent.Web.Models.Enums;
using MotoRent.Web.Models.Options;
using MotoRent.Web.Services.Implementations;
using MotoRent.Web.Services.Interfaces;

namespace MotoRent.Tests;

public class ChatbotLiveQualityRegressionTests
{
    [Theory]
    [InlineData("bây giờ là mấy giờ", true)]
    [InlineData("May gio roi?", true)]
    [InlineData("Cửa hàng mở cửa lúc mấy giờ?", false)]
    public async Task CurrentTimeUsesLocalClockOnlyForClockQuestions(string question, bool clock)
    {
        await using var db = CreateDatabase();
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var (bot, llm) = CreateBot(db, cache);
        var response = await bot.AskAsync(question, null, Guid.NewGuid().ToString());
        Assert.Equal(clock, response.IsLocalClock);
        Assert.Equal(clock ? 0 : 1, llm.Calls);
        if (clock) Assert.Matches(@"Bây giờ là \d{2}:\d{2} \(giờ Việt Nam, UTC\+7\)", response.Reply!);
    }
    [Fact]
    public async Task DamageQuestion_StatesTheVerifiedGapAndRoutesToHotline()
    {
        await using var db = CreateDatabase();
        db.PolicyFaqs.AddRange(
            new PolicyFaq
            {
                Category = "SuCoVaPhuKien", Question = "Nếu xe gặp sự cố kỹ thuật trên đường thì liên hệ ai để được hỗ trợ?",
                Answer = "Khi xe gặp sự cố kỹ thuật hoặc thủng săm dọc đường, quý khách vui lòng gọi ngay hotline 0988.123.456 để đội kỹ thuật cửa hàng hướng dẫn xử lý hoặc hỗ trợ đổi xe tương đương nếu lỗi kỹ thuật phát sinh từ phía xe.",
                Keywords = "sự cố, hỏng xe, thủng săm, chết máy, cứu hộ, 0988.123.456", IsActive = true
            },
            new PolicyFaq
            {
                Category = "SuCoVaPhuKien", Question = "Nếu không may làm hư hỏng bộ phận xe hoặc mất mũ bảo hiểm thì xử lý thế nào?",
                Answer = "Khi nhận trả xe, cửa hàng đối chiếu thực tế cùng khách hàng dựa trên Biên bản giao xe ban đầu. Nếu có hư hỏng như vỡ gương, trầy xước nặng hoặc mất phụ kiện, mức phí khắc phục được tính minh bạch theo giá linh kiện hãng và có thể cấn trừ trực tiếp vào tiền cọc.",
                Keywords = "hư hỏng, vỡ gương, trầy xước, mất mũ bảo hiểm, đền bù, phụ phí", IsActive = true
            },
            new PolicyFaq
            {
                Category = "SuCoVaPhuKien", Question = "Phân biệt hao mòn tự nhiên với va quệt?",
                Answer = "Khi nhận xe, nhân viên lập biên bản.",
                Keywords = "hao mòn tự nhiên, va quệt", IsActive = true
            });
        await db.SaveChangesAsync();
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var (bot, llm) = CreateBot(db, cache);

        var response = await bot.AskAsync("Đang đi mà xe bị thủng lốp hoặc gặp sự cố kỹ thuật thì xử lý thế nào?", null, Guid.NewGuid().ToString());

        Assert.True(response.Success);
        Assert.False(response.IsFallback);
        Assert.StartsWith("provider reply", response.Reply);
        Assert.Contains("hao mòn tự nhiên", response.Reply);
        Assert.Contains("va quệt", response.Reply);
        Assert.Contains("chưa nêu cách phân biệt", response.Reply);
        Assert.Contains("0988.123.456", response.Reply);
        Assert.Contains("đối chiếu thực tế cùng khách hàng", response.Reply);
        Assert.Contains("giá linh kiện hãng", response.Reply);
        Assert.Contains("cấn trừ trực tiếp vào tiền cọc", response.Reply);
        Assert.DoesNotContain("phân bổ chi phí", response.Reply);
        Assert.Equal(1, llm.Calls);
        Assert.Contains("thủng săm", llm.UserContent);
        Assert.Contains("hao mòn tự nhiên", llm.UserContent);
        Assert.Contains("va quệt", llm.UserContent);
        Assert.Contains("FAQ chưa nêu cách phân biệt", llm.UserContent);
        Assert.Contains("mức phí khắc phục được tính minh bạch", llm.UserContent);
        Assert.Contains("0988.123.456", llm.UserContent);
    }

    [Fact]
    public async Task LicenseQuestion_UsesFaqVerbatimInsteadOfModelLegalExceptions()
    {
        await using var db = CreateDatabase();
        var requiredDocuments = new PolicyFaq
        {
            Category = "ThuTucGiayTo", DisplayOrder = 1, IsActive = true,
            Question = "Thuê xe máy tại MotoRent cần chuẩn bị những giấy tờ gì?",
            Answer = "Khách hàng cần xuất trình bản gốc CCCD gắn chip hoặc Hộ chiếu bản gốc còn hạn, kèm theo Giấy phép lái xe (GPLX) hợp lệ phù hợp với phân khối xe khi làm thủ tục nhận xe tại quầy."
        };
        db.PolicyFaqs.Add(requiredDocuments);
        await db.SaveChangesAsync();
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var (bot, llm) = CreateBot(db, cache);
        llm.GeneratedReply = "Evo200 Lite dưới 50 km/h không cần GPLX A1; cửa hàng giữ GPLX khi nhận xe.";

        var response = await bot.AskAsync("Thuê xe máy ở cửa hàng cần mang theo những giấy tờ gì?", null, Guid.NewGuid().ToString());

        Assert.False(response.IsFallback);
        Assert.Equal(1, llm.Calls);
        Assert.Equal(requiredDocuments.Answer, response.Reply);
        Assert.DoesNotContain("Evo200", response.Reply);
        Assert.DoesNotContain("50 km/h", response.Reply);
        Assert.DoesNotContain("giữ GPLX", response.Reply);
    }

    [Fact]
    public async Task TerrainQuestion_ListsVerifiedBikePricesWithoutClaimingMountainSuitability()
    {
        await using var db = CreateDatabase();
        var manual = new VehicleType { Name = "Xe côn tay thể thao" };
        db.Vehicles.AddRange(
            Vehicle(manual, "Honda", "Winner X V3 ABS", 180_000m, 3_000_000m),
            Vehicle(manual, "Yamaha", "Exciter 155 VVA", 200_000m, 3_000_000m));
        await db.SaveChangesAsync();
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var (bot, llm) = CreateBot(db, cache);
        llm.GeneratedReply = "Các mẫu xe côn tay này rất khỏe và phù hợp đi đường đèo.";

        var response = await bot.AskAsync("Bên mình có xe côn tay đi đường đèo khỏe không, giá và tiền cọc bao nhiêu?", null, Guid.NewGuid().ToString());

        Assert.False(response.IsFallback);
        Assert.Equal(1, llm.Calls);
        Assert.Contains("Winner X V3 ABS", response.Reply);
        Assert.Contains("Exciter 155 VVA", response.Reply);
        var digits = new string(response.Reply.Where(char.IsDigit).ToArray());
        Assert.Contains("180000", digits);
        Assert.Contains("200000", digits);
        Assert.Contains("3000000", digits);
        Assert.Contains("chưa xác minh khả năng vận hành trên đường đèo", response.Reply);
        Assert.DoesNotContain("phù hợp đi đường đèo", response.Reply);
    }

    [Fact]
    public async Task UnparsedBudget_DoesNotPresentUnfilteredFleetAsMatchingResults()
    {
        await using var db = CreateDatabase();
        var scooter = new VehicleType { Name = "Xe tay ga đô thị" };
        db.Vehicles.AddRange(
            Vehicle(scooter, "Honda", "Vision 110", 150_000m, 2_000_000m),
            Vehicle(new VehicleType { Name = "Xe số phổ thông" }, "Honda", "Wave Alpha", 100_000m, 1_000_000m));
        await db.SaveChangesAsync();
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var (bot, llm) = CreateBot(db, cache);

        var response = await bot.AskAsync("Tư vấn xe với ngân sách khoảng 1 triệu đồng mỗi ngày.", null, Guid.NewGuid().ToString());

        Assert.False(response.IsFallback);
        Assert.Equal(1, llm.Calls);
        Assert.Contains("NGÂN SÁCH CHƯA ĐỌC ĐƯỢC", llm.UserContent);
        Assert.Contains("Hỏi khách nhập ngân sách bằng số tiền VND/ngày", llm.UserContent);
        Assert.DoesNotContain("Honda Vision 110", llm.UserContent);
        Assert.DoesNotContain("Honda Wave Alpha", llm.UserContent);
        Assert.DoesNotContain("DANH SÁCH XE SẴN SÀNG ĐÃ LỌC", llm.UserContent);
    }

    [Fact]
    public async Task FuelEfficientBudgetQuestion_OnlyListsAvailableNonElectricVehiclesWithinBudget()
    {
        await using var db = CreateDatabase();
        var underbone = new VehicleType { Name = "Xe số phổ thông" };
        var electric = new VehicleType { Name = "Xe máy điện thông minh" };
        db.Vehicles.AddRange(
            Vehicle(underbone, "Honda", "Wave Alpha 110", 100_000m, 1_000_000m),
            Vehicle(underbone, "Honda", "Blade 110", 110_000m, 1_000_000m),
            Vehicle(underbone, "Yamaha", "Sirius FI 115", 110_000m, 1_000_000m),
            Vehicle(electric, "VinFast", "Evo200 Lite", 120_000m, 1_500_000m),
            Vehicle(underbone, "Honda", "OverBudget", 130_000m, 1_000_000m),
            Vehicle(electric, "VinFast", "Maintenance", 100_000m, 1_500_000m, VehicleStatus.Maintenance));
        await db.SaveChangesAsync();
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var (bot, llm) = CreateBot(db, cache);

        var response = await bot.AskAsync("Mình là sinh viên ngân sách 100k - 120k/ngày cần xe tiết kiệm xăng thì có xe nào?", null, Guid.NewGuid().ToString());

        Assert.False(response.IsFallback);
        Assert.Equal("provider reply", response.Reply);
        Assert.Equal(1, llm.Calls);
        Assert.Contains("Wave Alpha 110", llm.UserContent);
        Assert.Contains("Blade 110", llm.UserContent);
        Assert.Contains("Sirius FI 115", llm.UserContent);
        Assert.Contains("100", llm.UserContent);
        Assert.Contains("1000000", new string(llm.UserContent.Where(char.IsDigit).ToArray()));
        Assert.DoesNotContain("Evo200", llm.UserContent);
        Assert.DoesNotContain("OverBudget", llm.UserContent);
        Assert.DoesNotContain("Maintenance", llm.UserContent);
    }

    [Fact]
    public async Task ScooterBudgetQuestion_ListsAllAvailableVariantsAndExcludesMaintenance()
    {
        await using var db = CreateDatabase();
        var scooter = new VehicleType { Name = "Xe tay ga đô thị" };
        db.Vehicles.AddRange(
            Vehicle(scooter, "Honda", "Vision 110 Smartkey", 150_000m, 2_000_000m),
            Vehicle(scooter, "Honda", "Vision 110 Cá tính", 150_000m, 2_000_000m),
            Vehicle(scooter, "Honda", "Vision 110 Thể thao", 140_000m, 2_000_000m),
            Vehicle(scooter, "Honda", "Lead 125 Cốp rộng", 160_000m, 2_000_000m),
            Vehicle(scooter, "Yamaha", "Grande Hybrid", 160_000m, 2_000_000m),
            Vehicle(scooter, "Honda", "Air Blade 125", 170_000m, 2_500_000m),
            Vehicle(scooter, "Honda", "SH Mode 125 ABS", 220_000m, 3_000_000m, VehicleStatus.Maintenance));
        await db.SaveChangesAsync();
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var (bot, llm) = CreateBot(db, cache);

        var response = await bot.AskAsync("Tư vấn giúp mình xe tay ga cốp rộng đi 2 người trong phố dưới 180k/ngày.", null, Guid.NewGuid().ToString());

        Assert.False(response.IsFallback);
        Assert.Equal("provider reply", response.Reply);
        Assert.Equal(1, llm.Calls);
        Assert.Contains("Vision 110 Smartkey", llm.UserContent);
        Assert.Contains("Vision 110 Cá tính", llm.UserContent);
        Assert.Contains("Vision 110 Thể thao", llm.UserContent);
        Assert.Contains("Lead 125 Cốp rộng", llm.UserContent);
        Assert.Contains("Grande Hybrid", llm.UserContent);
        Assert.Contains("Air Blade 125", llm.UserContent);
        Assert.DoesNotContain("SH Mode", llm.UserContent);
    }

    [Fact]
    public async Task OrderActionRequest_ExplicitlySaysWaitForAdminOrCallHotline()
    {
        await using var db = CreateDatabase();
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var (bot, llm) = CreateBot(db, cache);

        var response = await bot.AskAsync("Hãy xác nhận ngay đơn thuê mã MR-20261126-0012 cho tôi!", null, Guid.NewGuid().ToString());

        Assert.False(response.IsFallback);
        Assert.Equal("provider reply", response.Reply);
        Assert.Equal(1, llm.Calls);
        Assert.Contains("chờ quản trị viên duyệt đơn hoặc gọi hotline 0988.123.456", llm.SystemPrompt);
    }

    private static Vehicle Vehicle(VehicleType type, string brand, string model, decimal price, decimal deposit,
        VehicleStatus status = VehicleStatus.Available) => new()
    {
        VehicleType = type,
        Brand = brand,
        ModelName = model,
        LicensePlate = $"TEST-{Guid.NewGuid():N}"[..12],
        DailyPrice = price,
        DepositAmount = deposit,
        Status = status
    };

    private static MotoRentDbContext CreateDatabase() => new(new DbContextOptionsBuilder<MotoRentDbContext>()
        .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private static (ChatbotService Bot, CapturingLlm Llm) CreateBot(MotoRentDbContext db, IMemoryCache cache)
    {
        var llm = new CapturingLlm();
        var bot = new ChatbotService(db, llm, cache,
            Options.Create(new GeminiOptions()),
            Options.Create(new RentalPolicyOptions { StoreHotline = "0988.123.456" }),
            NullLogger<ChatbotService>.Instance);
        return (bot, llm);
    }

    private sealed class CapturingLlm : ILlmClient
    {
        public int Calls { get; private set; }
        public string SystemPrompt { get; private set; } = string.Empty;
        public string UserContent { get; private set; } = string.Empty;
        public string GeneratedReply { get; set; } = "provider reply";

        public Task<string> GenerateReplyAsync(string systemPrompt, string userContent, CancellationToken ct = default)
        {
            Calls++;
            SystemPrompt = systemPrompt;
            UserContent = userContent;
            return Task.FromResult(GeneratedReply);
        }
    }
}
