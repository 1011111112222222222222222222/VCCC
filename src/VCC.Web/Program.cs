using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.IdentityModel.Tokens;
using System.IO.Compression;
using System.Reflection;
using System.Text;
using VCC.Api.Middleware;
using VCC.Infrastructure;
using VCC.Web.Components;
using VCC.Web.Modules.Catalog;
using VCC.Web.Modules.Communication;
using VCC.Web.Modules.Content;
using VCC.Web.Modules.Identity;
using VCC.Web.Modules.Sales;
using VCC.Web.Services;
using VCC.Application;
using VCC.Infrastructure.Persistence;
var builder = WebApplication.CreateBuilder(args);
builder.Services.AddResponseCompression(options =>
{
    options.EnableForHttps = true;
    options.MimeTypes = new[] { "application/json", "text/plain", "application/javascript", "text/html" };
});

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

builder.Services.AddHttpContextAccessor();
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
        client.BaseAddress = apiBase; client.Timeout = TimeSpan.FromSeconds(60);
        return ActivatorUtilities.CreateInstance(sp, clientType, client);
    });
}

builder.Services.AddScoped(typeof(CartState));
builder.Services.AddScoped(typeof(SiteContentState));
builder.Services.AddSingleton(typeof(CatalogState));
var cfg = builder.Configuration;
builder.Services.AddApplication();
builder.Services.AddInfrastructure(cfg);

var jwtKey = cfg["Jwt:Key"];
if (string.IsNullOrWhiteSpace(jwtKey))
    throw new InvalidOperationException("Jwt:Key is missing");

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(o =>
    {
        o.MapInboundClaims = false;
        o.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = cfg["Jwt:Issuer"],
            ValidateAudience = true,
            ValidAudience = cfg["Jwt:Audience"],
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromMinutes(1),
            NameClaimType = "name",
            RoleClaimType = "role"
        };
    });
builder.Services.AddAuthorization();
builder.Services.AddControllers()
    .AddApplicationPart(typeof(ExceptionMiddleware).Assembly);
builder.Services.AddHttpClient("ChatbotClient", c => c.Timeout = TimeSpan.FromSeconds(12));
var app = builder.Build();
app.UseStaticFiles();
app.UseResponseCompression();
app.UseWebSockets();
var fwdOpts = new ForwardedHeadersOptions
{
    ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto
};
fwdOpts.KnownNetworks.Clear();
fwdOpts.KnownProxies.Clear();
app.UseForwardedHeaders(fwdOpts);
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
app.UseWhen(c => c.Request.Path.StartsWithSegments("/api"),
    b => b.UseMiddleware<ExceptionMiddleware>());
app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();
app.MapControllers();
app.MapGet("/api/health", async (VccReadDbContext db) =>
    Results.Ok(new { database = await db.Database.CanConnectAsync() })); var mapMethod = typeof(RazorComponentsEndpointRouteBuilderExtensions)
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

app.MapPost("/admin-login-proxy", async (HttpContext ctx, IHttpClientFactory factory) =>
{
    try
    {
        using var reader = new StreamReader(ctx.Request.Body);
        var body = await reader.ReadToEndAsync();
        var client = factory.CreateClient();
        var baseUrlStr = apiBase.ToString().TrimEnd('/') + "/";
        var targetUri = new Uri(new Uri(baseUrlStr), "api/identity/admin/login");

        var res = await client.PostAsync(targetUri, new StringContent(body, System.Text.Encoding.UTF8, "application/json"));
        var resBody = await res.Content.ReadAsStringAsync();

        if (res.IsSuccessStatusCode && !string.IsNullOrWhiteSpace(resBody))
        {
            var b64 = Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(resBody));
            ctx.Response.Cookies.Append(VCC.Web.Services.AuthSession.CookieName, b64, new CookieOptions
            {
                HttpOnly = false,
                SameSite = SameSiteMode.Lax,
                Path = "/",
                Expires = DateTimeOffset.UtcNow.AddDays(7)
            });
        }

        return Results.Content(resBody, "application/json", statusCode: (int)res.StatusCode);
    }
    catch (Exception ex)
    {
        return Results.Problem(detail: ex.Message, statusCode: 500);
    }
})
.DisableAntiforgery();

app.MapPost("/admin-logout-proxy", (HttpContext ctx) =>
{
    ctx.Response.Cookies.Delete(VCC.Web.Services.AuthSession.CookieName, new CookieOptions { Path = "/" });
    return Results.Ok(new { ok = true });
})
.DisableAntiforgery();

