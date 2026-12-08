using GamePulse.Core;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace GamePulse.Tests;

public sealed class TestDb : IDisposable
{
    private readonly SqliteConnection conn;

    public AppDb Db { get; }

    public TestDb()
    {
        conn = new SqliteConnection("DataSource=:memory:");
        conn.Open();
        Db = new AppDb(new DbContextOptionsBuilder<AppDb>().UseSqlite(conn).Options);
        Db.Database.EnsureCreated();
    }

    public Game AddGame(int appId, string name)
    {
        var g = new Game { AppId = appId, Name = name };
        Db.Games.Add(g);
        Db.SaveChanges();
        return g;
    }

    public void Dispose()
    {
        Db.Dispose();
        conn.Dispose();
    }
}
