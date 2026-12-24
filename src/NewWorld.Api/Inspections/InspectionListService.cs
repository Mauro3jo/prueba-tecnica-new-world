using System.Data;
using Microsoft.EntityFrameworkCore;
using NewWorld.Api.Data;
namespace NewWorld.Api.Inspections;
public sealed record InspectionListItem(Guid Id, string Vin, string State, DateTimeOffset CreatedAt, string? CreatedByEmail, int? DocumentYear, long Version);
public sealed record InspectionPage(InspectionListItem[] Items, int Total, int Page, int PageSize, int TotalPages);
public sealed class InspectionListService(AppDbContext db)
{
    public async Task<InspectionPage> ListAsync(InspectionListQuery query, CancellationToken token)
    {
        var filtered = db.Inspections.AsNoTracking().AsQueryable();
        if (query.Vin is not null) filtered = filtered.Where(x => x.Vin.Contains(query.Vin));
        if (query.State is not null) filtered = filtered.Where(x => x.State == query.State);
        if (query.From is not null) filtered = filtered.Where(x => x.CreatedAt >= query.From);
        if (query.To is not null) filtered = filtered.Where(x => x.CreatedAt <= query.To);
        // Count and rows describe one PostgreSQL snapshot within this response.
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, token);
        var total = await filtered.TagWith("InspectionList.Count").CountAsync(token);
        var projected = from inspection in filtered
                        join user in db.Users.AsNoTracking() on inspection.CreatedById equals user.Id
                        select new { inspection.Id, inspection.Vin, inspection.State, inspection.CreatedAt, CreatedByEmail = user.Email,
                            inspection.DocumentYear, inspection.Version };
        var ordered = query.OldestFirst ? projected.OrderBy(x => x.CreatedAt).ThenBy(x => x.Id)
            : projected.OrderByDescending(x => x.CreatedAt).ThenByDescending(x => x.Id);
        var items = await ordered.Skip((query.Page - 1) * query.PageSize).Take(query.PageSize)
            .Select(x => new InspectionListItem(x.Id, x.Vin, x.State.ToString(), x.CreatedAt, x.CreatedByEmail, x.DocumentYear, x.Version))
            .TagWith("InspectionList.Page").ToArrayAsync(token);
        await transaction.CommitAsync(token);
        return new(items, total, query.Page, query.PageSize, (int)Math.Ceiling(total / (double)query.PageSize));
    }
}
