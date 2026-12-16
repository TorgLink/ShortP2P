using ShortP2P.MessengerServer.Domain;
using ShortP2P.MessengerServer.UseCases.Abstractions;
using ShortP2P.MessengerServer.UseCases.Retention;

namespace ShortP2P.MessengerServer.Tests.Retention;

public class RetentionPolicyTests
{
    [Theory]
    [InlineData(null, RetentionClass.State)]
    [InlineData((byte)0, RetentionClass.State)]
    [InlineData((byte)1, RetentionClass.Ephemeral)]
    [InlineData((byte)9, RetentionClass.State)]
    public void Normalize_Byte_DefaultsMissingAndUnknownToState(byte? value, RetentionClass expected) =>
        Assert.Equal(expected, RetentionPolicy.Normalize(value));

    [Fact]
    public void Ttl_UsesConfiguredStateAndEphemeralWindows()
    {
        var opts = new MessengerInboxOptions
        {
            StateRetention = TimeSpan.FromDays(183),
            EphemeralRetention = TimeSpan.FromDays(1)
        };

        Assert.Equal(TimeSpan.FromDays(183), RetentionPolicy.Ttl(RetentionClass.State, opts));
        Assert.Equal(TimeSpan.FromDays(1), RetentionPolicy.Ttl(RetentionClass.Ephemeral, opts));
    }
}
