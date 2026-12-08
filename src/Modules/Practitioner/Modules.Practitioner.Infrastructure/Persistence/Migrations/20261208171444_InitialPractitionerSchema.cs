using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Modules.Practitioner.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialPractitionerSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "practitioner");

            migrationBuilder.CreateTable(
                name: "PractitionerProfiles",
                schema: "practitioner",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SalesforceProfileId = table.Column<string>(type: "varchar(18)", maxLength: 18, nullable: true),
                    DisplayName = table.Column<string>(type: "nvarchar(220)", maxLength: 220, nullable: false),
                    TaxIdEncrypted = table.Column<string>(type: "nvarchar(512)", maxLength: 512, nullable: false),
                    TaxIdLast4 = table.Column<string>(type: "nvarchar(4)", maxLength: 4, nullable: false),
                    TaxIdHash = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: false),
                    NpiNumber = table.Column<string>(type: "varchar(10)", maxLength: 10, nullable: true),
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
                    table.PrimaryKey("PK_PractitionerProfiles", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PractitionerProfiles_NearestDocumentExpiryUtc",
                schema: "practitioner",
                table: "PractitionerProfiles",
                column: "NearestDocumentExpiryUtc");

            migrationBuilder.CreateIndex(
                name: "IX_PractitionerProfiles_NpiNumber",
                schema: "practitioner",
                table: "PractitionerProfiles",
                column: "NpiNumber");

            migrationBuilder.CreateIndex(
                name: "IX_PractitionerProfiles_TaxIdHash",
                schema: "practitioner",
                table: "PractitionerProfiles",
                column: "TaxIdHash");

            migrationBuilder.CreateIndex(
                name: "UX_PractitionerProfiles_SalesforceProfileId",
                schema: "practitioner",
                table: "PractitionerProfiles",
                column: "SalesforceProfileId",
                unique: true,
                filter: "[SalesforceProfileId] IS NOT NULL AND [IsDeleted] = 0");

            migrationBuilder.Sql(
                """
                CREATE JSON INDEX IX_PractitionerProfiles_DocumentJson
                ON practitioner.PractitionerProfiles (ProfileDocument)
                FOR ('$.ProfessionalBackground.Specialties', '$.LicensesAndCertifications', '$.PsvDetails.LaraLicenseType', '$.OfficeAddress.County')
                WITH (OPTIMIZE_FOR_ARRAY_SEARCH = ON, ONLINE = OFF);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                DROP INDEX IF EXISTS IX_PractitionerProfiles_DocumentJson ON practitioner.PractitionerProfiles;
                """);

            migrationBuilder.DropTable(
                name: "PractitionerProfiles",
                schema: "practitioner");
        }
    }
}
