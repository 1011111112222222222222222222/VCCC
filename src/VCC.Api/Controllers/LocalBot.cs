using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace VCC.Api.Controllers;

public static class LocalBot
{
    public record Item(string Title, string Category, string Desc, string? Weight, decimal? Price);

    private static HashSet<string> Set(string s) => s.Split(' ').ToHashSet();

    // Từ đệm, không dùng để tìm sản phẩm
    private static readonly HashSet<string> Stop = Set(
        "tôi toi mình minh muốn muon mua hỏi hoi giá gia tư tu vấn van sản san phẩm pham có co không khong ko " +
        "bán ban bao nhiêu nhieu cho xin loại loai hàng hang em anh chị chi shop ad ơi oi nha nhé nhe ạ " +
        "với voi được duoc còn gì gi nào nao bên ben sỉ si lẻ le và thì là la");

    // Từ chỉ nhóm hàng / công nghệ (xử lý ở tầng 2)
    private static readonly HashSet<string> GroupWords = Set(
        "sấy say thăng thang hoa cấp cap đông dong lạnh lanh dẻo deo giòn gion iqf oem kho " +
        "trái trai cây cay quả qua nông nong");

    private static readonly HashSet<string> Greetings = Set("chào chao hello hi alo");

    private static string Strip(string s)
    {
        var sb = new StringBuilder();
        foreach (var c in s.Normalize(NormalizationForm.FormD))
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                sb.Append(c);
        return sb.ToString().Normalize(NormalizationForm.FormC).Replace('đ', 'd');
    }

    private static string[] Words(string? s) =>
        Regex.Split((s ?? "").Normalize(NormalizationForm.FormC).ToLowerInvariant(), @"[^\p{L}\p{Nd}]+")
             .Where(w => w.Length > 0).ToArray();

    // Khách gõ có dấu thì so có dấu (dâu khác đậu); không dấu thì so không dấu
    private static bool Has(string text, string kw) =>
        Strip(kw) == kw
            ? Words(text).Any(w => Strip(w) == kw)
            : Words(text).Contains(kw);

    private static string Line(Item p)
    {
        if (p.Price is not > 0) return $"• {p.Title} (liên hệ báo giá)";
        var price = p.Price.Value.ToString("N0", CultureInfo.GetCultureInfo("vi-VN"));
        var weight = string.IsNullOrWhiteSpace(p.Weight) ? "" : $" / {p.Weight}";
        return $"• {p.Title}: {price}đ{weight}";
    }

    private static string List(IEnumerable<Item> items) => string.Join("\n", items.Take(4).Select(Line));

    public static string Reply(string? q, IReadOnlyList<Item> products)
    {
        var words = Words(q);
        var plain = " " + Strip(string.Join(' ', words)) + " ";

        // Nhận diện nhóm
        string? intro = null;
        Func<Item, bool>? inGroup = null;
        bool Text(Item p, string s) => Strip($"{p.Title} {p.Desc}".ToLowerInvariant()).Contains(s);

        if (plain.Contains(" oem "))
            intro = "Dạ VCC có nhận gia công OEM xuất khẩu. Anh/chị dự định làm mặt hàng nào và số lượng khoảng bao nhiêu ạ?";
        else if (plain.Contains(" kho lanh "))
            intro = "Dạ nhà máy và kho lạnh của VCC ở Lô K1-K2-K3, Đường số 10, CCN Hải Sơn Đức Hòa Đông, Xã Mỹ Hạnh, Tỉnh Tây Ninh. Anh/chị cần gửi hàng hay muốn tham quan ạ?";
        else if (plain.Contains(" thang hoa ") || plain.Trim() == "hoa")
        {
            intro = "Dạ sấy thăng hoa là làm đông sâu rồi rút ẩm trong chân không, nên trái cây giòn xốp và giữ được hình dáng, hương vị.";
            inGroup = p => p.Category == "freeze_dried" || Text(p, "thang hoa");
        }
        else if (plain.Contains(" cap dong ") || plain.Contains(" dong lanh ") || plain.Contains(" iqf "))
        {
            intro = "Dạ cấp đông IQF là cấp đông nhanh rời từng phần ở -35°C đến -45°C, giúp múi/miếng không dính nhau và giữ độ tươi.";
            inGroup = p => p.Category == "frozen" || Text(p, "iqf");
        }
        else if (plain.Contains(" deo "))
        {
            intro = "Dạ dòng sấy dẻo giữ độ mềm và vị ngọt của trái cây, ăn vặt rất hợp.";
            inGroup = p => Text(p, "say deo");
        }
        else if (plain.Contains(" gion "))
        {
            intro = "Dạ dòng sấy giòn dùng công nghệ sấy chân không, giòn và thơm.";
            inGroup = p => Text(p, "say gion");
        }

        // TẦNG 1: tìm đúng sản phẩm theo tên, rồi mới đến mô tả
        var keys = words.Where(w => w.Length >= 2 && !Stop.Contains(w)
                                    && !GroupWords.Contains(w) && !Greetings.Contains(w))
                        .Distinct().ToList();
        if (Regex.IsMatch(plain, @"\b(ri ?6|monthong|mon thong)\b"))
            keys = new List<string> { "sầu", "riêng" };

        if (keys.Count > 0)
        {
            foreach (var field in new Func<Item, string>[] { p => p.Title, p => p.Desc })
            {
                var scored = products.Select(p => (p, score: keys.Count(k => Has(field(p), k))))
                                     .Where(x => x.score > 0).ToList();
                if (scored.Count == 0) continue;

                var best = scored.Max(x => x.score);
                var found = scored.Where(x => x.score == best).Select(x => x.p).ToList();
                if (inGroup != null && found.Any(inGroup)) found = found.Where(inGroup).ToList();

                return $"Dạ bên em đang có:\n{List(found)}\nAnh/chị mua ăn thử hay cần giá sỉ ạ?";
            }
        }

        // TẦNG 2: giới thiệu nhóm hàng / công nghệ
        if (intro != null)
        {
            var items = inGroup == null ? new List<Item>() : products.Where(inGroup).ToList();
            return items.Count == 0 ? intro : $"{intro}\nMột số mặt hàng tiêu biểu:\n{List(items)}";
        }

        // TẦNG 3: trò chuyện
        if (plain.Contains(" cam on ") || plain.Contains(" thank"))
            return "Dạ em cảm ơn anh/chị ạ. Cần xem thêm món nào anh/chị cứ nhắn em nhé!";

        var samples = string.Join(", ", products.Take(3).Select(p => p.Title));
        var suggest = samples.Length == 0 ? "trái cây sấy và cấp đông" : samples;

        if (words.Any(Greetings.Contains))
            return $"Dạ em chào anh/chị! Bên em có {suggest}. Anh/chị đang thích vị trái cây nào ạ?";

        if (keys.Count > 0)
            return $"Dạ em chưa thấy món này trong danh sách đang bán. Anh/chị tham khảo thử {suggest} nhé, hoặc nói em biết anh/chị cần dùng để làm gì ạ?";

        return $"Dạ em sẵn sàng hỗ trợ ạ. Bên em có {suggest}. Anh/chị tìm đồ ăn vặt, nguyên liệu chế biến hay hàng sỉ ạ?";
    }
}
