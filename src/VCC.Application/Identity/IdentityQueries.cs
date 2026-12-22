using Microsoft.EntityFrameworkCore;
using VCC.Application.Common;
using VCC.Contracts.Identity;

namespace VCC.Application.Identity;

public record ListAdminAccountsQuery : IQuery<List<AdminAccountDto>>;

public class ListAdminAccountsHandler(IReadDbContext db, IFieldCrypto crypto) : IQueryHandler<ListAdminAccountsQuery, List<AdminAccountDto>>
{
    public async Task<List<AdminAccountDto>> Handle(ListAdminAccountsQuery q, CancellationToken ct)
    {
        var rows = await db.AdminAccounts.OrderBy(a => a.CreatedAt).ToListAsync(ct);
        return rows.Select(a => new AdminAccountDto
        {
            Id = a.Id, Email = crypto.Decrypt(a.EmailEnc), Name = crypto.Decrypt(a.NameEnc), Role = a.Role,
            IsActive = a.IsActive, FailedAttempts = a.FailedAttempts, LockedUntil = a.LockedUntil,
            LastLoginAt = a.LastLoginAt, CreatedAt = a.CreatedAt
        }).ToList();
    }
}

public record GetCustomerProfileQuery(string UserId) : IQuery<UserProfileDto>;

public class GetCustomerProfileHandler(IReadDbContext db) : IQueryHandler<GetCustomerProfileQuery, UserProfileDto>
{
    public async Task<UserProfileDto> Handle(GetCustomerProfileQuery q, CancellationToken ct)
    {
        var u = await db.Users.FirstOrDefaultAsync(x => x.Id == q.UserId, ct) ?? throw AppException.NotFound("Không tìm thấy người dùng.");
        return IdentityMapper.ToProfile(u);
    }
}
