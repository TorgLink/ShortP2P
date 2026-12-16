using Microsoft.EntityFrameworkCore;
using ShortP2P.MessengerServer.Persistence.Psql.Entities;

namespace ShortP2P.MessengerServer.Persistence.Psql;

public sealed class MessengerDbContext(DbContextOptions<MessengerDbContext> options) : DbContext(options)
{
    public DbSet<ChatRecord> Chats => Set<ChatRecord>();
    public DbSet<ChatRequestRecord> ChatRequests => Set<ChatRequestRecord>();
    public DbSet<ChatRequestInboxRecord> ChatRequestInboxes => Set<ChatRequestInboxRecord>();
    public DbSet<CryptoKeysRecord> CryptoKeys => Set<CryptoKeysRecord>();
    public DbSet<ClientStatusRecord> ClientStatuses => Set<ClientStatusRecord>();
    public DbSet<MessageRecord> Messages => Set<MessageRecord>();
    public DbSet<MessageInboxRecord> MessageInboxes => Set<MessageInboxRecord>();
    public DbSet<DeliveryTicketRecord> DeliveryTickets => Set<DeliveryTicketRecord>();
    public DbSet<BlobRecord> Blobs => Set<BlobRecord>();
    public DbSet<BlobChunkRecord> BlobChunks => Set<BlobChunkRecord>();
    public DbSet<BotToClientMessageRecord> BotToClientMessages => Set<BotToClientMessageRecord>();
    public DbSet<ClientToBotMessageRecord> ClientToBotMessages => Set<ClientToBotMessageRecord>();
    public DbSet<BotAccessLogRecord> BotAccessLogs => Set<BotAccessLogRecord>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<ChatRecord>(e =>
        {
            e.ToTable("chats");
            e.HasKey(x => x.ChatId);
            e.Property(x => x.ChatId).HasMaxLength(64);
            e.Property(x => x.NetworkIds).HasColumnType("jsonb");
        });

        modelBuilder.Entity<ChatRequestRecord>(e =>
        {
            e.ToTable("chat_requests");
            e.HasKey(x => x.RequestId);
            e.Property(x => x.RequestId).HasMaxLength(64);
            e.Property(x => x.RequesterNetworkId).HasMaxLength(64);
            e.Property(x => x.TargetNetworkId).HasMaxLength(64);
            e.HasIndex(x => x.TargetNetworkId);
            e.HasIndex(x => new { x.RequesterNetworkId, x.TargetNetworkId });
        });

        modelBuilder.Entity<ChatRequestInboxRecord>(e =>
        {
            e.ToTable("chat_request_inbox");
            e.HasKey(x => new { x.RequestId, x.DeviceId });
            e.Property(x => x.RequestId).HasMaxLength(64);
            e.Property(x => x.TargetNetworkId).HasMaxLength(64);
            e.Property(x => x.DeviceId).HasMaxLength(64);
            e.HasIndex(x => new { x.TargetNetworkId, x.DeviceId });
        });

        modelBuilder.Entity<CryptoKeysRecord>(e =>
        {
            e.ToTable("crypto_keys");
            e.HasKey(x => new { x.SrcNetworkId, x.TgtNetworkId });
            e.Property(x => x.SrcNetworkId).HasMaxLength(64);
            e.Property(x => x.TgtNetworkId).HasMaxLength(64);
        });

        modelBuilder.Entity<ClientStatusRecord>(e =>
        {
            e.ToTable("client_statuses");
            e.HasKey(x => new { x.NetworkId, x.DeviceId });
            e.Property(x => x.NetworkId).HasMaxLength(64);
            e.Property(x => x.DeviceId).HasMaxLength(64);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(32);
        });

        modelBuilder.Entity<MessageRecord>(e =>
        {
            e.ToTable("messages");
            e.HasKey(x => x.MessageId);
            e.Property(x => x.MessageId).HasMaxLength(128);
            e.Property(x => x.SrcNetworkId).HasMaxLength(64);
            e.Property(x => x.TgtNetworkId).HasMaxLength(64);
            e.Property(x => x.TgtNetworkIds).HasColumnType("jsonb");
            e.Property(x => x.RetentionClassCode).HasDefaultValue((byte)0);
            e.HasIndex(x => x.TgtNetworkId);
            e.HasIndex(x => x.SrcNetworkId);
            e.HasIndex(x => x.CreatedUtc);
            e.HasIndex(x => new { x.RetentionClassCode, x.CreatedUtc });
        });

