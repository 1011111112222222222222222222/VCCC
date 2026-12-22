using System.Globalization;
using System.Text;

namespace VCC.Web;

/// <summary>
/// Tìm ảnh sản phẩm theo tên có dấu hoặc không dấu, đuôi jpg/jpeg/png/webp.
/// VD: "sua-chua-vi-dao.jpg" sẽ trỏ tới file "sữa chua vị đào.png".
/// Việc resize và gửi file do ImageSharp / StaticFiles đảm nhận.
/// </summary>
public static class ProductImages
{
    private const string UrlPrefix = "/assets/images/products";
    private static readonly string[] Extensions = { ".jpg", ".jpeg", ".png", ".webp" };

    public static IApplicationBuilder UseProductImages(this WebApplication app)
    {
        var folder = Path.Combine(app.Environment.WebRootPath, "assets", "images", "products");

        return app.Use(async (context, next) =>
        {
            var request = context.Request;
            var isRead = HttpMethods.IsGet(request.Method) || HttpMethods.IsHead(request.Method);

            if (isRead && request.Path.StartsWithSegments(UrlPrefix, out var rest))
            {
                var file = Find(folder, Path.GetFileName(rest.Value ?? ""));
                if (file is not null)
                {
                    // Đổi đường dẫn sang file thật để các middleware phía sau xử lý
                    request.Path = new PathString(UrlPrefix).Add("/" + Path.GetFileName(file));

                    // Ảnh gốc (không resize) cache 1 giờ như cũ
                    if (!request.Query.ContainsKey("width"))
                    {
                        context.Response.OnStarting(() =>
                        {
                            context.Response.Headers.CacheControl = "public,max-age=3600";
                            return Task.CompletedTask;
                        });
                    }
                }
            }

            await next();
        });
    }

    private static string? Find(string folder, string name)
    {
        if (!Extensions.Contains(Path.GetExtension(name).ToLowerInvariant()) || !Directory.Exists(folder))
            return null;

        // 1) Đúng tên file
        var exact = Path.Combine(folder, name);
        if (File.Exists(exact)) return exact;

        // 2) So khớp sau khi bỏ dấu; ưu tiên jpg trước
        var wanted = Normalize(Path.GetFileNameWithoutExtension(name));

        return Directory.EnumerateFiles(folder)
            .Where(f => Extensions.Contains(Path.GetExtension(f).ToLowerInvariant()))
            .Where(f => Normalize(Path.GetFileNameWithoutExtension(f)) == wanted)
            .OrderBy(f => Array.IndexOf(Extensions, Path.GetExtension(f).ToLowerInvariant()))
            .FirstOrDefault();
    }

    private static string Normalize(string text)
    {
        var result = new StringBuilder();

        foreach (var c in text.ToLowerInvariant().Replace('đ', 'd').Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;

            if (char.IsAsciiLetterOrDigit(c)) result.Append(c);
            else if (result.Length > 0 && result[^1] != '-') result.Append('-');
        }

        // "việt quốc" là tên file gõ nhầm của "việt quất"
        return result.ToString().Trim('-').Replace("viet-quoc", "viet-quat");
    }
}