namespace ShortP2P.Client.Groups.Transport;

/// <summary>
/// Transparent put tag for server TTL. Missing tag → State on server (infra).
/// </summary>
public enum GroupRetentionClass : byte
{
    State = 0,
    Ephemeral = 1
}
