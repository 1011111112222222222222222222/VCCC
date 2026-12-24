using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.ResponseCompression;
using System.Reflection;
using VCC.Web.Components;
using VCC.Web.Modules.Catalog;
using VCC.Web.Modules.Communication;
using VCC.Web.Modules.Content;
using VCC.Web.Modules.Identity;
using VCC.Web.Modules.Sales;
using VCC.Web.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddMemoryCache();
builder.Services.AddSingleton<VCC.Application.Common.Performance.ICatalogMemoryCache, VCC.Application.Common.Performance.CatalogMemoryCache>();

builder.Services.AddResponseCompression(opts =>
{
    opts.MimeTypes = ResponseCompressionDefaults.MimeTypes.Concat(
        new[] { "application/octet-stream" });
});
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents(options =>
    {
        options.DisconnectedCircuitRetentionPeriod = TimeSpan.FromMinutes(3);
    })
    .AddHubOptions(options =>
    {
        options.MaximumReceiveMessageSize = 20 * 1024 * 1024; // 20MB
        options.ClientTimeoutInterval = TimeSpan.FromMinutes(2);
    });

builder.Services.AddScoped(typeof(AuthSession));
builder.Services.AddScoped(typeof(UiState));
builder.Services.AddSingleton(typeof(CatalogSyncBus));

var apiBase = new Uri(
    builder.Configuration["Api:BaseUrl"]
    ?? throw new InvalidOperationException("Api:BaseUrl missing")
);

builder.Services.AddHttpClient();

var apiClients = new[]
{
    typeof(IdentityApi),
    typeof(CatalogApi),
    typeof(SalesApi),
    typeof(ContentApi),
    typeof(CommunicationApi)
};

foreach (var clientType in apiClients)
{
    builder.Services.AddTransient(clientType, sp =>
    {
        var factory = sp.GetRequiredService(typeof(IHttpClientFactory)) as IHttpClientFactory;
        var client = factory!.CreateClient();
        client.BaseAddress = apiBase;
        return ActivatorUtilities.CreateInstance(sp, clientType, client);
    });
}

builder.Services.AddScoped(typeof(CartState));
builder.Services.AddScoped(typeof(SiteContentState));
builder.Services.AddSingleton(typeof(CatalogState));

var app = builder.Build();
app.UseWebSockets();
app.UseForwardedHeaders(new ForwardedHeadersOptions
{
    ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto
});
app.UseForwardedHeaders(new ForwardedHeadersOptions
{
    ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto
});

app.UseForwardedHeaders(new ForwardedHeadersOptions
{
    ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto
});

app.UseResponseCompression();

app.UseImageOptimization(); // thu nhỏ ảnh khi URL có ?width=
VCC.Web.ProductImages.UseProductImages(app);
app.UseStaticFiles(new StaticFileOptions
{
    OnPrepareResponse = ctx =>
    {
        const int durationInSeconds = 60 * 60 * 24 * 30; // 30 ngày
        ctx.Context.Response.Headers["Cache-Control"] = $"public,max-age={durationInSeconds}";
    }
});
app.UseAntiforgery();

var mapMethod = typeof(RazorComponentsEndpointRouteBuilderExtensions)
    .GetMethod(nameof(RazorComponentsEndpointRouteBuilderExtensions.MapRazorComponents), BindingFlags.Public | BindingFlags.Static)!
    .MakeGenericMethod(typeof(App));

var endpointBuilder = (RazorComponentsEndpointConventionBuilder)mapMethod.Invoke(null, new object[] { app })!;
endpointBuilder.AddInteractiveServerRenderMode();

app.MapPost("/track-visit", async (HttpContext ctx, IHttpClientFactory factory) =>
{
    try
    {
        using var reader = new StreamReader(ctx.Request.Body);
        var body = await reader.ReadToEndAsync();
        var client = factory.CreateClient();

        // Đảm bảo nối đúng URL kể cả khi apiBase thiếu hoặc thừa dấu '/'
        var baseUrlStr = apiBase.ToString().TrimEnd('/') + "/";
        var targetUri = new Uri(new Uri(baseUrlStr), "api/analytics/track");

        var request = new HttpRequestMessage(HttpMethod.Post, targetUri)
        {
            Content = new StringContent(body, System.Text.Encoding.UTF8, "application/json")
        };

        var clientIp = ctx.Connection.RemoteIpAddress?.ToString();
        if (!string.IsNullOrEmpty(clientIp))
            request.Headers.TryAddWithoutValidation("X-Forwarded-For", clientIp);

        if (ctx.Request.Headers.TryGetValue("User-Agent", out var userAgent))
            request.Headers.TryAddWithoutValidation("User-Agent", userAgent.ToString());

        var res = await client.SendAsync(request);
        var resBody = await res.Content.ReadAsStringAsync();

        // Trả về cả status code và nội dung phản hồi từ API để dễ debug trên F12 Network
        return Results.Content(resBody, "application/json", statusCode: (int)res.StatusCode);
    }
    catch (Exception ex)
    {
        return Results.Problem(detail: ex.Message, statusCode: 500);
    }
})
.DisableAntiforgery();

app.MapGet("/intro-images/{name}", (string name) =>
{
    var path = Path.Combine(IntroStore.ImageDir, Path.GetFileName(name));
    var type = Path.GetExtension(path).ToLowerInvariant() switch
    {
        ".png" => "image/png",
        ".webp" => "image/webp",
        _ => "image/jpeg"
    };
    return File.Exists(path) ? Results.File(path, type) : Results.NotFound();
});

app.Run();

