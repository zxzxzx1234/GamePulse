using System.Globalization;
using GamePulse.Core;

namespace GamePulse.Tests;

public class SnapshotTests
{
    [Fact]
    public void BlobNameUsesSlashesInAnyCulture()
    {
        var old = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("de-DE");
            var name = Snapshot.BlobName(new DateTime(2026, 12, 7, 9, 5, 0, DateTimeKind.Utc));
            Assert.Equal("snapshots/2026/12/07/0905.json", name);
        }
        finally
        {
            CultureInfo.CurrentCulture = old;
        }
    }
}
