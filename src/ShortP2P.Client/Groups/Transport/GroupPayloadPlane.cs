namespace ShortP2P.Client.Groups.Transport;

/// <summary>
/// MSG / CR / TECH planes. Transport policy only — rights live in Actual State (data layer).
/// </summary>
public enum GroupPayloadPlane : byte
{
    Message = 1,
    ChangeRequest = 2,
    Tech = 3
}
