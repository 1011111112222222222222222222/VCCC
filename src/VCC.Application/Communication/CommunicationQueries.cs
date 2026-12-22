using Microsoft.EntityFrameworkCore;
using VCC.Application.Common;
using VCC.Contracts.Common;
using VCC.Contracts.Communication;

namespace VCC.Application.Communication;

public record ListContactMessagesQuery(string? Status, int Page, int PageSize) : IQuery<PagedResult<ContactMessageDto>>;

public class ListContactMessagesHandler(IReadDbContext db) : IQueryHandler<ListContactMessagesQuery, PagedResult<ContactMessageDto>>
{
    public async Task<PagedResult<ContactMessageDto>> Handle(ListContactMessagesQuery q, CancellationToken ct)
    {
        var query = db.ContactMessages;
        if (!string.IsNullOrWhiteSpace(q.Status)) query = query.Where(m => m.Status == q.Status);
        var page = Math.Max(1, q.Page); var size = Math.Clamp(q.PageSize, 1, 100);
        var total = await query.CountAsync(ct);
        var items = await query.OrderByDescending(m => m.CreatedAt).Skip((page - 1) * size).Take(size)
            .Select(m => new ContactMessageDto
            {
                Id = m.Id, Name = m.Name, Email = m.Email, Phone = m.Phone, Company = m.Company,
                Subject = m.Subject, Message = m.Message, Status = m.Status, CreatedAt = m.CreatedAt
            }).ToListAsync(ct);
        return new PagedResult<ContactMessageDto> { Items = items, Total = total, Page = page, PageSize = size };
    }
}

public record ListEmailLogsQuery(string? Status, string? EventType, int Page, int PageSize) : IQuery<PagedResult<EmailLogDto>>;

public class ListEmailLogsHandler(IReadDbContext db) : IQueryHandler<ListEmailLogsQuery, PagedResult<EmailLogDto>>
{
    public async Task<PagedResult<EmailLogDto>> Handle(ListEmailLogsQuery q, CancellationToken ct)
    {
        var query = db.EmailLogs;
        if (!string.IsNullOrWhiteSpace(q.Status)) query = query.Where(m => m.Status == q.Status);
        if (!string.IsNullOrWhiteSpace(q.EventType)) query = query.Where(m => m.EventType == q.EventType);
        var page = Math.Max(1, q.Page); var size = Math.Clamp(q.PageSize, 1, 100);
        var total = await query.CountAsync(ct);
        var items = await query.OrderByDescending(m => m.CreatedAt).Skip((page - 1) * size).Take(size)
            .Select(m => new EmailLogDto
            {
                Id = m.Id, To = m.To, Subject = m.Subject, Template = m.Template, EventType = m.EventType,
                Status = m.Status, ProviderId = m.ProviderId, Error = m.Error, CreatedAt = m.CreatedAt
            }).ToListAsync(ct);
        return new PagedResult<EmailLogDto> { Items = items, Total = total, Page = page, PageSize = size };
    }
}
