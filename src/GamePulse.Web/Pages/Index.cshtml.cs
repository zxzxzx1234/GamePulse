using GamePulse.Web.Data;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace GamePulse.Web.Pages;

public class IndexModel : PageModel
{
    private readonly AppDb db;

    public IndexModel(AppDb db) => this.db = db;

    public List<Row> Rows { get; set; } = new();

    public record Row(Game Game, PricePoint? Last);

    public async Task OnGetAsync()
    {
        Rows = await db.Games.Where(g => g.Active).OrderBy(g => g.Name)
            .Select(g => new Row(g, g.Points.OrderByDescending(p => p.Ts).FirstOrDefault()))
            .ToListAsync();
    }
}
