using Microsoft.AspNetCore.ResponseCompression;
using System.IO.Compression;
using System.Text;

using Microsoft.AspNetCore.HttpOverrides;

using Microsoft.AspNetCore.Authentication.JwtBearer;

using Microsoft.EntityFrameworkCore;

using Microsoft.IdentityModel.Tokens;

using Microsoft.OpenApi.Models;



using VCC.Api.Middleware;

using VCC.Application;

using VCC.Infrastructure;

using VCC.Infrastructure.Persistence;



var builder = WebApplication.CreateBuilder(args);

builder.Services.AddMemoryCache();
builder.Services.AddSingleton<VCC.Application.Common.Performance.ICatalogMemoryCache, VCC.Application.Common.Performance.CatalogMemoryCache>();

var cfg = builder.Configuration;



// =====================================================

// 1. APPLICATION + INFRASTRUCTURE

// =====================================================

builder.Services.AddApplication();

builder.Services.AddInfrastructure(cfg);



// =====================================================

// 2. FORWARDED HEADERS - .NET 8

// =====================================================

builder.Services.Configure<ForwardedHeadersOptions>(o =>

{

    o.ForwardedHeaders =

    ForwardedHeaders.XForwardedFor |

    ForwardedHeaders.XForwardedProto;



    o.KnownNetworks.Clear();

    o.KnownProxies.Clear();

});



// =====================================================

// 3. HEALTH CHECKS

// =====================================================

builder.Services.AddHealthChecks();



// =====================================================

// 4. JWT AUTHENTICATION

// =====================================================

var jwtKey = cfg["Jwt:Key"]

?? throw new InvalidOperationException("Jwt:Key is missing");



builder.Services

.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)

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

        IssuerSigningKey = new SymmetricSecurityKey(

    Encoding.UTF8.GetBytes(jwtKey)

    ),



        ValidateLifetime = true,

        ClockSkew = TimeSpan.FromMinutes(1),



        NameClaimType = "name",

        RoleClaimType = "role"

    };

});



builder.Services.AddAuthorization();



// =====================================================

// 5. CORS

// =====================================================

var origins = cfg.GetSection("Cors:Origins")

.Get<string[]>() ?? Array.Empty<string>();



builder.Services.AddCors(o =>

{

    o.AddDefaultPolicy(p =>

    {

        p.WithOrigins(origins)

        .AllowAnyHeader()

        .AllowAnyMethod();

    });

});



// =====================================================

// 6. CONTROLLERS

// =====================================================

builder.Services.AddControllers();

builder.Services.AddEndpointsApiExplorer();



// =====================================================

// 7. SWAGGER + JWT

// =====================================================

builder.Services.AddSwaggerGen(c =>

{

    c.SwaggerDoc("v1", new OpenApiInfo

    {

        Title = "VCC API",

        Version = "v1"

    });



    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme

    {

        Type = SecuritySchemeType.Http,

        Scheme = "bearer",

        BearerFormat = "JWT",

        In = ParameterLocation.Header,

        Name = "Authorization"

    });



    c.AddSecurityRequirement(

    new OpenApiSecurityRequirement

    {

{

new OpenApiSecurityScheme

{

Reference = new OpenApiReference

{

Type = ReferenceType.SecurityScheme,

Id = "Bearer"

}

},

Array.Empty<string>()

}

    }

    );



    c.CustomSchemaIds(t => t.FullName);

});



// =====================================================

// 8. BUILD APPLICATION

// =====================================================

builder.Services.AddResponseCompression(options =>
{
    options.EnableForHttps = true;
    options.Providers.Add<BrotliCompressionProvider>();
    options.Providers.Add<GzipCompressionProvider>();
    options.MimeTypes = ResponseCompressionDefaults.MimeTypes.Concat(new[]
    {
        "application/octet-stream",
        "image/svg+xml",
        "application/wasm",
        "text/css",
        "application/javascript"
    });
});
builder.Services.Configure<BrotliCompressionProviderOptions>(o => o.Level = CompressionLevel.Fastest);
builder.Services.Configure<GzipCompressionProviderOptions>(o => o.Level = CompressionLevel.Fastest);
builder.Services.AddHttpClient("ChatbotClient", client =>
{
    client.Timeout = TimeSpan.FromSeconds(12);
});
var app = builder.Build();



// =====================================================

// 9. FORWARDED HEADERS

// Phải đặt trước tất cả middleware khác

// =====================================================

app.UseForwardedHeaders();



// =====================================================

// 10. EXCEPTION HANDLING

// =====================================================

app.UseMiddleware<ExceptionMiddleware>();



// =====================================================

// 11. API KEY SECURITY

// Bỏ qua /health

// =====================================================

app.Use(async (ctx, next) =>

{

    var expected = app.Configuration["Api:Key"];



    if (!string.IsNullOrEmpty(expected)

    && !ctx.Request.Path.StartsWithSegments("/health")

    && ctx.Request.Headers["X-Api-Key"] != expected)

    {

        ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;



        await ctx.Response.WriteAsJsonAsync(new

        {

            status = "error",

            message = "Invalid or missing API Key"

        });



        return;

    }



    await next();

});



// =====================================================

// 12. SWAGGER

// =====================================================

app.UseSwagger();

app.UseSwaggerUI();



// =====================================================

// 13. CORS

// =====================================================

app.UseCors();



// =====================================================

// 14. AUTHENTICATION + AUTHORIZATION

// =====================================================

app.UseAuthentication();

app.UseAuthorization();



// =====================================================

// 15. HEALTH CHECKS

// Không yêu cầu API Key

// =====================================================

app.MapHealthChecks("/health");



// =====================================================

// 16. API CONTROLLERS

// =====================================================

app.MapControllers();



// =====================================================

// 17. ROOT

// =====================================================

app.MapGet("/", () => Results.Redirect("/swagger"));



// =====================================================

// 18. DATABASE HEALTH

// =====================================================

app.MapGet("/api/health", async (VccReadDbContext db) =>

{

    var canConnect = await db.Database.CanConnectAsync();



    return Results.Ok(new

    {

        status = canConnect ? "ok" : "error",

        database = canConnect ? "connected" : "disconnected",

        timestamp = DateTime.UtcNow

    });

});



// =====================================================

// 19. RUN

// =====================================================

app.Run(); var connectionString = builder.Configuration

.GetConnectionString("DefaultConnection");
