namespace MotoRent.Web.Helpers;

/// <summary>
/// Danh mục ảnh studio chuẩn hóa (offline 100% trong wwwroot/images/vehicles) cho toàn bộ 20 xe mẫu
/// và bộ chọn ảnh nhanh trong trang Quản trị Đội xe.
/// </summary>
public static class VehicleImageCatalog
{
    public sealed record PresetImageOption(string Group, string Label, string Url);

    private static readonly HashSet<string> LegacySvgUrls = new(StringComparer.OrdinalIgnoreCase)
    {
        "/uploads/vehicles/underbone.svg",
        "/uploads/vehicles/scooter.svg",
        "/uploads/vehicles/manual-sport.svg",
        "/uploads/vehicles/electric-moto.svg"
    };

    private static readonly HashSet<string> LegacySharedModelPhotoUrls = new(StringComparer.OrdinalIgnoreCase)
    {
        "/images/model-photos/wave-alpha.png",
        "/images/model-photos/blade.png",
        "/images/model-photos/sirius.png",
        "/images/model-photos/future.png",
        "/images/model-photos/vision.jpg",
        "/images/model-photos/air-blade.png",
        "/images/model-photos/lead.png",
        "/images/model-photos/grande.png",
        "/images/model-photos/sh-mode.png",
        "/images/model-photos/winner-x.jpg",
        "/images/model-photos/exciter.png",
        "/images/model-photos/evo200.png",
        "/images/model-photos/evo200-lite.png",
        "/images/model-photos/feliz-s.jpg"
    };

    public static IReadOnlyList<PresetImageOption> PresetOptions { get; } =
    [
        // Nhóm 1: Xe số phổ thông
        new("Xe số phổ thông", "Honda Wave Alpha 110 — Trắng", "/images/vehicles/wave-alpha-110-trang.png"),
        new("Xe số phổ thông", "Honda Wave Alpha 110 — Xanh đen", "/images/vehicles/wave-alpha-110-xanh-den.png"),
        new("Xe số phổ thông", "Honda Blade 110 — Đen đỏ", "/images/vehicles/blade-110-den-do.png"),
        new("Xe số phổ thông", "Yamaha Sirius FI 115 — Đỏ đen", "/images/vehicles/sirius-fi-115-do-den.png"),
        new("Xe số phổ thông", "Yamaha Sirius FI 115 — Xám ánh kim", "/images/vehicles/sirius-fi-115-xam-anh-kim.png"),
        new("Xe số phổ thông", "Honda Future 125 FI — Xanh nhám", "/images/vehicles/future-125-fi-xanh-nham.png"),

        // Nhóm 2: Xe tay ga đô thị
        new("Xe tay ga đô thị", "Honda Vision 110 Smartkey — Trắng ngọc", "/images/vehicles/vision-110-trang-ngoc.png"),
        new("Xe tay ga đô thị", "Honda Vision 110 Cá tính — Xanh xám", "/images/vehicles/vision-110-xanh-xam.png"),
        new("Xe tay ga đô thị", "Honda Vision 110 Thể thao — Đen nhám", "/images/vehicles/vision-110-den-nham.png"),
        new("Xe tay ga đô thị", "Honda Air Blade 125 — Đỏ đen", "/images/vehicles/air-blade-125-do-den.png"),
        new("Xe tay ga đô thị", "Honda Air Blade 160 ABS — Xanh xám đen", "/images/vehicles/air-blade-160-xanh-xam-den.png"),
        new("Xe tay ga đô thị", "Honda Lead 125 Cốp rộng — Bạc mờ", "/images/vehicles/lead-125-bac-mo.png"),
        new("Xe tay ga đô thị", "Yamaha Grande Hybrid — Trắng hồng", "/images/vehicles/grande-hybrid-trang-hong.png"),
        new("Xe tay ga đô thị", "Honda SH Mode 125 ABS — Xám xi măng", "/images/vehicles/sh-mode-125-xam-xi-mang.png"),

        // Nhóm 3: Xe côn tay thể thao
        new("Xe côn tay thể thao", "Honda Winner X V3 ABS — Đỏ đen trắng", "/images/vehicles/winner-x-v3-do-den-trang.png"),
        new("Xe côn tay thể thao", "Honda Winner X V3 Thể thao — Bạc đen", "/images/vehicles/winner-x-v3-bac-den.png"),
        new("Xe côn tay thể thao", "Yamaha Exciter 155 VVA — Xanh GP", "/images/vehicles/exciter-155-vva-xanh-gp.png"),

        // Nhóm 4: Xe máy điện thông minh
        new("Xe máy điện thông minh", "VinFast Evo200 — Trắng ngọc trai", "/images/vehicles/evo200-trang-ngoc-trai.png"),
        new("Xe máy điện thông minh", "VinFast Evo200 Lite — Vàng tươi", "/images/vehicles/evo200-lite-vang-tuoi.png"),
        new("Xe máy điện thông minh", "VinFast Feliz S — Xanh rêu", "/images/vehicles/feliz-s-xanh-reu.png"),

        // Minh họa vector dự phòng
        new("Biểu tượng minh họa (SVG)", "Minh họa Xe số phổ thông (SVG)", "/uploads/vehicles/underbone.svg"),
        new("Biểu tượng minh họa (SVG)", "Minh họa Xe tay ga đô thị (SVG)", "/uploads/vehicles/scooter.svg"),
        new("Biểu tượng minh họa (SVG)", "Minh họa Xe côn tay thể thao (SVG)", "/uploads/vehicles/manual-sport.svg"),
        new("Biểu tượng minh họa (SVG)", "Minh họa Xe máy điện thông minh (SVG)", "/uploads/vehicles/electric-moto.svg")
    ];