        modelBuilder.Entity<MessageInboxRecord>(e =>
        {
            e.ToTable("message_inbox");
            e.HasKey(x => new { x.MessageId, x.DeviceId });
            e.Property(x => x.MessageId).HasMaxLength(128);
            e.Property(x => x.TgtNetworkId).HasMaxLength(64);
            e.Property(x => x.DeviceId).HasMaxLength(64);
            e.HasIndex(x => new { x.TgtNetworkId, x.DeviceId });
        });

        modelBuilder.Entity<DeliveryTicketRecord>(e =>
        {
            e.ToTable("delivery_tickets");
            e.HasKey(x => x.MessageId);
            e.Property(x => x.MessageId).HasMaxLength(128);
        });

        modelBuilder.Entity<BlobRecord>(e =>
        {
            e.ToTable("blobs");
            e.HasKey(x => x.BlobId);
            e.Property(x => x.BlobId).HasMaxLength(128);
            e.Property(x => x.SrcNetworkId).HasMaxLength(64);
            e.Property(x => x.TgtNetworkId).HasMaxLength(64);
            e.Property(x => x.Ciphertext).HasColumnType("bytea");
            e.Property(x => x.RetentionClassCode).HasDefaultValue((byte)0);
            e.HasIndex(x => x.CreatedUtc);
            e.HasIndex(x => x.TgtNetworkId);
            e.HasIndex(x => new { x.RetentionClassCode, x.CreatedUtc });
        });

        modelBuilder.Entity<BlobChunkRecord>(e =>
        {
            e.ToTable("blob_chunks");
            e.HasKey(x => new { x.BlobId, x.ChunkIndex });
            e.Property(x => x.BlobId).HasMaxLength(128);
            e.Property(x => x.SrcNetworkId).HasMaxLength(64);
            e.Property(x => x.TgtNetworkId).HasMaxLength(64);
            e.Property(x => x.Ciphertext).HasColumnType("bytea");
            e.Property(x => x.RetentionClassCode).HasDefaultValue((byte)0);
            e.HasIndex(x => x.CreatedUtc);
            e.HasIndex(x => new { x.RetentionClassCode, x.CreatedUtc });
        });

        modelBuilder.Entity<BotToClientMessageRecord>(e =>
        {
            e.ToTable("bot_to_client_messages");
            e.HasKey(x => x.MessageId);
            e.Property(x => x.MessageId).HasMaxLength(128);
            e.Property(x => x.BotNetworkId).HasMaxLength(64);
            e.Property(x => x.ClientNetworkId).HasMaxLength(64);
            e.Property(x => x.CorrelationId).HasMaxLength(32);
            e.HasIndex(x => x.ClientNetworkId);
            e.HasIndex(x => x.BotNetworkId);
            e.HasIndex(x => x.CreatedUtc);
        });

        modelBuilder.Entity<ClientToBotMessageRecord>(e =>
        {
            e.ToTable("client_to_bot_messages");
            e.HasKey(x => x.MessageId);
            e.Property(x => x.MessageId).HasMaxLength(128);
            e.Property(x => x.ClientNetworkId).HasMaxLength(64);
            e.Property(x => x.BotNetworkId).HasMaxLength(64);
            e.Property(x => x.CorrelationId).HasMaxLength(32);
            e.HasIndex(x => x.BotNetworkId);
            e.HasIndex(x => x.CreatedUtc);
        });

        modelBuilder.Entity<BotAccessLogRecord>(e =>
        {
            e.ToTable("bot_access_log");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedOnAdd();
            e.Property(x => x.NetworkId).HasMaxLength(64);
            e.Property(x => x.BotName).HasMaxLength(256);
            e.Property(x => x.Operation).HasMaxLength(64);
            e.Property(x => x.Outcome).HasMaxLength(64);
            e.Property(x => x.Detail).HasMaxLength(1024);
            e.HasIndex(x => x.AtUtc);
            e.HasIndex(x => x.NetworkId);
        });
    }
}