static string? ExtractBearerToken(HttpContext ctx)
{
    try
    {
        var raw = ctx.Request.Cookies[VCC.Web.Services.AuthSession.CookieName];
        if (string.IsNullOrWhiteSpace(raw)) return null;
        var json = System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(raw));
        using var doc = System.Text.Json.JsonDocument.Parse(json);
        if (doc.RootElement.TryGetProperty("token", out var t1)) return t1.GetString();
        if (doc.RootElement.TryGetProperty("Token", out var t2)) return t2.GetString();
    }
    catch { }
    return null;
}

async Task<IResult> ForwardToApi(HttpContext ctx, IHttpClientFactory factory, HttpMethod method, string path, string? body, bool requireAuth = true)
{
    var token = ExtractBearerToken(ctx);
    if (requireAuth && string.IsNullOrEmpty(token)) return Results.Unauthorized();
    var req = new HttpRequestMessage(method, new Uri(new Uri(apiBase.ToString()!.TrimEnd('/') + "/"), path));
    if (!string.IsNullOrEmpty(token))
        req.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
    if (body != null) req.Content = new StringContent(body, System.Text.Encoding.UTF8, "application/json");
    var res = await factory.CreateClient().SendAsync(req);
    return Results.Content(await res.Content.ReadAsStringAsync(), "application/json", statusCode: (int)res.StatusCode);
}

app.MapGet("/admin-api/reports/sales", (int year, HttpContext ctx, IHttpClientFactory factory) =>
    ForwardToApi(ctx, factory, HttpMethod.Get, $"api/reports/sales?year={year}", null));

app.MapPost("/admin-api/products", async (HttpContext ctx, IHttpClientFactory factory) =>
{
    if (!ctx.Request.HasJsonContentType()) return Results.StatusCode(415);
    using var reader = new StreamReader(ctx.Request.Body);
    return await ForwardToApi(ctx, factory, HttpMethod.Post, "api/catalog/products", await reader.ReadToEndAsync());
}).DisableAntiforgery();

// 1. Proxy cho /admin-api/products/proxy?method=...&path=... (Sửa lỗi 404 trong App.razor dòng 820)
app.Map("/admin-api/products/proxy", async (HttpContext ctx, IHttpClientFactory factory) =>
{
    var method = ctx.Request.Query["method"].ToString();
    var path = ctx.Request.Query["path"].ToString().TrimStart('/');
    if (string.IsNullOrEmpty(method)) method = "GET";
    using var reader = new StreamReader(ctx.Request.Body);
    var body = await reader.ReadToEndAsync();
    return await ForwardToApi(ctx, factory, new HttpMethod(method), path, string.IsNullOrEmpty(body) ? null : body);
}).DisableAntiforgery();


// 3. Proxy dự phòng cho các request /api/analytics/... từ trang admin/analytics
app.Map("/api/analytics/{**catchAll}", async (HttpContext ctx, IHttpClientFactory factory) =>
{
    var path = ctx.Request.Path.Value?.TrimStart('/') + ctx.Request.QueryString;
    using var reader = new StreamReader(ctx.Request.Body);
    var body = await reader.ReadToEndAsync();
    return await ForwardToApi(ctx, factory, new HttpMethod(ctx.Request.Method), path, string.IsNullOrEmpty(body) ? null : body, requireAuth: false);
}).DisableAntiforgery();
app.MapMethods("/admin-api/content/settings", new[] { "GET", "PUT" }, async (HttpContext ctx, IHttpClientFactory factory) =>
{
    try
    {
        var baseUrl = new Uri(apiBase.ToString().TrimEnd('/') + "/");
        var req = new HttpRequestMessage(new HttpMethod(ctx.Request.Method), new Uri(baseUrl, "api/content/settings"));
        if (HttpMethods.IsPut(ctx.Request.Method))
        {
            using var reader = new StreamReader(ctx.Request.Body);
            req.Content = new StringContent(await reader.ReadToEndAsync(), System.Text.Encoding.UTF8, "application/json");
        }
        var token = ExtractBearerToken(ctx);
        if (!string.IsNullOrEmpty(token))
            req.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
        var res = await factory.CreateClient().SendAsync(req);
        return Results.Content(await res.Content.ReadAsStringAsync(), "application/json", statusCode: (int)res.StatusCode);
    }
    catch (Exception ex)
    {
        return Results.Problem(detail: ex.Message, statusCode: 500);
    }
}).DisableAntiforgery();
app.Run();