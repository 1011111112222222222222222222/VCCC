using System.Reflection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.ResponseCompression;
using VCC.Web.Components;
using VCC.Web.Modules.Catalog;
using VCC.Web.Modules.Communication;
using VCC.Web.Modules.Content;
using VCC.Web.Modules.Identity;
using VCC.Web.Modules.Sales;
using VCC.Web.Services;

var builder = WebApplication.CreateBuilder(args);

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

app.UseForwardedHeaders(new ForwardedHeadersOptions
{
    ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto
});

app.UseResponseCompression();

VCC.Web.ProductImages.UseProductImages(app);
app.UseStaticFiles();
app.UseAntiforgery();

var mapMethod = typeof(RazorComponentsEndpointRouteBuilderExtensions)
    .GetMethod(nameof(RazorComponentsEndpointRouteBuilderExtensions.MapRazorComponents), BindingFlags.Public | BindingFlags.Static)!
    .MakeGenericMethod(typeof(App));

var endpointBuilder = (RazorComponentsEndpointConventionBuilder)mapMethod.Invoke(null, new object[] { app })!;
endpointBuilder.AddInteractiveServerRenderMode();
app.MapPost("/track-visit", async (HttpContext ctx, IHttpClientFactory factory) =>
{
    using var reader = new StreamReader(ctx.Request.Body);
    var body = await reader.ReadToEndAsync();
    var client = factory.CreateClient();
    var content = new StringContent(body, System.Text.Encoding.UTF8, "application/json");
    var res = await client.PostAsync(new Uri(apiBase, "api/analytics/track"), content);
    return Results.StatusCode((int)res.StatusCode);
});
app.Run();
