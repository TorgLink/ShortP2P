namespace ShortP2P.MessengerServer.Contracts.Dtos.Calls;

/// <summary>Transport mode of an experimental voice call.</summary>
public enum CallMode
{
    /// <summary>Reserved for the future direct one-hop path; not served by the prototype server.</summary>
    P2P = 0,

    /// <summary>Signaling and media both go through the server relay.</summary>
    Server = 1
}
