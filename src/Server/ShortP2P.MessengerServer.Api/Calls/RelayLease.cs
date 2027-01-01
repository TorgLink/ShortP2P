namespace ShortP2P.MessengerServer.Api.Calls;

/// <summary>Call-scoped relay token and participant slot assigned by the relay hub.</summary>
public sealed record RelayLease(string TokenHex, int Slot);
