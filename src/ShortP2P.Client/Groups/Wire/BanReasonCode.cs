namespace ShortP2P.Client.Groups.Wire;

/// <summary>Closed ban reason list (wire uint8). New bans require 1–15; 0 is legacy/absent only.</summary>
public enum BanReasonCode : byte
{
    Unspecified = 0,
    Misconduct = 1,
    Insult = 2,
    Profanity = 3,
    Scam = 4,
    Pornography = 5,
    Violence = 6,
    Spam = 7,
    Ads = 8,
    Harassment = 9,
    Impersonation = 10,
    Privacy = 11,
    Illegal = 12,
    Compromised = 13,
    MeshAbuse = 14,
    Other = 15
}
