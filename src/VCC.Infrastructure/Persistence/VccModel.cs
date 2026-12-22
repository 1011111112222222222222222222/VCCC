using Microsoft.EntityFrameworkCore;

namespace VCC.Infrastructure.Persistence;

/// <summary>Model shared by the write and read contexts.</summary>
public static class VccModel
{
    public static void Build(ModelBuilder mb)
    {
        mb.ApplyConfigurationsFromAssembly(typeof(VccModel).Assembly);

        // The existing database uses camelCase column names (emailIndex, createdAt ...)
        foreach (var entity in mb.Model.GetEntityTypes())
            foreach (var p in entity.GetProperties())
                p.SetColumnName(char.ToLowerInvariant(p.Name[0]) + p.Name[1..]);
    }
}
