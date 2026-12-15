using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Modules.Documents.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "documents");

            migrationBuilder.CreateTable(
                name: "CredentialingDocuments",
                schema: "documents",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OwnerEntityType = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    OwnerEntityId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ChildItemKey = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    UcDocumentType = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    DocumentCategory = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    FileName = table.Column<string>(type: "nvarchar(260)", maxLength: 260, nullable: false),
                    SizeBytes = table.Column<long>(type: "bigint", nullable: false),
                    Sha256Hash = table.Column<string>(type: "nchar(64)", fixedLength: true, maxLength: 64, nullable: false),
                    BlobPath = table.Column<string>(type: "nvarchar(512)", maxLength: 512, nullable: false),
                    ExpirationDate = table.Column<DateOnly>(type: "date", nullable: true),
                    DocumentStatus = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    SyncStatus = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    SalesforceContentVersionId = table.Column<string>(type: "varchar(18)", unicode: false, maxLength: 18, nullable: true),
                    UploadedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UploadedByEmail = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    IsSuperseded = table.Column<bool>(type: "bit", nullable: false),
                    SupersededById = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    DeletionReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CredentialingDocuments", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CredentialingDocuments_Expiration_Status",
                schema: "documents",
                table: "CredentialingDocuments",
                columns: new[] { "ExpirationDate", "DocumentStatus" });

            migrationBuilder.CreateIndex(
                name: "IX_CredentialingDocuments_Owner_Superseded",
                schema: "documents",
                table: "CredentialingDocuments",
                columns: new[] { "OwnerEntityType", "OwnerEntityId", "IsSuperseded" });

            migrationBuilder.CreateIndex(
                name: "IX_CredentialingDocuments_Vault_Filters",
                schema: "documents",
                table: "CredentialingDocuments",
                columns: new[] { "IsSuperseded", "DocumentCategory", "SyncStatus" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CredentialingDocuments",
                schema: "documents");
        }
    }
}
