using System.Text.Json;
using ShortP2P.Client.Groups.Models;

namespace ShortP2P.Client.Groups.Data;

internal static class GroupJson
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false
    };

    public static string SerializeAttachmentPolicy(AttachmentPolicy policy) =>
        JsonSerializer.Serialize(policy, Options);

    public static AttachmentPolicy DeserializeAttachmentPolicy(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return AttachmentPolicy.CreateDefault();
        try
        {
            return JsonSerializer.Deserialize<AttachmentPolicy>(json, Options) ?? AttachmentPolicy.CreateDefault();
        }
        catch
        {
            return AttachmentPolicy.CreateDefault();
        }
    }

    public static string SerializeChangeData(GroupChangeData data) =>
        JsonSerializer.Serialize(data, Options);

    public static GroupChangeData DeserializeChangeData(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return new GroupChangeData();
        try
        {
            return JsonSerializer.Deserialize<GroupChangeData>(json, Options) ?? new GroupChangeData();
        }
        catch
        {
            return new GroupChangeData();
        }
    }
}
