using Microsoft.EntityFrameworkCore;
using Snip.Api.Links;

namespace Snip.Api.Data;

public sealed class SnipDbContext(DbContextOptions<SnipDbContext> options) : DbContext(options)
{
    public DbSet<Link> Links => Set<Link>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Link>(link =>
        {
            link.ToTable("links");
            link.HasKey(l => l.Id);
            link.Property(l => l.Code).HasMaxLength(16).IsRequired();
            link.HasIndex(l => l.Code).IsUnique();
            link.Property(l => l.TargetUrl).HasMaxLength(LinkValidation.MaxUrlLength).IsRequired();
            link.Property(l => l.CreatedAt).IsRequired();
        });
    }
}
