using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ShortP2P.MessengerServer.Persistence.Psql.Migrations;

[DbContext(typeof(MessengerDbContext))]
[Migration("20261215180000_AddRetentionClassAndMultiTarget")]
public partial class AddRetentionClassAndMultiTarget : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<byte>(
            name: "RetentionClassCode",
            table: "messages",
            type: "smallint",
            nullable: false,
            defaultValue: (byte)0);

        migrationBuilder.AddColumn<string>(
            name: "TgtNetworkIds",
            table: "messages",
            type: "jsonb",
            nullable: false,
            defaultValueSql: "'[]'::jsonb");

        migrationBuilder.CreateIndex(
            name: "IX_messages_RetentionClassCode_CreatedUtc",
            table: "messages",
            columns: new[] { "RetentionClassCode", "CreatedUtc" });

        migrationBuilder.AddColumn<byte>(
            name: "RetentionClassCode",
            table: "blobs",
            type: "smallint",
            nullable: false,
            defaultValue: (byte)0);

        migrationBuilder.CreateIndex(
            name: "IX_blobs_RetentionClassCode_CreatedUtc",
            table: "blobs",
            columns: new[] { "RetentionClassCode", "CreatedUtc" });

        migrationBuilder.AddColumn<byte>(
            name: "RetentionClassCode",
            table: "blob_chunks",
            type: "smallint",
            nullable: false,
            defaultValue: (byte)0);

        migrationBuilder.CreateIndex(
            name: "IX_blob_chunks_RetentionClassCode_CreatedUtc",
            table: "blob_chunks",
            columns: new[] { "RetentionClassCode", "CreatedUtc" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_blob_chunks_RetentionClassCode_CreatedUtc",
            table: "blob_chunks");
        migrationBuilder.DropColumn(name: "RetentionClassCode", table: "blob_chunks");

        migrationBuilder.DropIndex(
            name: "IX_blobs_RetentionClassCode_CreatedUtc",
            table: "blobs");
        migrationBuilder.DropColumn(name: "RetentionClassCode", table: "blobs");

        migrationBuilder.DropIndex(
            name: "IX_messages_RetentionClassCode_CreatedUtc",
            table: "messages");
        migrationBuilder.DropColumn(name: "TgtNetworkIds", table: "messages");
        migrationBuilder.DropColumn(name: "RetentionClassCode", table: "messages");
    }
}
