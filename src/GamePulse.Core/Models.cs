using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace GamePulse.Core;

public class Game
{
    public int Id { get; set; }
    public int AppId { get; set; }
    [MaxLength(200)]
    public string Name { get; set; } = "";
    public bool Active { get; set; } = true;
    public DateTime AddedAt { get; set; } = DateTime.UtcNow;
    public List<PricePoint> Points { get; set; } = new();
}

public class PricePoint
{
    public long Id { get; set; }
    public int GameId { get; set; }
    public Game? Game { get; set; }
    public DateTime Ts { get; set; }
    [Column(TypeName = "decimal(10,2)")]
    public decimal? Price { get; set; }
    [Column(TypeName = "decimal(10,2)")]
    public decimal? BasePrice { get; set; }
    public int Discount { get; set; }
    [MaxLength(8)]
    public string? Currency { get; set; }
    public int? Players { get; set; }
}

public class WishItem
{
    public int Id { get; set; }
    [MaxLength(64)]
    public string UserId { get; set; } = "";
    public int GameId { get; set; }
    public Game? Game { get; set; }
    public DateTime AddedAt { get; set; } = DateTime.UtcNow;
}

public class Alert
{
    public int Id { get; set; }
    [MaxLength(64)]
    public string UserId { get; set; } = "";
    public int GameId { get; set; }
    public Game? Game { get; set; }
    [Column(TypeName = "decimal(10,2)")]
    public decimal Target { get; set; }
    public bool Active { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? FiredAt { get; set; }
}

public class Notification
{
    public int Id { get; set; }
    [MaxLength(64)]
    public string UserId { get; set; } = "";
    public int GameId { get; set; }
    public Game? Game { get; set; }
    [MaxLength(400)]
    public string Message { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public bool Read { get; set; }
}

public class IngestedBlob
{
    public int Id { get; set; }
    [MaxLength(300)]
    public string BlobName { get; set; } = "";
    public DateTime SnapshotTs { get; set; }
    public DateTime IngestedAt { get; set; } = DateTime.UtcNow;
    public int Rows { get; set; }
}
