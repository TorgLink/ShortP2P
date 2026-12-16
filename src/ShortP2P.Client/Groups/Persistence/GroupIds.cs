using ShortP2P.Client.Services;

namespace ShortP2P.Client.Groups.Persistence;

internal static class GroupIds
{
    public static string Canonical(string? networkId) =>
        ChatRepository.CanonicalPeerNetworkId(networkId);

    public static bool Equal(string? src, string? tgt) =>
        ChatRepository.PeerNetworkIdsEqual(src, tgt);

    public static string GuidKey(Guid id) => id.ToString("D");

    public static Guid ParseGuid(string value) => Guid.Parse(value);
}
