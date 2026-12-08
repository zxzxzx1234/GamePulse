using System.Security.Claims;
using GamePulse.Core;
using GamePulse.Web.Pages;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace GamePulse.Tests;

public class IsolationTests
{
    private static T As<T>(T page, string oid) where T : PageModel
    {
        var http = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim("oid", oid) }, "test")) };
        page.PageContext = new PageContext { HttpContext = http };
        return page;
    }

    private static async Task<(TestDb t, WishItem w, Alert a, Notification n)> Seed()
    {
        var t = new TestDb();
        var g = t.AddGame(730, "Counter-Strike 2");
        var w = new WishItem { UserId = "alice", GameId = g.Id };
        var a = new Alert { UserId = "alice", GameId = g.Id, Target = 10 };
        var n = new Notification { UserId = "alice", GameId = g.Id, Message = "hi" };
        t.Db.AddRange(w, a, n);
        await t.Db.SaveChangesAsync();
        return (t, w, a, n);
    }

    [Fact]
    public async Task OtherUserCannotRemoveWishItem()
    {
        var (t, w, _, _) = await Seed();
        using (t)
        {
            var res = await As(new WishlistModel(t.Db), "bob").OnPostRemoveAsync(w.Id);
            Assert.IsType<NotFoundResult>(res);
            Assert.Equal(1, await t.Db.WishItems.CountAsync());
        }
    }

    [Fact]
    public async Task OtherUserDoesNotSeeWishlist()
    {
        var (t, _, _, _) = await Seed();
        using (t)
        {
            var page = As(new WishlistModel(t.Db), "bob");
            await page.OnGetAsync();
            Assert.Empty(page.Rows);
        }
    }

    [Fact]
    public async Task OtherUserCannotToggleOrDeleteAlert()
    {
        var (t, _, a, _) = await Seed();
        using (t)
        {
            var page = As(new AlertsModel(t.Db), "bob");
            Assert.IsType<NotFoundResult>(await page.OnPostToggleAsync(a.Id));
            Assert.IsType<NotFoundResult>(await page.OnPostDeleteAsync(a.Id));
            t.Db.ChangeTracker.Clear();
            var stored = await t.Db.Alerts.SingleAsync();
            Assert.True(stored.Active);
        }
    }

    [Fact]
    public async Task OtherUserCannotReadNotification()
    {
        var (t, _, _, n) = await Seed();
        using (t)
        {
            var page = As(new NotificationsModel(t.Db), "bob");
            Assert.IsType<NotFoundResult>(await page.OnPostReadAsync(n.Id));
            await page.OnPostReadAllAsync();
            t.Db.ChangeTracker.Clear();
            Assert.False((await t.Db.Notifications.SingleAsync()).Read);
        }
    }

    [Fact]
    public async Task OwnerCanRemoveWishItem()
    {
        var (t, w, _, _) = await Seed();
        using (t)
        {
            var res = await As(new WishlistModel(t.Db), "alice").OnPostRemoveAsync(w.Id);
            Assert.IsType<RedirectToPageResult>(res);
            Assert.Equal(0, await t.Db.WishItems.CountAsync());
        }
    }
}
