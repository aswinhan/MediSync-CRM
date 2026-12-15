using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Modules.SalesforceIntegration.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "salesforce");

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
                    IntegrationPasswordEncrypted = table.Column<string>(type: "nvarchar(1024)", maxLength: 1024, nullable: true),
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

            migrationBuilder.CreateTable(
                name: "EnvironmentStates",
                schema: "salesforce",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ActiveEnvironment = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    ApiVersion = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    LastServiceListingRefreshUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CachedServiceListingCount = table.Column<int>(type: "int", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EnvironmentStates", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "MasterPicklistItems",
                schema: "salesforce",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Category = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    Code = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: false),
                    Label = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    SubCategoryOrOrg = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MasterPicklistItems", x => x.Id);
                });

            migrationBuilder.InsertData(
                schema: "salesforce",
                table: "EnvironmentConfigurations",
                columns: new[] { "Id", "ActiveServiceListingCount", "ApiVersion", "BaseUrl", "ClientId", "ClientSecretEncrypted", "DisplayName", "EnvironmentKey", "IntegrationPasswordEncrypted", "IntegrationUsername", "IsActiveEnvironment", "LastCatalogSyncUtc", "LastConnectionTestSucceeded", "LastConnectionTestUtc", "ModifiedBy", "ModifiedOnUtc", "TokenUrl" },
                values: new object[] { new Guid("22222222-0001-0001-0001-000000000004"), 0, "v59.0", "https://mcal.my.salesforce.com", "", null, "Production", "Production", null, "", true, null, null, null, null, null, "https://mcal.my.salesforce.com/services/oauth2/token" });

            migrationBuilder.CreateIndex(
                name: "UX_EnvironmentConfigurations_EnvironmentKey",
                schema: "salesforce",
                table: "EnvironmentConfigurations",
                column: "EnvironmentKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_MasterPicklistItems_Category_Code_Label",
                schema: "salesforce",
                table: "MasterPicklistItems",
                columns: new[] { "Category", "Code", "Label" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "EnvironmentConfigurations",
                schema: "salesforce");

            migrationBuilder.DropTable(
                name: "EnvironmentStates",
                schema: "salesforce");

            migrationBuilder.DropTable(
                name: "MasterPicklistItems",
                schema: "salesforce");
        }
    }
}
