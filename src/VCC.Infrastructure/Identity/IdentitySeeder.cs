using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using VCC.Application.Common;
using VCC.Application.Identity;
using VCC.Contracts.Identity;

namespace VCC.Infrastructure.Identity;

/// <summary>Creates a first ADMIN from the "Bootstrap" config section when that e-mail does not exist yet.</summary>
public class IdentitySeeder(IServiceProvider sp, IConfiguration cfg, ILogger<IdentitySeeder> log) : IHostedService
{
    public async Task StartAsync(CancellationToken ct)
    {
        var email = cfg["Bootstrap:AdminEmail"]; var pass = cfg["Bootstrap:AdminPassword"];
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(pass)) return;
        try
        {
            using var scope = sp.CreateScope();
            var read = scope.ServiceProvider.GetRequiredService<IReadDbContext>();
            var crypto = scope.ServiceProvider.GetRequiredService<IFieldCrypto>();
            var dispatcher = scope.ServiceProvider.GetRequiredService<IDispatcher>();
            var idx = crypto.EmailIndex(email);
            if (await read.AdminAccounts.AnyAsync(a => a.EmailIndex == idx, ct)) return;
            await dispatcher.Send(new CreateAdminAccountCommand(new CreateAdminRequest
            { Email = email, Password = pass, Name = cfg["Bootstrap:AdminName"] ?? "Administrator", Role = Roles.Admin }), ct);
            log.LogInformation("Bootstrap admin {Email} created.", email);
        }
        catch (Exception ex) { log.LogWarning(ex, "Bootstrap admin was not created."); }
    }
    public Task StopAsync(CancellationToken ct) => Task.CompletedTask;
}
