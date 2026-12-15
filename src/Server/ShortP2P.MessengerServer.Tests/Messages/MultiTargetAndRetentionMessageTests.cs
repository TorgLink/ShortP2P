using ShortP2P.MessengerServer.Domain;
using ShortP2P.MessengerServer.Tests.Fakes;
using ShortP2P.MessengerServer.UseCases.Messages;

namespace ShortP2P.MessengerServer.Tests.Messages;

public class MultiTargetAndRetentionMessageTests
{
    [Fact]
    public async Task SendMessage_MultiTarget_FansOutToAllTargetDevices()
    {
        var h = new TestHarness();
        await h.Stores.StatusesRepo.UpsertAsync(new ClientStatuses
        {
            NetworkId = "bob",
            DeviceId = TestIds.DeviceB,
            Status = ClientOnlineStatus.Online,
            CreatedAtUtc = TestHarness.T0
        });
        await h.Stores.StatusesRepo.UpsertAsync(new ClientStatuses
        {
            NetworkId = "carol",
            DeviceId = "device-carol",
            Status = ClientOnlineStatus.Online,
            CreatedAtUtc = TestHarness.T0
        });

        var message = new Message
        {
            MessageId = "m-multi",
            SrcNetworkId = "alice",
            TgtNetworkId = "bob",
            TgtNetworkIds = ["bob", "carol"],
            CreatedUtc = TestHarness.T0,
            UpdatedUtc = TestHarness.T0,
            EncryptedDataBase64 = "Y2lwaGVy",
            RetentionClass = RetentionClass.Ephemeral
        };

        await h.SendMessage().ExecuteAsync(new SendMessageCommand(message));

        Assert.True(h.Stores.MessageInboxes.ContainsKey(("m-multi", TestIds.DeviceB)));
        Assert.True(h.Stores.MessageInboxes.ContainsKey(("m-multi", "device-carol")));
        Assert.Equal(RetentionClass.Ephemeral, h.Stores.Messages["m-multi"].RetentionClass);
        Assert.Equal(2, h.Stores.Messages["m-multi"].ResolveTargetNetworkIds().Count);
    }

    [Fact]
    public async Task RetentionPurge_RemovesEphemeralAfterOneDay_KeepsState()
    {
        var h = new TestHarness();
        var created = TestHarness.T0;

        await h.Stores.MessagesRepo.AddAsync(new Message
        {
            MessageId = "state",
            SrcNetworkId = "a",
            TgtNetworkId = "b",
            CreatedUtc = created,
            UpdatedUtc = created,
            EncryptedDataBase64 = "Y2lwaGVy",
            RetentionClass = RetentionClass.State
        });
        await h.Stores.MessagesRepo.AddAsync(new Message
        {
            MessageId = "eph",
            SrcNetworkId = "a",
            TgtNetworkId = "b",
            CreatedUtc = created,
            UpdatedUtc = created,
            EncryptedDataBase64 = "Y2lwaGVy",
            RetentionClass = RetentionClass.Ephemeral
        });

        // Cutoffs are exclusive lower bounds on CreatedUtc: State must stay (created >= stateCutoff),
        // Ephemeral must go (created < ephemeralCutoff).
        var stateCutoff = created;
        var ephemeralCutoff = created.AddSeconds(1);

        await h.Stores.MessagesRepo.RemoveExpiredByRetentionAsync(stateCutoff, ephemeralCutoff);

        Assert.True(h.Stores.Messages.ContainsKey("state"));
        Assert.False(h.Stores.Messages.ContainsKey("eph"));
    }

    [Fact]
    public async Task SendMessage_MissingRetentionClass_DefaultsToState()
    {
        var h = new TestHarness();
        var message = new Message
        {
            MessageId = "m-default",
            SrcNetworkId = "alice",
            TgtNetworkId = "bob",
            CreatedUtc = TestHarness.T0,
            UpdatedUtc = TestHarness.T0,
            EncryptedDataBase64 = "Y2lwaGVy"
        };

        await h.SendMessage().ExecuteAsync(new SendMessageCommand(message));

        Assert.Equal(RetentionClass.State, h.Stores.Messages["m-default"].RetentionClass);
    }
}
