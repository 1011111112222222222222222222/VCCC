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
    private static string Dir => Environment.GetEnvironmentVariable("INTRO_DATA_DIR")
        ?? Path.Combine(AppContext.BaseDirectory, "App_Data");
        public static string ImageDir => Path.Combine(Dir, "images");
private static string FilePath => Path.Combine(Dir, "intro.json");

    private static IntroContent New(string vi, string en, string introVi, string introEn) =>
        new() { TitleVi = vi, TitleEn = en, IntroVi = introVi, IntroEn = introEn };

    private static Dictionary<string, IntroContent> Load()
    {
        if (File.Exists(FilePath))
            return JsonSerializer.Deserialize<Dictionary<string, IntroContent>>(File.ReadAllText(FilePath))!;

        return new()
        {
            ["say-thang-hoa"] = New("Sấy Thăng Hoa", "Freeze Drying", "Cấp đông rồi tách nước trong môi trường chân không.", "Frozen, then dried under vacuum."),
            ["say-gion"] = New("Sấy Giòn", "Crispy Drying", "Tách phần lớn nước để nông sản đạt độ giòn.", "Most water is removed for a crunchy texture."),
            ["say-deo"] = New("Sấy Dẻo", "Soft Drying", "Giữ lại một phần độ ẩm để trái cây mềm dẻo.", "Some moisture is kept for a chewy texture."),
            ["cap-dong"] = New("Cấp Đông", "Quick Freezing", "Hạ nhiệt độ sản phẩm thật nhanh để giữ độ tươi.", "Fast freezing preserves freshness.")
        };
    }

    public static IntroContent Get(string slug)
    {
        lock (Gate) return Load().TryGetValue(slug, out var c) ? c with { } : new();
    }

    public static void Save(string slug, IntroContent content)
    {
        lock (Gate)
        {
            var all = Load();
            all[slug] = content with { };
            Directory.CreateDirectory(Dir);
            File.WriteAllText(FilePath + ".tmp", JsonSerializer.Serialize(all));
            File.Move(FilePath + ".tmp", FilePath, true);
        }
    }
}