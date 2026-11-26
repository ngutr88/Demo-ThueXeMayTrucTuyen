using System.Text.RegularExpressions;

namespace MotoRent.Web.Helpers;

/// <summary>
/// Quy tắc BR-20: Che một phần biển số xe trên giao diện công khai nhưng giữ nguyên dấu chấm định dạng.
/// Ví dụ: "20B1-123.45" -> "20B1-***.45"
/// </summary>
public static partial class LicensePlateMasker
{
    [GeneratedRegex(@"\d{3}(?=\.\d{2}$)")]
    private static partial Regex ModernPlateDigitsRegex();

    public static string Mask(string? licensePlate, bool canViewFull = false)
    {
        if (string.IsNullOrWhiteSpace(licensePlate))
        {
            return string.Empty;
        }

        var normalized = licensePlate.Trim();
        if (canViewFull)
        {
            return normalized;
        }

        if (ModernPlateDigitsRegex().IsMatch(normalized))
        {
            return ModernPlateDigitsRegex().Replace(normalized, "***");
        }

        // Fallback cho biển 4 số cũ (VD: 20F1-1234 -> 20F1-**34)
        if (normalized.Length > 4)
        {
            return string.Concat(normalized.AsSpan(0, normalized.Length - 4), "**", normalized.AsSpan(normalized.Length - 2));
        }

        return "***";
    }
}
