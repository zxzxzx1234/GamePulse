using Microsoft.EntityFrameworkCore;

namespace GamePulse.Web.Data;

public class AppDb : DbContext
{
    public AppDb(DbContextOptions<AppDb> opts) : base(opts) { }

    public DbSet<Game> Games => Set<Game>();
    public DbSet<PricePoint> PricePoints => Set<PricePoint>();
    public DbSet<WishItem> WishItems => Set<WishItem>();
    public DbSet<Alert> Alerts => Set<Alert>();
    public DbSet<Notification> Notifications => Set<Notification>();

    protected override void OnModelCreating(ModelBuilder mb)
    {
        mb.Entity<Game>().HasIndex(g => g.AppId).IsUnique();
        mb.Entity<PricePoint>().HasIndex(p => new { p.GameId, p.Ts });
        mb.Entity<WishItem>().HasIndex(w => new { w.UserId, w.GameId }).IsUnique();
        mb.Entity<Alert>().HasIndex(a => a.UserId);
        mb.Entity<Notification>().HasIndex(n => new { n.UserId, n.Read });
    }

    public static void Seed(AppDb db)
    {
        if (db.Games.Any()) return;
        var games = new (int, string)[]
        {
            (730, "Counter-Strike 2"),
            (570, "Dota 2"),
            (1091500, "Cyberpunk 2077"),
            (1245620, "ELDEN RING"),
            (1086940, "Baldur's Gate 3"),
            (1174180, "Red Dead Redemption 2"),
            (413150, "Stardew Valley"),
            (105600, "Terraria"),
            (553850, "HELLDIVERS 2"),
            (1145350, "Hades II"),
        };
        foreach (var (appId, name) in games)
            db.Games.Add(new Game { AppId = appId, Name = name });
        db.SaveChanges();
    }
}
