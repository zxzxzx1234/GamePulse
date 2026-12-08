using Microsoft.EntityFrameworkCore;

namespace GamePulse.Core;

public class AppDb : DbContext
{
    public AppDb(DbContextOptions<AppDb> opts) : base(opts) { }

    public DbSet<Game> Games => Set<Game>();
    public DbSet<PricePoint> PricePoints => Set<PricePoint>();
    public DbSet<WishItem> WishItems => Set<WishItem>();
    public DbSet<Alert> Alerts => Set<Alert>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<IngestedBlob> IngestedBlobs => Set<IngestedBlob>();

    protected override void OnModelCreating(ModelBuilder mb)
    {
        mb.Entity<Game>().HasIndex(g => g.AppId).IsUnique();

        mb.Entity<PricePoint>().HasIndex(p => new { p.GameId, p.Ts }).IsUnique().IsDescending(false, true);

        mb.Entity<WishItem>().HasIndex(w => new { w.UserId, w.GameId }).IsUnique();

        mb.Entity<Alert>().ToTable(t => t.HasCheckConstraint("CK_Alerts_Target", "[Target] > 0"));
        mb.Entity<Alert>().HasIndex(a => new { a.UserId, a.GameId });
        mb.Entity<Alert>().HasIndex(a => a.Active).HasFilter("[Active] = 1 AND [FiredAt] IS NULL");

        mb.Entity<Notification>().HasIndex(n => new { n.UserId, n.Read, n.CreatedAt }).IsDescending(false, false, true);

        mb.Entity<IngestedBlob>().HasIndex(b => b.BlobName).IsUnique();
    }
}
