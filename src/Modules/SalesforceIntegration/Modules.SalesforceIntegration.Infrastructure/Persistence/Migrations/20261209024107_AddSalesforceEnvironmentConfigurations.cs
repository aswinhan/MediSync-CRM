using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Modules.SalesforceIntegration.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddSalesforceEnvironmentConfigurations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "EnvironmentConfigurations",
                schema: "salesforce",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EnvironmentKey = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    DisplayName = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    BaseUrl = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    TokenUrl = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    ApiVersion = table.Column<string>(type: "varchar(16)", maxLength: 16, nullable: false, defaultValue: "v59.0"),
                    ClientId = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    ClientSecretEncrypted = table.Column<string>(type: "nvarchar(1024)", maxLength: 1024, nullable: true),
                    IntegrationUsername = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    IsActiveEnvironment = table.Column<bool>(type: "bit", nullable: false),
                    LastConnectionTestUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastConnectionTestSucceeded = table.Column<bool>(type: "bit", nullable: true),
                    LastCatalogSyncUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ActiveServiceListingCount = table.Column<int>(type: "int", nullable: false),
                    ModifiedBy = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    ModifiedOnUtc = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EnvironmentConfigurations", x => x.Id);
                });

            migrationBuilder.InsertData(
                schema: "salesforce",
                table: "EnvironmentConfigurations",
                columns: new[] { "Id", "ActiveServiceListingCount", "ApiVersion", "BaseUrl", "ClientId", "ClientSecretEncrypted", "DisplayName", "EnvironmentKey", "IntegrationUsername", "IsActiveEnvironment", "LastCatalogSyncUtc", "LastConnectionTestSucceeded", "LastConnectionTestUtc", "ModifiedBy", "ModifiedOnUtc", "TokenUrl" },
                values: new object[,]
                {
                    { new Guid("22222222-0001-0001-0001-000000000001"), 0, "v59.0", "https://mdhhs--sit.sandbox.my.salesforce.com", "", null, "SIT Sandbox", "SIT", "", true, null, null, null, null, null, "https://mdhhs--sit.sandbox.my.salesforce.com/services/oauth2/token" },
                    { new Guid("22222222-0001-0001-0001-000000000002"), 0, "v59.0", "https://mdhhs--uat.sandbox.my.salesforce.com", "", null, "UAT Sandbox", "UAT", "", false, null, null, null, null, null, "https://mdhhs--uat.sandbox.my.salesforce.com/services/oauth2/token" },
                    { new Guid("22222222-0001-0001-0001-000000000003"), 0, "v59.0", "https://mdhhs--training.sandbox.my.salesforce.com", "", null, "Training", "Training", "", false, null, null, null, null, null, "https://mdhhs--training.sandbox.my.salesforce.com/services/oauth2/token" },
                    { new Guid("22222222-0001-0001-0001-000000000004"), 0, "v59.0", "https://mdhhs.my.salesforce.com", "", null, "Production", "Prod", "", false, null, null, null, null, null, "https://mdhhs.my.salesforce.com/services/oauth2/token" }
                });

            migrationBuilder.CreateIndex(
                name: "UX_EnvironmentConfigurations_EnvironmentKey",
                schema: "salesforce",
                table: "EnvironmentConfigurations",
                column: "EnvironmentKey",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "EnvironmentConfigurations",
                schema: "salesforce");
        }
    }
}
