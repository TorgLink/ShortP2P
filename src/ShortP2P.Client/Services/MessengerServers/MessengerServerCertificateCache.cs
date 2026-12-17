using ShortP2P.Client.Data;

namespace ShortP2P.Client.Services.MessengerServers;

/// <summary>
/// Client cache of successfully verified messenger-server certificate fingerprints.
/// Backed by <see cref="IMessengerServerCertificateCacheStore"/> (SQLite in production).
/// TTL skips repeated <c>GET /server/certificate</c>; a fingerprint that does not match the
/// pinned value is never stored as trusted and never treated as an automatic key rotation.
/// </summary>
public sealed class MessengerServerCertificateCache
{
    public static readonly TimeSpan Ttl = TimeSpan.FromHours(1);

    /// <summary>
    /// How many consecutive observations of the same alien fingerprint are required before
    /// the client treats the change as a confirmed trust threat (still never accepts the new pin).
    /// </summary>
    public const int SuspiciousChangeConfirmations = 2;

    private readonly IMessengerServerCertificateCacheStore _store;
    private readonly SemaphoreSlim _gate = new(1, 1);

    public MessengerServerCertificateCache(IMessengerServerCertificateCacheStore store)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
    }

    /// <summary>
    /// Returns true when a recent successful verify for <paramref name="serverId"/> still
    /// matches the current pin (cache hit — no HTTP needed).
    /// </summary>
    public async Task<(bool hit, string cachedFingerprint)> TryGetValidAsync(
        int serverId,
        string pinnedFingerprint,
        DateTime utcNow,
        CancellationToken cancellationToken = default)
    {
        var pin = MessengerServerConnection.NormalizeFingerprint(pinnedFingerprint);
        if (pin.Length == 0)
            return (false, "");

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var row = await _store.GetAsync(serverId, cancellationToken).ConfigureAwait(false);
            if (row == null)
                return (false, "");

            if (row.ExpiresUtcTicks <= 0 ||
                string.IsNullOrWhiteSpace(row.FingerprintSha256) ||
                utcNow.Ticks >= row.ExpiresUtcTicks)
            {
                if (row.ExpiresUtcTicks > 0 || !string.IsNullOrWhiteSpace(row.FingerprintSha256))
                {
                    ClearSuccessFields(row);
                    await PersistOrDeleteAsync(row, cancellationToken).ConfigureAwait(false);
                }

                return (false, "");
            }

            // Pin changed under us (re-trust / edit) — stale cache must not satisfy EnsureReady.
            if (!MessengerServerConnection.FingerprintsEqual(row.FingerprintSha256, pin))
            {
                ClearSuccessFields(row);
                await PersistOrDeleteAsync(row, cancellationToken).ConfigureAwait(false);
                return (false, "");
            }

            return (true, row.FingerprintSha256);
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Stores a pin-matching verify result. Never call with a fingerprint that differs from the pin.</summary>
    public async Task StoreVerifiedMatchAsync(
        int serverId,
        string fingerprintSha256,
        DateTime utcNow,
        CancellationToken cancellationToken = default)
    {
        var fp = MessengerServerConnection.NormalizeFingerprint(fingerprintSha256);
        if (fp.Length == 0 || serverId <= 0)
            return;

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var row = await _store.GetAsync(serverId, cancellationToken).ConfigureAwait(false)
                      ?? new MessengerServerCertificateCacheEntity { ServerId = serverId };

            row.FingerprintSha256 = fp;
            row.ExpiresUtcTicks = utcNow.Add(Ttl).Ticks;
            // Successful match clears any pending spoofing observations.
            ClearSuspiciousFields(row);
            await _store.UpsertAsync(row, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task InvalidateAsync(int serverId, CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var row = await _store.GetAsync(serverId, cancellationToken).ConfigureAwait(false);
            if (row == null)
                return;

            ClearSuccessFields(row);
            await PersistOrDeleteAsync(row, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>
    /// Records a fingerprint that does not match the pin. Never promotes it into the success cache.
    /// Returns true when the same alien fingerprint has been seen
    /// <see cref="SuspiciousChangeConfirmations"/> times in a row (confirmed suspicious change).
    /// </summary>
    public async Task<(bool confirmed, int observationCount)> RecordSuspiciousFingerprintChangeAsync(
        int serverId,
        string pinnedFingerprint,
        string observedFingerprint,
        DateTime utcNow,
        CancellationToken cancellationToken = default)
    {
        var pin = MessengerServerConnection.NormalizeFingerprint(pinnedFingerprint);
        var observed = MessengerServerConnection.NormalizeFingerprint(observedFingerprint);

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var row = await _store.GetAsync(serverId, cancellationToken).ConfigureAwait(false)
                      ?? new MessengerServerCertificateCacheEntity { ServerId = serverId };

            // Immediate clear of success cache on pin mismatch.
            ClearSuccessFields(row);

            if (observed.Length == 0)
            {
                ClearSuspiciousFields(row);
                await PersistOrDeleteAsync(row, cancellationToken).ConfigureAwait(false);
                return (true, 1);
            }

            var sameAlien = MessengerServerConnection.FingerprintsEqual(
                row.SuspiciousObservedFingerprint, observed);
            var samePin = MessengerServerConnection.FingerprintsEqual(
                row.SuspiciousPinnedFingerprint, pin);

            if (sameAlien && samePin && row.SuspiciousCount > 0)
            {
                row.SuspiciousCount++;
                row.SuspiciousLastUtcTicks = utcNow.Ticks;
            }
            else
            {
                row.SuspiciousPinnedFingerprint = pin;
                row.SuspiciousObservedFingerprint = observed;
                row.SuspiciousCount = 1;
                row.SuspiciousFirstUtcTicks = utcNow.Ticks;
                row.SuspiciousLastUtcTicks = utcNow.Ticks;
            }

            await _store.UpsertAsync(row, cancellationToken).ConfigureAwait(false);
            var count = row.SuspiciousCount;
            return (count >= SuspiciousChangeConfirmations, count);
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task PersistOrDeleteAsync(
        MessengerServerCertificateCacheEntity row,
        CancellationToken cancellationToken)
    {
        if (IsEmpty(row))
            await _store.DeleteAsync(row.ServerId, cancellationToken).ConfigureAwait(false);
        else
            await _store.UpsertAsync(row, cancellationToken).ConfigureAwait(false);
    }

    private static bool IsEmpty(MessengerServerCertificateCacheEntity row) =>
        string.IsNullOrWhiteSpace(row.FingerprintSha256) &&
        row.ExpiresUtcTicks <= 0 &&
        row.SuspiciousCount <= 0 &&
        string.IsNullOrWhiteSpace(row.SuspiciousObservedFingerprint);

    private static void ClearSuccessFields(MessengerServerCertificateCacheEntity row)
    {
        row.FingerprintSha256 = "";
        row.ExpiresUtcTicks = 0;
    }

    private static void ClearSuspiciousFields(MessengerServerCertificateCacheEntity row)
    {
        row.SuspiciousPinnedFingerprint = "";
        row.SuspiciousObservedFingerprint = "";
        row.SuspiciousCount = 0;
        row.SuspiciousFirstUtcTicks = 0;
        row.SuspiciousLastUtcTicks = 0;
    }
}
