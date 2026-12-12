using System.Globalization;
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
    public int OnSale { get; set; }
    public int BestCount { get; set; }
    public long PlayersNow { get; set; }

    [BindProperty(SupportsGet = true)]
    public string? Q { get; set; }

    [BindProperty(SupportsGet = true)]
    public string Sort { get; set; } = "players";

    [BindProperty(SupportsGet = true)]
    public bool Sale { get; set; }

    public record Row(Game Game, PricePoint? Last, decimal? Low, List<int> Spark)
    {
        public bool BestPrice => Last?.Price > 0 && Last.Price <= Low && (Last.Discount > 0 || Last.Price < Last.BasePrice);

        public double? Trend => Spark.Count > 1 && Spark[0] > 0 ? (Spark[^1] - Spark[0]) * 100.0 / Spark[0] : null;

        public string Line(int w, int h)
        {
            if (Spark.Count < 2) return "";
            var min = Spark.Min();
            var max = Spark.Max();
            var span = Math.Max(max - min, 1);
            return string.Join(" ", Spark.Select((v, i) =>
                string.Create(CultureInfo.InvariantCulture, $"{i * (double)w / (Spark.Count - 1):0.#},{h - 2 - (v - min) * (h - 4.0) / span:0.#}")));
        }
    }

    public async Task OnGetAsync()
    {
        var all = await db.Games.Where(g => g.Active)
            .Select(g => new Row(g,
                g.Points.OrderByDescending(p => p.Ts).FirstOrDefault(),
                g.Points.Min(p => p.Price),
                g.Points.Where(p => p.Players != null).OrderByDescending(p => p.Ts).Take(24).Select(p => p.Players!.Value).ToList()))
            .ToListAsync();
        all.ForEach(r => r.Spark.Reverse());
        Total = all.Count;
        OnSale = all.Count(r => r.Last?.Discount > 0);
        BestCount = all.Count(r => r.BestPrice);
        PlayersNow = all.Sum(r => (long)(r.Last?.Players ?? 0));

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
