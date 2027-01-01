namespace ShortP2P.MessengerServer.Contracts.Dtos.Calls;

/// <summary>Lifecycle state of an in-memory voice call.</summary>
public enum CallState
{
    Invited = 0,
    Accepted = 1,
    Rejected = 2,
    Ended = 3,
    Failed = 4
}