    public static bool IsLegacyPlaceholderUrl(string? url) =>
        string.IsNullOrWhiteSpace(url) ||
        LegacySvgUrls.Contains(url.Trim()) ||
        LegacySharedModelPhotoUrls.Contains(url.Trim());

    public static string? FindModelPhotoUrl(string? brand, string? modelName, string? color = null)
    {
        if (string.IsNullOrWhiteSpace(brand) || string.IsNullOrWhiteSpace(modelName))
        {
            return null;
        }

        var b = brand.Trim();
        var m = modelName.Trim();
        var c = (color ?? string.Empty).Trim();

        if (b.Equals("Honda", StringComparison.OrdinalIgnoreCase))
        {
            if (m.StartsWith("Wave Alpha", StringComparison.OrdinalIgnoreCase))
            {
                return ContainsAny(c, "xanh", "đen")
                    ? "/images/vehicles/wave-alpha-110-xanh-den.png"
                    : "/images/vehicles/wave-alpha-110-trang.png";
            }

            if (m.StartsWith("Blade", StringComparison.OrdinalIgnoreCase))
            {
                return "/images/vehicles/blade-110-den-do.png";
            }

            if (m.StartsWith("Future", StringComparison.OrdinalIgnoreCase))
            {
                return "/images/vehicles/future-125-fi-xanh-nham.png";
            }

            if (m.StartsWith("Vision", StringComparison.OrdinalIgnoreCase))
            {
                if (ContainsAny(c, "xanh", "xám") || m.Contains("Cá tính", StringComparison.OrdinalIgnoreCase))
                {
                    return "/images/vehicles/vision-110-xanh-xam.png";
                }

                if (ContainsAny(c, "đen") || m.Contains("Thể thao", StringComparison.OrdinalIgnoreCase))
                {
                    return "/images/vehicles/vision-110-den-nham.png";
                }

                return "/images/vehicles/vision-110-trang-ngoc.png";
            }

            if (m.StartsWith("Air Blade 160", StringComparison.OrdinalIgnoreCase))
            {
                return "/images/vehicles/air-blade-160-xanh-xam-den.png";
            }

            if (m.StartsWith("Air Blade", StringComparison.OrdinalIgnoreCase))
            {
                return "/images/vehicles/air-blade-125-do-den.png";
            }

            if (m.StartsWith("Lead", StringComparison.OrdinalIgnoreCase))
            {
                return "/images/vehicles/lead-125-bac-mo.png";
            }

            if (m.StartsWith("SH Mode", StringComparison.OrdinalIgnoreCase))
            {
                return "/images/vehicles/sh-mode-125-xam-xi-mang.png";
            }

            if (m.StartsWith("Winner X", StringComparison.OrdinalIgnoreCase))
            {
                return ContainsAny(c, "bạc") || m.Contains("Thể thao", StringComparison.OrdinalIgnoreCase)
                    ? "/images/vehicles/winner-x-v3-bac-den.png"
                    : "/images/vehicles/winner-x-v3-do-den-trang.png";
            }
        }
        else if (b.Equals("Yamaha", StringComparison.OrdinalIgnoreCase))
        {
            if (m.StartsWith("Sirius", StringComparison.OrdinalIgnoreCase))
            {
                return ContainsAny(c, "xám", "bạc")
                    ? "/images/vehicles/sirius-fi-115-xam-anh-kim.png"
                    : "/images/vehicles/sirius-fi-115-do-den.png";
            }

            if (m.StartsWith("Grande", StringComparison.OrdinalIgnoreCase))
            {
                return "/images/vehicles/grande-hybrid-trang-hong.png";
            }

            if (m.StartsWith("Exciter", StringComparison.OrdinalIgnoreCase))
            {
                return "/images/vehicles/exciter-155-vva-xanh-gp.png";
            }
        }
        else if (b.Equals("VinFast", StringComparison.OrdinalIgnoreCase))
        {
            if (m.StartsWith("Evo200 Lite", StringComparison.OrdinalIgnoreCase))
            {
                return "/images/vehicles/evo200-lite-vang-tuoi.png";
            }

            if (m.StartsWith("Evo200", StringComparison.OrdinalIgnoreCase))
            {
                return "/images/vehicles/evo200-trang-ngoc-trai.png";
            }

            if (m.StartsWith("Feliz", StringComparison.OrdinalIgnoreCase))
            {
                return "/images/vehicles/feliz-s-xanh-reu.png";
            }
        }

        return null;
    }

    public static string ResolveImageUrl(
        string? currentUrl,
        string? vehicleTypeName,
        string? brand = null,
        string? modelName = null,
        string? color = null)
    {
        if (IsLegacyPlaceholderUrl(currentUrl))
        {
            var matchedPhoto = FindModelPhotoUrl(brand, modelName, color);
            if (matchedPhoto is not null)
            {
                return matchedPhoto;
            }
        }

        if (!string.IsNullOrWhiteSpace(currentUrl))
        {
            return currentUrl.Trim();
        }

        return GetCategoryFallbackSvg(vehicleTypeName);
    }

    public static string GetCategoryFallbackSvg(string? vehicleTypeName)
    {
        var name = (vehicleTypeName ?? string.Empty).ToLowerInvariant();
        if (name.Contains("tay ga"))
        {
            return "/uploads/vehicles/scooter.svg";
        }

        if (name.Contains("côn"))
        {
            return "/uploads/vehicles/manual-sport.svg";
        }

        if (name.Contains("điện"))
        {
            return "/uploads/vehicles/electric-moto.svg";
        }

        return "/uploads/vehicles/underbone.svg";
    }

    private static bool ContainsAny(string source, params string[] keywords)
    {
        foreach (var kw in keywords)
        {
            if (source.Contains(kw, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }
}
