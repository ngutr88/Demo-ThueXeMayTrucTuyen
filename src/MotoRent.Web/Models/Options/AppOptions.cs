namespace MotoRent.Web.Models.Options;

public class RentalPolicyOptions
{
    public const string SectionName = "RentalPolicy";

    public int OpenHour { get; set; } = 7;
    public int CloseHour { get; set; } = 21;
    public int MinAdvanceBookingMinutes { get; set; } = 30;
    public int MinRentalDurationMinutes { get; set; } = 60;
    public int LateReturnGraceMinutes { get; set; } = 30;
    public int NoShowGraceHours { get; set; } = 2;
    public int MaxPendingOrdersPerCustomer { get; set; } = 3;
    public int MaxFailedLoginAttempts { get; set; } = 5;
    public int LockoutMinutes { get; set; } = 15;
    public string StoreName { get; set; } = "MotoRent Thái Nguyên";
    public string StoreHotline { get; set; } = "0325463641";
    public string StoreEmail { get; set; } = "nongvannguyen20202023@gmail.com";
    public string StoreAddress { get; set; } = "Số 128 Đường Z115, P. Tân Thịnh, TP. Thái Nguyên";
}

public class GeminiOptions
{
    public const string SectionName = "Gemini";

    public string Model { get; set; } = "gemini-3.5-flash-lite";
    public string Endpoint { get; set; } = "https://generativelanguage.googleapis.com/v1beta/models";
    public int TimeoutSeconds { get; set; } = 10;
    public int MaxQuestionLength { get; set; } = 500;
    public int MaxRequestsPerMinute { get; set; } = 10;
    public string ApiKey { get; set; } = string.Empty;
}
