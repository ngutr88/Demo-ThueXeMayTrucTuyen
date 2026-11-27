using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using MotoRent.Web.Models.Entities;

namespace MotoRent.Web.ViewModels.Chat;

public class ChatAskRequestVm
{
    public string Question { get; set; } = string.Empty;
}

public class MatchedFaqItemVm
{
    public string Category { get; set; } = string.Empty;
    public string CategoryLabel { get; set; } = string.Empty;
    public string Question { get; set; } = string.Empty;
    public string Answer { get; set; } = string.Empty;
}

public class ChatAskResponseVm
{
    public bool Success { get; set; }
    public bool IsLocalClock { get; set; }
    public bool IsFallback { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ErrorCode { get; set; }

    public string Reply { get; set; } = string.Empty;

    public int LatencyMs { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<MatchedFaqItemVm>? MatchedFaqs { get; set; }
}

public sealed record PolicyFaqCategoryInfo(
    string Code,
    string Label,
    string BadgeCss,
    string IconCss);

public static class PolicyFaqCategories
{
    public const string ThuTucGiayTo = "ThuTucGiayTo";
    public const string TienCoc = "TienCoc";
    public const string TinhGiaVaGio = "TinhGiaVaGio";
    public const string HuyDonVaQuaHan = "HuyDonVaQuaHan";
    public const string SuCoVaPhuKien = "SuCoVaPhuKien";

    public static IReadOnlyList<PolicyFaqCategoryInfo> All { get; } = new List<PolicyFaqCategoryInfo>
    {
        new(ThuTucGiayTo, "Thủ tục & Giấy tờ", "mr-badge-confirmed", "bi-person-vcard"),
        new(TienCoc, "Tiền đặt cọc & Thanh toán", "mr-badge-pending", "bi-cash-coin"),
        new(TinhGiaVaGio, "Tính giá & Giờ mở cửa", "mr-badge-inprogress", "bi-clock-history"),
        new(HuyDonVaQuaHan, "Hủy đơn & Quá hạn", "mr-badge-danger", "bi-calendar-x"),
        new(SuCoVaPhuKien, "Sự cố & Phụ kiện", "mr-badge-completed", "bi-shield-check")
    };

    public static bool IsValid(string? code) =>
        !string.IsNullOrWhiteSpace(code) &&
        All.Any(c => string.Equals(c.Code, code.Trim(), StringComparison.Ordinal));

    public static PolicyFaqCategoryInfo GetInfo(string? code)
    {
        if (!string.IsNullOrWhiteSpace(code))
        {
            var matched = All.FirstOrDefault(c => string.Equals(c.Code, code.Trim(), StringComparison.OrdinalIgnoreCase));
            if (matched != null)
            {
                return matched;
            }
        }

        var fallbackLabel = string.IsNullOrWhiteSpace(code) ? "Thông tin chung" : code.Trim();
        return new PolicyFaqCategoryInfo(fallbackLabel, fallbackLabel, "mr-badge-completed", "bi-info-circle");
    }
}

public class PolicyFaqFilterVm
{
    public string? Category { get; set; }
    public string? Keyword { get; set; }
    public int TotalCount { get; set; }
    public int ActiveCount { get; set; }
    public IReadOnlyList<PolicyFaq> Items { get; set; } = Array.Empty<PolicyFaq>();
}

public class PolicyFaqFormVm
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Vui lòng chọn nhóm chủ đề.")]
    [MaxLength(80, ErrorMessage = "Mã nhóm chủ đề không vượt quá 80 ký tự.")]
    public string Category { get; set; } = PolicyFaqCategories.ThuTucGiayTo;

    [Required(ErrorMessage = "Vui lòng nhập câu hỏi thường gặp.")]
    [MaxLength(300, ErrorMessage = "Câu hỏi không được vượt quá 300 ký tự.")]
    public string Question { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập câu trả lời chuẩn của cửa hàng.")]
    [MaxLength(1500, ErrorMessage = "Câu trả lời không được vượt quá 1.500 ký tự.")]
    public string Answer { get; set; } = string.Empty;

    [MaxLength(300, ErrorMessage = "Từ khóa gợi ý không được vượt quá 300 ký tự.")]
    public string? Keywords { get; set; }

    [Range(0, 9999, ErrorMessage = "Thứ tự hiển thị phải từ 0 đến 9999.")]
    public int DisplayOrder { get; set; } = 1;

    public bool IsActive { get; set; } = true;
}
