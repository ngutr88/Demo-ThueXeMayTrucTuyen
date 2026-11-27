namespace MotoRent.Web.Helpers;

/// <summary>
/// Small, source-backed set of manufacturer specifications for models used in the demo fleet.
/// These values describe the published model reference and are not a VIN/model-year inspection.
/// </summary>
public static class ManufacturerVehicleSpecCatalog
{
    public static ManufacturerVehicleSpecs? Find(string brand, string modelName)
    {
        if (brand.Equals("Honda", StringComparison.OrdinalIgnoreCase))
        {
            if (StartsWith(modelName, "Wave Alpha"))
                return Honda("Wave Alpha 110", "https://www.honda.com.vn/xe-may/san-pham/wave-alpha-110",
                    ("Dung tích xi-lanh", "109,2 cm³"),
                    ("Mức tiêu thụ nhiên liệu công bố", "1,72 lít/100 km"),
                    ("Hộp số", "Cơ khí, 4 số tròn"));

            if (StartsWith(modelName, "Blade"))
                return Honda("Blade 110", "https://www.honda.com.vn/xe-may/san-pham/blade",
                    ("Dung tích xi-lanh", "109,1 cm³"),
                    ("Mức tiêu thụ nhiên liệu công bố", "1,85 lít/100 km"),
                    ("Hộp số", "Cơ khí, 4 số tròn"));

            if (StartsWith(modelName, "Future 125"))
                return Honda("Future 125 FI", "https://www.honda.com.vn/xe-may/san-pham/future-125-fi",
                    ("Dung tích xi-lanh", "124,9 cm³"),
                    ("Mức tiêu thụ nhiên liệu công bố", "1,47 lít/100 km"),
                    ("Công suất tối đa", "6,83 kW / 7.500 vòng/phút"));

            if (StartsWith(modelName, "Vision"))
                return Honda("Vision 110", "https://www.honda.com.vn/xe-may/san-pham/vision",
                    ("Dung tích xi-lanh", "109,5 cm³"),
                    ("Mức tiêu thụ nhiên liệu công bố", "1,82 lít/100 km"));

            if (StartsWith(modelName, "Air Blade 125"))
                return Honda("Air Blade 125", "https://www.honda.com.vn/xe-may/san-pham/air-blade-160125",
                    ("Dung tích xi-lanh", "124,8 cm³"));

            if (StartsWith(modelName, "Air Blade 160"))
                return Honda("Air Blade 160", "https://www.honda.com.vn/xe-may/san-pham/air-blade-160125",
                    ("Dung tích xi-lanh", "156,9 cm³"));

            if (StartsWith(modelName, "Lead 125"))
                return Honda("LEAD 125", "https://www.honda.com.vn/xe-may/san-pham/lead-abs",
                    ("Dung tích xi-lanh", "124,8 cm³"));

            if (StartsWith(modelName, "SH Mode 125"))
                return Honda("SH Mode 125", "https://www.honda.com.vn/xe-may/san-pham/sh-mode-125",
                    ("Dung tích xi-lanh", "124,8 cm³"));

            if (StartsWith(modelName, "Winner X"))
                return Honda("WINNER X", "https://www.honda.com.vn/xe-may/tin-tuc/honda-viet-nam-bo-sung-tem-mau-moi-dam-chat-the-thao-cho-sieu-pham-winner-x-tu-hao-chat-x",
                    ("Phân khối động cơ hãng công bố", "150 cc"),
                    ("Hộp số", "6 cấp"));
        }

        if (brand.Equals("Yamaha", StringComparison.OrdinalIgnoreCase))
        {
            if (StartsWith(modelName, "Sirius FI"))
                return Yamaha("Sirius FI", "https://yamaha-motor.com.vn/xe/loai-xe/sirius-fi/",
                    ("Mức tiêu thụ nhiên liệu công bố", "1,65 lít/100 km"));

            if (StartsWith(modelName, "Grande"))
                return Yamaha("Grande Hybrid", "https://yamaha-motor.com.vn/tin-tuc/xe-may-tiet-kiem-xang-nhat-viet-nam/",
                    ("Dung tích xi-lanh", "124,9 cm³"),
                    ("Mức tiêu thụ nhiên liệu công bố", "1,66 lít/100 km"));

            if (StartsWith(modelName, "Exciter 155"))
                return Yamaha("Exciter 155 VVA", "https://yamaha-motor.com.vn/xe/exciter-155-vva-tcs-phien-ban-sp-d191/",
                    ("Dung tích xi-lanh", "155,1 cm³"));
        }

        if (brand.Equals("VinFast", StringComparison.OrdinalIgnoreCase))
        {
            if (StartsWith(modelName, "Evo200 Lite"))
                return VinFast("Evo200 Lite", "https://vinfastauto.com/vn_vi/so-sanh-xe-may-dien-vinfast-evo200-va-evo200-lite",
                    ("Quãng đường công bố trong điều kiện chuẩn của hãng", "205 km/lần sạc (30 km/h, người lái 65 kg)"));

            if (StartsWith(modelName, "Evo200"))
                return VinFast("Evo200", "https://vinfastauto.com/vn_vi/so-sanh-xe-may-dien-vinfast-evo200-va-feliz-s",
                    ("Công suất tối đa", "2.500 W"),
                    ("Quãng đường công bố trong điều kiện chuẩn của hãng", "203 km/lần sạc (30 km/h, người lái 65 kg)"));

            if (StartsWith(modelName, "Feliz S"))
                return VinFast("Feliz S", "https://vinfastauto.com/vn_vi/he-thong-pin-xe-may-dien-vinfast-feliz-s",
                    ("Loại pin", "LFP, dung lượng 3,5 kWh"),
                    ("Quãng đường công bố trong điều kiện chuẩn của hãng", "198 km/lần sạc (30 km/h, người lái 65 kg)"));
        }

        return null;
    }

    private static ManufacturerVehicleSpecs Honda(string model, string url, params (string Label, string Value)[] specs) =>
        new(model, "Honda Việt Nam", url, ToItems(specs));

    private static ManufacturerVehicleSpecs Yamaha(string model, string url, params (string Label, string Value)[] specs) =>
        new(model, "Yamaha Motor Việt Nam", url, ToItems(specs));

    private static ManufacturerVehicleSpecs VinFast(string model, string url, params (string Label, string Value)[] specs) =>
        new(model, "VinFast", url, ToItems(specs));

    private static IReadOnlyList<ManufacturerVehicleSpecItem> ToItems((string Label, string Value)[] specs) =>
        specs.Select(x => new ManufacturerVehicleSpecItem(x.Label, x.Value)).ToArray();

    private static bool StartsWith(string? value, string prefix) =>
        value?.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) == true;
}

public sealed record ManufacturerVehicleSpecs(
    string Model,
    string Manufacturer,
    string SourceUrl,
    IReadOnlyList<ManufacturerVehicleSpecItem> Items);

public sealed record ManufacturerVehicleSpecItem(string Label, string Value);
