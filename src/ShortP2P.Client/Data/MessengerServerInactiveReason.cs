namespace ShortP2P.Client.Data;

/// <summary>Why a messenger server is inactive. Used to decide auto-recovery.</summary>
public enum MessengerServerInactiveReason
{
    /// <summary>Server is active, or inactive for a reason that does not need a special tag.</summary>
    None = 0,

    /// <summary>User turned the server off. Auto recheck must not turn it back on.</summary>
    Manual = 1,

    /// <summary>Client marked the server inactive after a network / reachability failure.</summary>
    Network = 2
}
