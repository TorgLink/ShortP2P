namespace ShortP2P.MessengerServer.Contracts.Dtos;

/// <summary>Server-side admission status for a NetworkId in a group (TRL-102).</summary>
public enum GroupAdmissionStatusDto : byte
{
    Pending = 0,
    Active = 1,
    Banned = 2
}
