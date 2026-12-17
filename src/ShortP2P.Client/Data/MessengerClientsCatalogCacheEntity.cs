using SQLite;

namespace ShortP2P.Client.Data;

/// <summary>
/// Persisted GET /clients directory snapshot for one local user.
/// TTL skips HTTP re-fetch until <see cref="ExpiresUtcTicks"/>.
/// </summary>
[Table("messenger_clients_catalog_cache")]
public sealed class MessengerClientsCatalogCacheEntity
{
    [PrimaryKey]
    public int UserId { get; set; }

    /// <summary>JSON array of <c>ClientPresenceDto</c> (merged directory).</summary>
    public string PayloadJson { get; set; } = "[]";

    public long FetchedUtcTicks { get; set; }

    public long ExpiresUtcTicks { get; set; }
}
