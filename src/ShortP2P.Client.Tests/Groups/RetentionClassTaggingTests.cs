using ShortP2P.Client.Groups.Retention;
using ShortP2P.Client.Groups.Wire;
using ShortP2P.MessengerServer.Contracts;
using ShortP2P.MessengerServer.Contracts.Dtos;

namespace ShortP2P.Client.Tests.Groups;

public class RetentionClassTaggingTests
{
    [Fact]
    public void Defaults_and_message_kinds()
    {
        Assert.Equal(RetentionClass.State, RetentionClassTagging.ForChangeRequest);
        Assert.Equal(RetentionClass.Ephemeral, RetentionClassTagging.ForGroupMessage(GroupMsgKind.Add));
        Assert.Equal(RetentionClass.State, RetentionClassTagging.ResolveOrDefault(null));
        Assert.Equal(RetentionClass.Ephemeral, RetentionClassTagging.ResolveOrDefault(RetentionClass.Ephemeral));
    }

    [Fact]
    public void WithRetentionClass_copies_dto()
    {
        var src = new MessageDto
        {
            MessageId = "m1",
            SrcNetworkId = "a",
            TgtNetworkId = "b",
            CreatedUtc = DateTime.UtcNow,
            UpdatedUtc = DateTime.UtcNow,
            EncryptedDataBase64 = "YQ=="
        };
        var tagged = RetentionClassTagging.WithRetentionClass(src, RetentionClass.Ephemeral);
        Assert.Equal((byte)RetentionClass.Ephemeral, tagged.RetentionClass);
        Assert.Equal(src.MessageId, tagged.MessageId);
        Assert.Null(src.RetentionClass);
    }
}
