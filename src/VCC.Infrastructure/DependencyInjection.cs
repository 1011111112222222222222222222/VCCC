
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

using VCC.Application.Common;
using VCC.Infrastructure.Email;
using VCC.Infrastructure.Identity;
using VCC.Infrastructure.Persistence;
using VCC.Infrastructure.Security;

namespace VCC.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection s,
        IConfiguration c)
    {
        // =====================================================
        // 1. DATABASE CONNECTION
        // =====================================================
        var cs = c.GetConnectionString("VccDb")
            ?? throw new InvalidOperationException(
                "ConnectionStrings:VccDb is missing"
            );

        // =====================================================
        // 2. WRITE DB CONTEXT
        // =====================================================
        s.AddDbContext<VccDbContext>(options =>
        {
            options.UseSqlServer(cs, sql =>
            {
                sql.EnableRetryOnFailure(
                    5,
                    TimeSpan.FromSeconds(10),
                    null
                );
            });
        });

        // =====================================================
        // 3. READ DB CONTEXT
        // No Tracking + Retry On Failure
        // =====================================================
        s.AddDbContext<VccReadDbContext>(options =>
        {
            options.UseSqlServer(cs, sql =>
            {
                sql.EnableRetryOnFailure(
                    5,
                    TimeSpan.FromSeconds(10),
                    null
                );
            });

            options.UseQueryTrackingBehavior(
                QueryTrackingBehavior.NoTracking
            );
        });

        // =====================================================
        // 4. CQRS PERSISTENCE
        // =====================================================
        s.AddScoped<IWriteDbContext>(
            sp => sp.GetRequiredService<VccDbContext>()
        );

        s.AddScoped<IReadDbContext>(
            sp => sp.GetRequiredService<VccReadDbContext>()
        );

        // =====================================================
        // 5. JWT OPTIONS
        // =====================================================
        s.Configure<JwtOptions>(
            c.GetSection("Jwt")
        );

        // =====================================================
        // 6. SECURITY OPTIONS
        // =====================================================
        s.Configure<SecurityOptions>(
            c.GetSection("Security")
        );

        // =====================================================
        // 7. SECURITY SERVICES
        // =====================================================
        s.AddSingleton<IFieldCrypto, FieldCrypto>();
        s.AddSingleton<IPasswordHasher, BcryptPasswordHasher>();
        s.AddSingleton<ITokenService, JwtTokenService>();

        // =====================================================
        // 8. EMAIL SERVICE - RESEND
        // =====================================================
        s.AddHttpClient<IEmailSender, ResendEmailSender>(client =>
        {
            client.BaseAddress = new Uri("https://api.resend.com/");
            client.Timeout = TimeSpan.FromSeconds(30);
        });
        // =====================================================
        // 9. IDENTITY SEEDER
        // =====================================================
        s.AddHostedService<IdentitySeeder>();

        return s;
    }
}
