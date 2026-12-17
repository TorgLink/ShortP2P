using SQLite;

namespace ShortP2P.Client.Data;

/// <summary>Local Actual State group row (not a 1:1 <see cref="ChatEntity"/>).</summary>
[Table("groups")]
public sealed class GroupEntity
{
    /// <summary>Group GUID as 32-char hex (N format).</summary>
    [PrimaryKey]
    public string GroupId { get; set; } = "";

    [Indexed]
    public int UserId { get; set; }

    public string Name { get; set; } = "";

    public string? Description { get; set; }

    public string OwnerNetworkId { get; set; } = "";

    public bool AllowPhoto { get; set; } = true;

    public bool AllowVideo { get; set; } = true;

    public bool AllowVoice { get; set; } = true;

    public bool AllowOtherBinary { get; set; } = true;

    public int MaxPhotoBytes { get; set; } = 100 * 1024;

    public int MaxVideoBytes { get; set; } = 1 * 1024 * 1024;

    public int MaxVoiceBytes { get; set; } = 90 * 1024;

    public int MaxOtherBinaryBytes { get; set; } = 5 * 1024 * 1024;

    public long CreatedUtcTicks { get; set; }

    [Indexed]
    public long UpdatedUtcTicks { get; set; }
}
