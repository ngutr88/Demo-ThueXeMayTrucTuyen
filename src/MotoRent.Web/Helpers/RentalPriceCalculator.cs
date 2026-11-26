namespace MotoRent.Web.Helpers;

/// <summary>
/// Các công thức toán học cốt lõi về thời gian thuê, tính giá và kiểm tra giao khoảng (BR-02, BR-03, BR-06, BR-13).
/// </summary>
public static class RentalPriceCalculator
{
    private const int MinutesPerDay = 1440;

    /// <summary>
    /// Tổng số phút thuê làm tròn lên số phút nguyên gần nhất.
    /// </summary>
    public static int CalculateTotalMinutes(DateTime pickupAt, DateTime returnAt)
    {
        if (returnAt <= pickupAt)
        {
            throw new ArgumentException("Thời điểm trả xe phải lớn hơn thời điểm nhận xe.");
        }

        return (int)Math.Ceiling((returnAt - pickupAt).TotalMinutes);
    }

    /// <summary>
    /// BR-02: Tính số ngày thuê theo chu kỳ 24 giờ (1.440 phút) bằng số phút nguyên để tránh sai số dấu phẩy động.
    /// Mọi số phút lẻ vượt bội số 1.440 phút được làm tròn lên thành 1 ngày; tối thiểu 1 ngày.
    /// </summary>
    public static int CalculateRentalDays(DateTime pickupAt, DateTime returnAt)
    {
        int totalMinutes = CalculateTotalMinutes(pickupAt, returnAt);
        return Math.Max(1, (totalMinutes + MinutesPerDay - 1) / MinutesPerDay);
    }

    /// <summary>
    /// BR-03: Tính tiền thuê dự kiến = Số ngày x Đơn giá ngày.
    /// </summary>
    public static decimal CalculateExpectedRentalAmount(DateTime pickupAt, DateTime returnAt, decimal dailyPrice)
    {
        if (dailyPrice < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(dailyPrice), "Đơn giá thuê không được âm.");
        }

        int days = CalculateRentalDays(pickupAt, returnAt);
        return days * dailyPrice;
    }

    /// <summary>
    /// BR-06: Kiểm tra giao cắt hai khoảng thời gian nửa mở [aStart, aEnd) và [bStart, bEnd).
    /// Biên chạm nhau (aEnd == bStart hoặc bEnd == aStart) KHÔNG coi là trùng lịch.
    /// </summary>
    public static bool IsOverlapping(DateTime aStart, DateTime aEnd, DateTime bStart, DateTime bEnd)
    {
        return aStart < bEnd && aEnd > bStart;
    }

    /// <summary>
    /// BR-13: Tính số ngày trả trễ (sau thời gian ân hạn mặc định 30 phút).
    /// </summary>
    public static int CalculateLateDays(DateTime expectedReturnAt, DateTime actualReturnAt, int graceMinutes = 30)
    {
        if (actualReturnAt <= expectedReturnAt.AddMinutes(graceMinutes))
        {
            return 0;
        }

        int lateMinutes = (int)Math.Ceiling((actualReturnAt - expectedReturnAt).TotalMinutes);
        return Math.Max(1, (lateMinutes + MinutesPerDay - 1) / MinutesPerDay);
    }

    /// <summary>
    /// BR-13: Tính số tiền gợi ý phí trả trễ dựa trên đơn giá snapshot của đơn thuê.
    /// </summary>
    public static decimal CalculateSuggestedLateFee(
        DateTime expectedReturnAt,
        DateTime actualReturnAt,
        decimal unitPriceSnapshot,
        int graceMinutes = 30)
    {
        int lateDays = CalculateLateDays(expectedReturnAt, actualReturnAt, graceMinutes);
        return lateDays * unitPriceSnapshot;
    }
}
