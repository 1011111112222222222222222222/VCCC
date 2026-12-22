using SkiaSharp;

public static class ImageOptimization
{
    // Chỉ cho phép các kích thước này, tránh bị spam tạo ảnh
    private static readonly HashSet<int> Allowed = new() { 96, 200, 400, 800, 960, 1600 };

    public static IApplicationBuilder UseImageOptimization(this IApplicationBuilder app)
    {
        var env = app.ApplicationServices.GetRequiredService<IWebHostEnvironment>();
        var cacheDir = Path.Combine(Path.GetTempPath(), "vcc-thumbs");
        Directory.CreateDirectory(cacheDir);

        return app.Use(async (context, next) =>
        {
            var path = context.Request.Path.Value ?? "";
            var ext = Path.GetExtension(path).ToLowerInvariant();

            if (ext is not (".jpg" or ".jpeg" or ".png" or ".webp")
                || !int.TryParse(context.Request.Query["width"], out var width)
                || !Allowed.Contains(width))
            {
                await next();
                return;
            }

            var file = env.WebRootFileProvider.GetFileInfo(path);
            if (!file.Exists || file.PhysicalPath is null)
            {
                await next();
                return;
            }

            var key = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
                System.Text.Encoding.UTF8.GetBytes($"{path}|{width}|{file.LastModified.Ticks}")));
            var thumb = Path.Combine(cacheDir, key + ".webp");

            if (!File.Exists(thumb) && !Resize(file.PhysicalPath, thumb, width))
            {
                await next();
                return;
            }

            context.Response.ContentType = "image/webp";
            context.Response.Headers.CacheControl = "public,max-age=2592000"; // 30 ngày
            await context.Response.SendFileAsync(thumb);
        });
    }

    private static bool Resize(string source, string target, int width)
    {
        using var image = SKImage.FromEncodedData(source);
        if (image is null) return false;

        var w = Math.Min(width, image.Width); // không phóng to ảnh nhỏ
        var h = Math.Max(1, (int)Math.Round(image.Height * (double)w / image.Width));

        using var surface = SKSurface.Create(new SKImageInfo(w, h));
        surface.Canvas.DrawImage(image,
            SKRect.Create(image.Width, image.Height), SKRect.Create(w, h),
            new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));

        using var snapshot = surface.Snapshot();
        using var data = snapshot.Encode(SKEncodedImageFormat.Webp, 80);

        var temp = $"{target}.{Guid.NewGuid():N}.tmp";
        using (var output = File.Create(temp)) data.SaveTo(output);

        try { File.Move(temp, target, overwrite: true); }
        catch (IOException) when (File.Exists(target)) { File.Delete(temp); }
        return true;
    }
}