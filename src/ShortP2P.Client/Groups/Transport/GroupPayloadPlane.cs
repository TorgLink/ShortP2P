namespace ShortP2P.Client.Groups.Transport;

/// <summary>
/// TLP-1 §13.2: MSG / CR / TECH planes. Transport policy only — rights live in Actual State (data layer).
/// </summary>
public enum GroupPayloadPlane : byte
{
    Msg = 1,
    Cr = 2,
    Tech = 3
}
