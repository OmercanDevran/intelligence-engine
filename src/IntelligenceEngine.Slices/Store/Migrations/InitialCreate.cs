using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IntelligenceEngine.Slices.Store.Migrations;

/// <inheritdoc />
public partial class InitialCreate : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Assets",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                Provider = table.Column<string>(type: "TEXT", maxLength: 256, nullable: false),
                ExternalId = table.Column<string>(type: "TEXT", maxLength: 512, nullable: false),
                Title = table.Column<string>(type: "TEXT", maxLength: 1024, nullable: false),
                Description = table.Column<string>(type: "TEXT", nullable: true),
                PublishedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                UpdatedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                ExpiresAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: true),
                RawMetadata = table.Column<string>(type: "TEXT", nullable: true),
                Enrichments = table.Column<string>(type: "TEXT", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Assets", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "AssetLinks",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                AssetId = table.Column<Guid>(type: "TEXT", nullable: false),
                Rel = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                Href = table.Column<string>(type: "TEXT", maxLength: 2048, nullable: false),
                Label = table.Column<string>(type: "TEXT", maxLength: 256, nullable: true),
                MediaType = table.Column<string>(type: "TEXT", maxLength: 128, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AssetLinks", x => x.Id);
                table.ForeignKey(
                    name: "FK_AssetLinks_Assets_AssetId",
                    column: x => x.AssetId,
                    principalTable: "Assets",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "AssetMedia",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                AssetId = table.Column<Guid>(type: "TEXT", nullable: false),
                MediaType = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                Url = table.Column<string>(type: "TEXT", maxLength: 2048, nullable: false),
                MimeType = table.Column<string>(type: "TEXT", maxLength: 128, nullable: true),
                FileSizeBytes = table.Column<long>(type: "INTEGER", nullable: true),
                Width = table.Column<int>(type: "INTEGER", nullable: true),
                Height = table.Column<int>(type: "INTEGER", nullable: true),
                DurationSeconds = table.Column<int>(type: "INTEGER", nullable: true),
                AltText = table.Column<string>(type: "TEXT", maxLength: 512, nullable: true),
                SortOrder = table.Column<int>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AssetMedia", x => x.Id);
                table.ForeignKey(
                    name: "FK_AssetMedia_Assets_AssetId",
                    column: x => x.AssetId,
                    principalTable: "Assets",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "AssetPeople",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                AssetId = table.Column<Guid>(type: "TEXT", nullable: false),
                Role = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                Name = table.Column<string>(type: "TEXT", maxLength: 256, nullable: false),
                ExternalId = table.Column<string>(type: "TEXT", maxLength: 512, nullable: true),
                ProfileUrl = table.Column<string>(type: "TEXT", maxLength: 2048, nullable: true),
                AvatarUrl = table.Column<string>(type: "TEXT", maxLength: 2048, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AssetPeople", x => x.Id);
                table.ForeignKey(
                    name: "FK_AssetPeople_Assets_AssetId",
                    column: x => x.AssetId,
                    principalTable: "Assets",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "SourceRecords",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                AssetId = table.Column<Guid>(type: "TEXT", nullable: false),
                Provider = table.Column<string>(type: "TEXT", maxLength: 256, nullable: false),
                RunId = table.Column<string>(type: "TEXT", maxLength: 256, nullable: true),
                FetchedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                SourceUrl = table.Column<string>(type: "TEXT", maxLength: 2048, nullable: true),
                ETag = table.Column<string>(type: "TEXT", maxLength: 256, nullable: true),
                Checksum = table.Column<string>(type: "TEXT", maxLength: 256, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_SourceRecords", x => x.Id);
                table.ForeignKey(
                    name: "FK_SourceRecords_Assets_AssetId",
                    column: x => x.AssetId,
                    principalTable: "Assets",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_AssetLinks_AssetId",
            table: "AssetLinks",
            column: "AssetId");

        migrationBuilder.CreateIndex(
            name: "IX_AssetMedia_AssetId",
            table: "AssetMedia",
            column: "AssetId");

        migrationBuilder.CreateIndex(
            name: "IX_AssetPeople_AssetId",
            table: "AssetPeople",
            column: "AssetId");

        migrationBuilder.CreateIndex(
            name: "IX_Assets_Provider_ExternalId",
            table: "Assets",
            columns: new[] { "Provider", "ExternalId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_SourceRecords_AssetId",
            table: "SourceRecords",
            column: "AssetId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "AssetLinks");
        migrationBuilder.DropTable(name: "AssetMedia");
        migrationBuilder.DropTable(name: "AssetPeople");
        migrationBuilder.DropTable(name: "SourceRecords");
        migrationBuilder.DropTable(name: "Assets");
    }
}
