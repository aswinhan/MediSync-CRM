using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Modules.Organization.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialOrganizationSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "organization");

            migrationBuilder.CreateTable(
                name: "OrganizationProfiles",
                schema: "organization",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SalesforceProfileId = table.Column<string>(type: "varchar(18)", maxLength: 18, nullable: true),
                    LegalOrganizationName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    TaxIdEncrypted = table.Column<string>(type: "nvarchar(512)", maxLength: 512, nullable: false),
                    TaxIdLast4 = table.Column<string>(type: "nvarchar(4)", maxLength: 4, nullable: false),
                    TaxIdHash = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: false),
                    OrganizationNpi = table.Column<string>(type: "varchar(10)", maxLength: 10, nullable: true),
                    PrimaryContactName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    ServiceLocationCount = table.Column<int>(type: "int", nullable: false),
                    DirectServiceCount = table.Column<int>(type: "int", nullable: false),
                    AccreditingBodySummary = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    ProfileStatus = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    PsvStatus = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    SyncStatus = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    CompletionPercentage = table.Column<byte>(type: "tinyint", nullable: false),
                    NearestDocumentExpiryUtc = table.Column<DateOnly>(type: "date", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    DeletionReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    LastPublishedSnapshot = table.Column<string>(type: "json", nullable: true),
                    ProfileDocument = table.Column<string>(type: "json", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrganizationProfiles", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_OrganizationProfiles_LegalOrganizationName",
                schema: "organization",
                table: "OrganizationProfiles",
                column: "LegalOrganizationName");

            migrationBuilder.CreateIndex(
                name: "IX_OrganizationProfiles_NearestDocumentExpiryUtc",
                schema: "organization",
                table: "OrganizationProfiles",
                column: "NearestDocumentExpiryUtc");

            migrationBuilder.CreateIndex(
                name: "IX_OrganizationProfiles_OrganizationNpi",
                schema: "organization",
                table: "OrganizationProfiles",
                column: "OrganizationNpi");

            migrationBuilder.CreateIndex(
                name: "IX_OrganizationProfiles_TaxIdHash",
                schema: "organization",
                table: "OrganizationProfiles",
                column: "TaxIdHash");

            migrationBuilder.CreateIndex(
                name: "UX_OrganizationProfiles_SalesforceProfileId",
                schema: "organization",
                table: "OrganizationProfiles",
                column: "SalesforceProfileId",
                unique: true,
                filter: "[SalesforceProfileId] IS NOT NULL AND [IsDeleted] = 0");

            migrationBuilder.Sql(
                """
                CREATE JSON INDEX IX_OrganizationProfiles_DocumentJson
                ON organization.OrganizationProfiles (ProfileDocument)
                FOR ('$.AccreditationInfo.AccreditingBody', '$.ServiceLocations', '$.CredentialingContacts', '$.OrganizationDetails.Specialties')
                WITH (OPTIMIZE_FOR_ARRAY_SEARCH = ON, ONLINE = OFF);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                DROP INDEX IF EXISTS IX_OrganizationProfiles_DocumentJson ON organization.OrganizationProfiles;
                """);

            migrationBuilder.DropTable(
                name: "OrganizationProfiles",
                schema: "organization");
        }
    }
}
