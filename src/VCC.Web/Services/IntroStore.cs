using System.Text.Json;

namespace VCC.Web.Services;

public sealed record IntroContent
{
    public string TitleVi { get; set; } = "";
    public string TitleEn { get; set; } = "";
    public string IntroVi { get; set; } = "";
    public string IntroEn { get; set; } = "";
    public string StepsVi { get; set; } = "";
    public string StepsEn { get; set; } = "";
    public string BenefitVi { get; set; } = "";
    public string BenefitEn { get; set; } = "";
    public string ItemsVi { get; set; } = "";
    public string ItemsEn { get; set; } = "";
    public string Image { get; set; } = "";
}

public static class IntroStore
{
    private static readonly object Gate = new();

    private static string Dir =>
        Environment.GetEnvironmentVariable("INTRO_DATA_DIR")
        ?? Path.Combine(AppContext.BaseDirectory, "App_Data");

    public static string ImageDir => Path.Combine(Dir, "images");

    private static string FilePath => Path.Combine(Dir, "intro.json");

    private static Dictionary<string, IntroContent> Defaults() => new()
    {
        ["say-thang-hoa"] = new()
        {
            TitleVi = "Công Nghệ Sấy Thăng Hoa (-40°C)",
            TitleEn = "Freeze Drying Technology (-40°C)",

            IntroVi = "Sấy thăng hoa (Freeze Drying) là công nghệ tách ẩm tiên tiến: nông sản tươi được cấp đông sâu ở -40°C, sau đó đưa vào buồng chân không để nước đá thăng hoa trực tiếp từ thể rắn sang thể khí mà không qua pha lỏng.",

            IntroEn = "Freeze drying freezes fresh produce at -40°C and sublimates ice directly into vapor under deep vacuum, preserving cellular structure.",

            StepsVi = "Tuyển chọn nguyên liệu đạt chuẩn chín tự nhiên\nSơ chế và cắt định hình trong khu vực vệ sinh kiểm soát\nCấp đông sâu ở -40°C\nSấy thăng hoa chân không tách ẩm\nĐóng gói túi nhôm chống ẩm và thùng sỉ xuất khẩu",

            StepsEn = "Select naturally ripened raw materials\nPre-process and slice in a controlled hygienic area\nDeep freeze at -40°C\nVacuum sublimation drying\nMoisture-barrier retail and bulk OEM packaging",

            BenefitVi = "• Hỗ trợ giữ màu sắc, hình dáng và hương vị tự nhiên.\n• Kết cấu giòn xốp, nhẹ, dễ sử dụng.\n• Không cần chiên dầu.\n• Phù hợp sản phẩm ăn liền và xuất khẩu.",

            BenefitEn = "• Helps preserve natural color, shape and flavor.\n• Light and crispy texture.\n• No deep-frying required.\n• Suitable for retail and export markets.",

            ItemsVi = "• Sầu riêng Ri6 sấy thăng hoa nguyên múi.\n• Xoài Cát Chu, thanh long ruột đỏ, chuối Cavendish.\n• Sữa chua sấy thăng hoa vị trái cây nhiệt đới.",

            ItemsEn = "• Freeze-dried Ri6 Durian segments.\n• Freeze-dried Cat Chu Mango, Red Dragon Fruit and Cavendish Banana.\n• Tropical Fruit Yogurt bites."
        },

        ["say-gion"] = new()
        {
            TitleVi = "Công Nghệ Sấy Giòn Chân Không",
            TitleEn = "Vacuum Crispy Drying Technology",

            IntroVi = "Sấy giòn chân không giúp tách ẩm nhanh ở áp suất thấp và nhiệt độ kiểm soát, tạo độ giòn tự nhiên cho trái cây và rau củ.",

            IntroEn = "Vacuum crispy drying removes moisture under low pressure and controlled heat for a light, crunchy texture.",

            StepsVi = "Phân loại và rửa sạch nông sản tươi\nThái lát đồng đều theo quy cách tiêu chuẩn\nSấy giòn chân không nhiệt độ thấp\nKiểm tra độ giòn và chất lượng\nLàm nguội và đóng gói kín khí chống ẩm",

            StepsEn = "Sort and wash fresh produce\nUniform precision slicing\nLow-temperature vacuum crispy drying\nTexture and quality inspection\nCooling and airtight moisture-proof packaging",

            BenefitVi = "• Độ giòn rụm hấp dẫn, giữ hương thơm đặc trưng.\n• Có thể kiểm soát hàm lượng dầu theo quy trình.\n• Thuận tiện phân phối qua siêu thị và xuất khẩu.",

            BenefitEn = "• Attractive crunchy texture and natural aroma.\n• Oil content can be controlled according to the process.\n• Suitable for retail chains and export distribution.",

            ItemsVi = "• Mít nghệ sấy giòn chân không.\n• Chuối sứ sấy giòn.\n• Khoai lang vàng, khoai lang tím, khoai môn.\n• Thập cẩm rau củ quả sấy giòn xuất khẩu.",

            ItemsEn = "• Vacuum Crispy Jackfruit.\n• Crispy Banana.\n• Yellow and Purple Sweet Potato and Taro.\n• Mixed Tropical Vegetable and Fruit Chips."
        },

        ["say-deo"] = new()
        {
            TitleVi = "Công Nghệ Sấy Dẻo Nhiệt Độ Thấp",
            TitleEn = "Low-Temperature Soft Drying",

            IntroVi = "Sấy dẻo bơm nhiệt kiểm soát độ ẩm hồi lưu ở dải nhiệt độ thấp (40°C - 55°C), giúp tạo kết cấu mềm dẻo và giữ hương vị trái cây tự nhiên.",

            IntroEn = "Low-temperature heat-pump drying uses controlled heat and moisture to create a tender, chewy texture and rich fruit flavor.",

            StepsVi = "Chọn trái cây chín mọng đạt độ Brix phù hợp\nSơ chế, tách hạt và xếp khay inox\nSấy dẻo tuần hoàn khí nóng nhiệt độ thấp\nỦ hồi ẩm cân bằng độ mềm dẻo\nĐóng gói túi zip hoặc thùng Bulk OEM",

            StepsEn = "Select ripe fruits at optimal Brix level\nPeel, pit and arrange on stainless trays\nLow-temperature closed-loop air drying\nMoisture equilibration conditioning\nResealable retail pouches or Bulk OEM cartons",

            BenefitVi = "• Miếng trái cây mềm dẻo, không bị khô cứng.\n• Giữ được vị chua ngọt tự nhiên.\n• Phù hợp ăn liền, làm topping trà trái cây và nguyên liệu bánh kẹo.",

            BenefitEn = "• Soft and chewy fruit slices.\n• Preserves natural sweet-tart balance.\n• Great for direct snacking, beverage toppings and bakery.",

            ItemsVi = "• Xoài sấy dẻo nguyên miếng (ít đường hoặc không đường).\n• Dứa sấy dẻo, thanh long sấy dẻo, chanh dây sấy dẻo.\n• Vỏ bưởi sấy dẻo, đu đủ sấy dẻo.",

            ItemsEn = "• Soft Dried Mango slices (low-sugar or no-sugar).\n• Soft Dried Pineapple, Dragon Fruit and Passion Fruit.\n• Soft Dried Pomelo Peel and Papaya."
        },

        ["cap-dong"] = new()
        {
            TitleVi = "Công Nghệ Cấp Đông Nhanh IQF",
            TitleEn = "IQF Quick Freezing Technology",

            IntroVi = "Cấp đông nhanh rời từng phần (IQF) hạ nhiệt độ sản phẩm xuống mức âm sâu trong thời gian ngắn, hạn chế hình thành tinh thể đá lớn và hỗ trợ bảo toàn cấu trúc nguyên liệu.",

            IntroEn = "Individual Quick Freezing (IQF) rapidly freezes individual pieces, helping preserve freshness, color and cellular integrity.",

            StepsVi = "Thu mua nguyên liệu và kiểm tra chất lượng\nRửa sạch, gọt vỏ, cắt hạt lựu hoặc nguyên múi\nChạy băng chuyền cấp đông siêu tốc IQF\nDò kim loại và đóng gói PE hoặc Carton\nLưu trữ trong kho lạnh âm sâu",

            StepsEn = "Source raw materials and inspect quality\nWash, peel, dice or segment\nIQF tunnel belt freezing\nMetal detection and export PE or Carton packaging\nDeep-cold warehouse storage",

            BenefitVi = "• Các miếng sản phẩm rời nhau, không dính cục.\n• Thuận tiện định lượng khi chế biến.\n• Hạn chế thất thoát dịch khi rã đông.\n• Phù hợp chế biến công nghiệp và xuất khẩu.",

            BenefitEn = "• Individual free-flowing pieces without clumping.\n• Easy portioning during processing.\n• Helps minimize drip loss upon thawing.\n• Suitable for industrial processing and export.",

            ItemsVi = "• Sầu riêng Ri6 và Monthong cấp đông IQF (múi, cơm, xay nhuyễn).\n• Xoài cắt hạt lựu IQF.\n• Thanh long đỏ và trắng cấp đông IQF.\n• Chanh dây, khoai lang và rau củ quả IQF.",

            ItemsEn = "• IQF Ri6 and Monthong Durian (segments, pulp, puree).\n• IQF Diced Mango.\n• IQF Red and White Dragon Fruit.\n• Frozen Passion Fruit, Sweet Potato and Vegetables."
        }
    };

