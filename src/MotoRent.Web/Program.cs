using System.Globalization;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MotoRent.Web.Data;
using MotoRent.Web.Data.Seed;
using MotoRent.Web.Models.Options;
using MotoRent.Web.Services.Implementations;
using MotoRent.Web.Services.Interfaces;

var builder = WebApplication.CreateBuilder(args);

// 1. Options Configuration
builder.Services.Configure<RentalPolicyOptions>(builder.Configuration.GetSection(RentalPolicyOptions.SectionName));
builder.Services.Configure<GeminiOptions>(builder.Configuration.GetSection(GeminiOptions.SectionName));

// 2. Database Context (SQL Server; môi trường Testing tự cấu hình DbContext riêng trong WebApplicationFactory)
if (!builder.Environment.IsEnvironment("Testing"))
{
    var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
        ?? throw new InvalidOperationException("Chưa cấu hình chuỗi kết nối DefaultConnection.");

    builder.Services.AddDbContext<MotoRentDbContext>(options =>
        options.UseSqlServer(connectionString));
}

// 3. Application Business Services & Caching
builder.Services.AddMemoryCache();
builder.Services.AddScoped<RentalSupportService>();
if (!builder.Environment.IsEnvironment("Testing")) builder.Services.AddHostedService<RentalReminderWorker>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<IVehicleService, VehicleService>();
builder.Services.AddScoped<IPaymentService, PaymentService>();
builder.Services.AddScoped<IBookingService, BookingService>();
builder.Services.AddScoped<IReportService, ReportService>();
builder.Services.AddHttpClient<ILlmClient, GeminiLlmClient>((sp, client) =>
{
    var geminiOpts = sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<GeminiOptions>>().Value;
    client.Timeout = TimeSpan.FromSeconds(Math.Max(3, geminiOpts.TimeoutSeconds));
});
builder.Services.AddScoped<IChatbotService, ChatbotService>();

// 4. Cookie Authentication & Role-based Authorization (NFR-01, NFR-02)
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.Cookie.Name = "MotoRent.Auth";
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.LoginPath = "/Account/Login";
        options.AccessDeniedPath = "/Error/403";
        options.ExpireTimeSpan = TimeSpan.FromDays(7);
        options.SlidingExpiration = true;
    });

builder.Services.AddAuthorization();

// 5. MVC + Global Anti-CSRF for unsafe methods (POST/PUT/DELETE - NFR-03)
builder.Services.AddControllersWithViews(options =>
{
    options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());
});

var app = builder.Build();

// 6. Localization vi-VN (NFR-14)
var viCulture = new CultureInfo("vi-VN");
app.UseRequestLocalization(new RequestLocalizationOptions
{
    DefaultRequestCulture = new RequestCulture(viCulture),
    SupportedCultures = new[] { viCulture },
    SupportedUICultures = new[] { viCulture }
});

// 7. Error Handling Pipeline (NFR-06: Ẩn stack trace khi không ở chế độ Development)
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error/500");
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/Error/{0}");

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

// 8. Routing: Area Admin trước, Default sau
app.MapControllerRoute(
    name: "areas",
    pattern: "{area:exists}/{controller=Dashboard}/{action=Index}/{id?}");

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

// 9. Có thể khởi tạo bằng tài khoản triển khai rồi tắt migration trong IIS (chỉ cấp quyền đọc/ghi).
var initializeOnly = app.Configuration.GetValue<bool>("Database:InitializeOnly");
var initializeOnStartup = app.Configuration.GetValue("Database:InitializeOnStartup", true);
if (!app.Environment.IsEnvironment("Testing") && (initializeOnStartup || initializeOnly))
{
    await DbInitializer.InitializeAsync(app.Services);
}

if (initializeOnly)
{
    app.Logger.LogInformation("Database initialization completed; web server was not started.");
    return;
}

app.Run();

public partial class Program { }
