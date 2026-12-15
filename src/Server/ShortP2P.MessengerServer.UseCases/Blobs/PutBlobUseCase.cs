using ShortP2P.MessengerServer.Contracts;
using ShortP2P.MessengerServer.Domain;
using ShortP2P.MessengerServer.UseCases.Abstractions;
using ShortP2P.MessengerServer.UseCases.Retention;

namespace ShortP2P.MessengerServer.UseCases.Blobs;

public sealed class PutBlobUseCase(IBlobRepository blobs, IClock clock)
{
    /// <summary>Same ceiling as <see cref="BlobLimits.MaxCiphertextBytes"/>.</summary>
    public const int MaxCiphertextBytes = BlobLimits.MaxCiphertextBytes;

    public async Task ExecuteAsync(PutBlobCommand command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        var blobId = command.BlobId.Trim();
        var src = command.SrcNetworkId.Trim();
        var tgt = command.TgtNetworkId.Trim();
        var ciphertext = command.Ciphertext ?? [];

        if (ciphertext.Length == 0)
            throw UseCaseException.Validation("Ciphertext is required.");
        if (ciphertext.Length > MaxCiphertextBytes)
        {
            throw UseCaseException.Validation(
                $"Ciphertext exceeds the maximum of {MaxCiphertextBytes} bytes.");
        }

        var existing = await blobs.FindByIdAsync(blobId, cancellationToken).ConfigureAwait(false);
        if (existing != null)
        {
            if (string.Equals(existing.SrcNetworkId, src, StringComparison.Ordinal) &&
                string.Equals(existing.TgtNetworkId, tgt, StringComparison.Ordinal))
                return;

            throw UseCaseException.Conflict("A blob with this id already exists.");
        }

        // Feed attachment bodies are Ephemeral (§2 №43). Explicit tag wins; missing → Ephemeral for blobs.
        var retention = command.RetentionClass is null
            ? RetentionClass.Ephemeral
            : RetentionPolicy.Normalize(command.RetentionClass);

        var now = clock.UtcNow;
        await blobs.AddAsync(
            new Blob
            {
                BlobId = blobId,
                SrcNetworkId = src,
                TgtNetworkId = tgt,
                Ciphertext = ciphertext,
                SizeBytes = ciphertext.Length,
                CreatedUtc = now,
                RetentionClass = retention
            },
            cancellationToken).ConfigureAwait(false);
    }
}
