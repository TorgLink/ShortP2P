using ShortP2P.Discovery;

namespace ShortP2P.Client.Tests;

public class MessengerBotCatalogPeriodTests
{
    [Theory]
    [InlineData(TrafficQualityMode.Normal, 10)]
    [InlineData(TrafficQualityMode.Economy, 30)]
    [InlineData(TrafficQualityMode.UltraEconomy, 30)]
    public void GetMessengerBotCatalogPeriod_matches_traffic_mode(TrafficQualityMode mode, int expectedSeconds)
    {
        Assert.Equal(TimeSpan.FromSeconds(expectedSeconds), mode.GetMessengerBotCatalogPeriod());
    }
}
