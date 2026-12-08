using GamePulse.Core;

namespace GamePulse.Tests;

public class SteamParsingTests
{
    [Fact]
    public void Paid()
    {
        var json = """{"1245620":{"success":true,"data":{"price_overview":{"currency":"EUR","initial":5999,"final":5999,"discount_percent":0,"initial_formatted":"","final_formatted":"59,99€"}}}}""";
        var p = SteamClient.ParsePrice(json, 1245620);
        Assert.NotNull(p);
        Assert.Equal(59.99m, p.Price);
        Assert.Equal(59.99m, p.BasePrice);
        Assert.Equal(0, p.Discount);
        Assert.Equal("EUR", p.Currency);
    }

    [Fact]
    public void Discounted()
    {
        var json = """{"1091500":{"success":true,"data":{"price_overview":{"currency":"EUR","initial":5999,"final":1799,"discount_percent":70,"initial_formatted":"59,99€","final_formatted":"17,99€"}}}}""";
        var p = SteamClient.ParsePrice(json, 1091500);
        Assert.NotNull(p);
        Assert.Equal(17.99m, p.Price);
        Assert.Equal(59.99m, p.BasePrice);
        Assert.Equal(70, p.Discount);
    }

    [Fact]
    public void FreeGameIsZeroNotNull()
    {
        var json = """{"730":{"success":true,"data":[]}}""";
        var p = SteamClient.ParsePrice(json, 730);
        Assert.NotNull(p);
        Assert.Equal(0m, p.Price);
        Assert.Equal(0m, p.BasePrice);
        Assert.Equal(0, p.Discount);
        Assert.Null(p.Currency);
    }

    [Fact]
    public void FailedApp()
    {
        var json = """{"999999":{"success":false}}""";
        Assert.Null(SteamClient.ParsePrice(json, 999999));
    }

    [Fact]
    public void WrongAppIdInResponse()
    {
        var json = """{"730":{"success":true,"data":[]}}""";
        Assert.Null(SteamClient.ParsePrice(json, 570));
    }
}