    private static Dictionary<string, IntroContent> Load()
    {
        var defs = Defaults();

        if (!File.Exists(FilePath))
            return defs;

        var saved =
            JsonSerializer.Deserialize<Dictionary<string, IntroContent>>(
                File.ReadAllText(FilePath)) ?? new();

        foreach (var kv in saved)
        {
            if (!defs.TryGetValue(kv.Key, out var d))
            {
                defs[kv.Key] = kv.Value;
                continue;
            }

            var s = kv.Value;

            defs[kv.Key] = s with
            {
                TitleVi = string.IsNullOrWhiteSpace(s.TitleVi) ? d.TitleVi : s.TitleVi,
                TitleEn = string.IsNullOrWhiteSpace(s.TitleEn) ? d.TitleEn : s.TitleEn,
                IntroVi = string.IsNullOrWhiteSpace(s.IntroVi) ? d.IntroVi : s.IntroVi,
                IntroEn = string.IsNullOrWhiteSpace(s.IntroEn) ? d.IntroEn : s.IntroEn,
                StepsVi = string.IsNullOrWhiteSpace(s.StepsVi) ? d.StepsVi : s.StepsVi,
                StepsEn = string.IsNullOrWhiteSpace(s.StepsEn) ? d.StepsEn : s.StepsEn,
                BenefitVi = string.IsNullOrWhiteSpace(s.BenefitVi) ? d.BenefitVi : s.BenefitVi,
                BenefitEn = string.IsNullOrWhiteSpace(s.BenefitEn) ? d.BenefitEn : s.BenefitEn,
                ItemsVi = string.IsNullOrWhiteSpace(s.ItemsVi) ? d.ItemsVi : s.ItemsVi,
                ItemsEn = string.IsNullOrWhiteSpace(s.ItemsEn) ? d.ItemsEn : s.ItemsEn,
                Image = string.IsNullOrWhiteSpace(s.Image) ? d.Image : s.Image
            };
        }

        return defs;
    }

    public static IntroContent Get(string slug)
    {
        lock (Gate)
        {
            return Load().TryGetValue(slug, out var c)
                ? c with { }
                : new IntroContent();
        }
    }

    public static void Save(string slug, IntroContent content)
    {
        lock (Gate)
        {
            var all = Load();
            all[slug] = content with { };

            Directory.CreateDirectory(Dir);

            var temp = FilePath + ".tmp";

            File.WriteAllText(
                temp,
                JsonSerializer.Serialize(all, new JsonSerializerOptions
                {
                    WriteIndented = true
                }));

            File.Move(temp, FilePath, true);
        }
    }
}
