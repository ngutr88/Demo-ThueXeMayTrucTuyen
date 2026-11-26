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
}
