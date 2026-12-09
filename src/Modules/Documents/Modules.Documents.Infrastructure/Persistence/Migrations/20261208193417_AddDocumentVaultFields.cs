using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Modules.Documents.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddDocumentVaultFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "DocumentCategory",
                schema: "documents",
                table: "CredentialingDocuments",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "SalesforceContentVersionId",
                schema: "documents",
                table: "CredentialingDocuments",
                type: "varchar(18)",
                unicode: false,
                maxLength: 18,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SyncStatus",
                schema: "documents",
                table: "CredentialingDocuments",
                type: "nvarchar(24)",
                maxLength: 24,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "UploadedByEmail",
                schema: "documents",
                table: "CredentialingDocuments",
                type: "nvarchar(256)",
                maxLength: 256,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<Guid>(
                name: "UploadedByUserId",
                schema: "documents",
                table: "CredentialingDocuments",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.CreateIndex(
                name: "IX_CredentialingDocuments_Vault_Filters",
                schema: "documents",
                table: "CredentialingDocuments",
                columns: new[] { "IsSuperseded", "DocumentCategory", "SyncStatus" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_CredentialingDocuments_Vault_Filters",
                schema: "documents",
                table: "CredentialingDocuments");

            migrationBuilder.DropColumn(
                name: "DocumentCategory",
                schema: "documents",
                table: "CredentialingDocuments");

            migrationBuilder.DropColumn(
                name: "SalesforceContentVersionId",
                schema: "documents",
                table: "CredentialingDocuments");

            migrationBuilder.DropColumn(
                name: "SyncStatus",
                schema: "documents",
                table: "CredentialingDocuments");

            migrationBuilder.DropColumn(
                name: "UploadedByEmail",
                schema: "documents",
                table: "CredentialingDocuments");

            migrationBuilder.DropColumn(
                name: "UploadedByUserId",
                schema: "documents",
                table: "CredentialingDocuments");
        }
    }
}
