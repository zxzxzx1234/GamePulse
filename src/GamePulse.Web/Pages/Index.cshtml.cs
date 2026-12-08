using GamePulse.Core;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace GamePulse.Web.Pages;

public class IndexModel : PageModel
{
    private readonly AppDb db;

    public IndexModel(AppDb db) => this.db = db;

    public List<Row> Rows { get; set; } = new();
    public int Total { get; set; }

    [BindProperty(SupportsGet = true)]
    public string? Q { get; set; }

    [BindProperty(SupportsGet = true)]
    public string Sort { get; set; } = "players";

    [BindProperty(SupportsGet = true)]
    public bool Sale { get; set; }

    public record Row(Game Game, PricePoint? Last, decimal? Low)
    {
        public bool BestPrice => Last?.Price > 0 && Last.Price <= Low && (Last.Discount > 0 || Last.Price < Last.BasePrice);
    }

    public async Task OnGetAsync()
    {
        var all = await db.Games.Where(g => g.Active)
            .Select(g => new Row(g, g.Points.OrderByDescending(p => p.Ts).FirstOrDefault(), g.Points.Min(p => p.Price)))
            .ToListAsync();
        Total = all.Count;

        IEnumerable<Row> res = all;
        if (!string.IsNullOrWhiteSpace(Q))
            res = res.Where(r => r.Game.Name.Contains(Q.Trim(), StringComparison.OrdinalIgnoreCase));
        if (Sale)
            res = res.Where(r => r.Last?.Discount > 0);

        res = Sort switch
        {
            "discount" => res.OrderByDescending(r => r.Last?.Discount ?? 0).ThenBy(r => r.Game.Name),
            "price" => res.OrderBy(r => r.Last?.Price ?? decimal.MaxValue).ThenBy(r => r.Game.Name),
            "name" => res.OrderBy(r => r.Game.Name),
            _ => res.OrderByDescending(r => r.Last?.Players ?? 0)
        };
        Rows = res.ToList();
    }
}
