namespace ShortP2P.MessengerServer.Contracts.Dtos.Calls;

/// <summary>Voice bitrate policy for one call.</summary>
public enum CallRatePolicy
{
    /// <summary>Fixed at the 6 kbit/s lower bound.</summary>
    UltraEconomy = 0,

    /// <summary>Symmetric dynamic rate within 6–12 kbit/s.</summary>
    Dynamic = 1
}
