using Microsoft.EntityFrameworkCore;
using Npgsql;
using Snip.Api.Links;

namespace Snip.Api.Data;

public sealed class EfLinkRepository(SnipDbContext db) : ILinkRepository
{
    public Task<Link?> FindByCodeAsync(string code, CancellationToken ct = default) =>
        db.Links.AsNoTracking().SingleOrDefaultAsync(l => l.Code == code, ct);

    public async Task<bool> TryAddAsync(Link link, CancellationToken ct = default)
    {
        db.Links.Add(link);
        try
        {
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // The unique index on Code is the real guard against collisions; the caller retries with a new code.
            db.Entry(link).State = EntityState.Detached;
            return false;
        }
    }

    // A single UPDATE ... SET clicks = clicks + n, so concurrent writers never lose counts.
    public Task AddClicksAsync(string code, long count, CancellationToken ct = default) =>
        db.Links.Where(l => l.Code == code)
            .ExecuteUpdateAsync(s => s.SetProperty(l => l.Clicks, l => l.Clicks + count), ct);
}
