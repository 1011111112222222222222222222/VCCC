namespace VCC.Domain.Common;

public interface IHasCreatedAt { DateTime CreatedAt { get; set; } }
public interface IHasUpdatedAt { DateTime UpdatedAt { get; set; } }

public static class IdGenerator
{
    /// <summary>cuid-like 25 char id ("c" + 24 hex).</summary>
    public static string NewId() => "c" + Guid.NewGuid().ToString("N")[..24];
}
