namespace MotoRent.Web.Helpers;

/// <summary>
/// Chuẩn hóa toàn bộ thời gian hệ thống theo múi giờ Việt Nam (UTC+7).
/// </summary>
public static class VietnamTime
{
    private static readonly TimeZoneInfo VnTimeZone = ResolveVietnamTimeZone();

    private static TimeZoneInfo ResolveVietnamTimeZone()
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById("SE Asia Standard Time");
        }
        catch (TimeZoneNotFoundException)
        {
            return TimeZoneInfo.FindSystemTimeZoneById("Asia/Ho_Chi_Minh");
        }
    }

    /// <summary>
    /// Thời điểm hiện tại theo giờ Việt Nam (UTC+7, Kind = Unspecified để lưu chuẩn vào SQL Server datetime2).
    /// </summary>
    public static DateTime Now =>
        DateTime.SpecifyKind(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, VnTimeZone), DateTimeKind.Unspecified);

    /// <summary>
    /// Ngày hiện tại theo giờ Việt Nam (00:00:00).
    /// </summary>
    public static DateTime Today => Now.Date;

    /// <summary>
    /// Kiểm tra một thời điểm có nằm trong khung giờ mở cửa giao/nhận xe (VD: 07:00 - 21:00) hay không.
    /// </summary>
    public static bool IsWithinStoreHours(DateTime dateTime, int openHour = 7, int closeHour = 21)
    {
        var time = dateTime.TimeOfDay;
        return time >= TimeSpan.FromHours(openHour) && time <= TimeSpan.FromHours(closeHour);
    }

    /// <summary>
    /// Định dạng số phút nguyên sang chuỗi tiếng Việt rõ ràng (VD: "2 ngày 8 giờ 25 phút", "16 giờ 25 phút", "40 phút").
    /// Trả về chuỗi rỗng nếu số phút âm; trả về "0 phút" nếu bằng 0.
    /// </summary>
    public static string FormatDuration(int totalMinutes)
    {
        if (totalMinutes < 0)
        {
            return string.Empty;
        }

        if (totalMinutes == 0)
        {
            return "0 phút";
        }

        int days = totalMinutes / 1440;
        int hours = (totalMinutes % 1440) / 60;
        int minutes = totalMinutes % 60;

        var parts = new List<string>(3);
        if (days > 0)
        {
            parts.Add($"{days} ngày");
        }

        if (hours > 0)
        {
            parts.Add($"{hours} giờ");
        }

        if (minutes > 0)
        {
            parts.Add($"{minutes} phút");
        }

        return string.Join(" ", parts);
    }
}
