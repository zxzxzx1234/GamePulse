using GamePulse.Core;
using Microsoft.EntityFrameworkCore;

namespace GamePulse.Tests;

public class AlertCheckerTests
{
    private static async Task<(TestDb t, Game g)> Setup(decimal price, decimal target)
    {
        var t = new TestDb();
        var g = t.AddGame(1091500, "Cyberpunk 2077");
        t.Db.PricePoints.Add(new PricePoint { GameId = g.Id, Ts = DateTime.UtcNow, Price = price, BasePrice = 59.99m, Currency = "EUR" });
        t.Db.Alerts.Add(new Alert { UserId = "u1", GameId = g.Id, Target = target });
        await t.Db.SaveChangesAsync();
        return (t, g);
    }

    [Fact]
    public async Task DoesNotFireAboveTarget()
    {
        var (t, _) = await Setup(price: 25m, target: 20m);
        using (t)
        {
            Assert.Equal(0, await new AlertChecker(t.Db).Run());
            Assert.Empty(await t.Db.Notifications.ToListAsync());
            Assert.True((await t.Db.Alerts.SingleAsync()).Active);
        }
    }

    [Fact]
    public async Task FiresAtExactTarget()
    {
        var (t, _) = await Setup(price: 20m, target: 20m);
        using (t)
        {
            Assert.Equal(1, await new AlertChecker(t.Db).Run());
        }
    }

    [Fact]
    public async Task FiresOnceBelowTarget()
    {
        var (t, g) = await Setup(price: 17.99m, target: 20m);
        using (t)
        {
            var first = await new AlertChecker(t.Db).Run();
            var second = await new AlertChecker(t.Db).Run();

            Assert.Equal(1, first);
            Assert.Equal(0, second);
            var n = await t.Db.Notifications.SingleAsync();
            Assert.Equal("u1", n.UserId);
            Assert.Equal(g.Id, n.GameId);
            var a = await t.Db.Alerts.SingleAsync();
            Assert.False(a.Active);
            Assert.NotNull(a.FiredAt);
        }
    }

    [Fact]
    public async Task UsesLatestPrice()
    {
        var (t, g) = await Setup(price: 17.99m, target: 20m);
        using (t)
        {
            t.Db.PricePoints.Add(new PricePoint { GameId = g.Id, Ts = DateTime.UtcNow.AddHours(1), Price = 59.99m, BasePrice = 59.99m });
            await t.Db.SaveChangesAsync();
            Assert.Equal(0, await new AlertChecker(t.Db).Run());
        }
    }
}
