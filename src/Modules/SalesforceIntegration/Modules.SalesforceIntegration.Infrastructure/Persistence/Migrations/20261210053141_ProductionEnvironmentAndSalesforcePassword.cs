#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Modules.SalesforceIntegration.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ProductionEnvironmentAndSalesforcePassword : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                schema: "salesforce",
                table: "EnvironmentConfigurations",
                keyColumn: "Id",
                keyValue: new Guid("22222222-0001-0001-0001-000000000001"));

            migrationBuilder.DeleteData(
                schema: "salesforce",
                table: "EnvironmentConfigurations",
                keyColumn: "Id",
                keyValue: new Guid("22222222-0001-0001-0001-000000000002"));

            migrationBuilder.DeleteData(
                schema: "salesforce",
                table: "EnvironmentConfigurations",
                keyColumn: "Id",
                keyValue: new Guid("22222222-0001-0001-0001-000000000003"));

            migrationBuilder.AddColumn<string>(
                name: "IntegrationPasswordEncrypted",
                schema: "salesforce",
                table: "EnvironmentConfigurations",
                type: "nvarchar(1024)",
                maxLength: 1024,
                nullable: true);

            migrationBuilder.Sql("DELETE FROM [salesforce].[EnvironmentConfigurations] WHERE [EnvironmentKey] NOT IN ('Prod', 'Production');");
            migrationBuilder.Sql("UPDATE [salesforce].[EnvironmentStates] SET [ActiveEnvironment] = 'Production' WHERE [ActiveEnvironment] <> 'Production';");

            migrationBuilder.UpdateData(
                schema: "salesforce",
                table: "EnvironmentConfigurations",
                keyColumn: "Id",
                keyValue: new Guid("22222222-0001-0001-0001-000000000004"),
                columns: new[] { "BaseUrl", "EnvironmentKey", "IntegrationPasswordEncrypted", "IsActiveEnvironment", "TokenUrl" },
                values: new object[] { "https://mcal.my.salesforce.com", "Production", null, true, "https://mcal.my.salesforce.com/services/oauth2/token" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "IntegrationPasswordEncrypted",
                schema: "salesforce",
                table: "EnvironmentConfigurations");

            migrationBuilder.UpdateData(
                schema: "salesforce",
                table: "EnvironmentConfigurations",
                keyColumn: "Id",
                keyValue: new Guid("22222222-0001-0001-0001-000000000004"),
                columns: new[] { "BaseUrl", "EnvironmentKey", "IsActiveEnvironment", "TokenUrl" },
                values: new object[] { "https://mdhhs.my.salesforce.com", "Prod", false, "https://mdhhs.my.salesforce.com/services/oauth2/token" });

            migrationBuilder.InsertData(
                schema: "salesforce",
                table: "EnvironmentConfigurations",
                columns: new[] { "Id", "ActiveServiceListingCount", "ApiVersion", "BaseUrl", "ClientId", "ClientSecretEncrypted", "DisplayName", "EnvironmentKey", "IntegrationUsername", "IsActiveEnvironment", "LastCatalogSyncUtc", "LastConnectionTestSucceeded", "LastConnectionTestUtc", "ModifiedBy", "ModifiedOnUtc", "TokenUrl" },
                values: new object[,]
                {
                    { new Guid("22222222-0001-0001-0001-000000000001"), 0, "v59.0", "https://mdhhs--sit.sandbox.my.salesforce.com", "", null, "SIT Sandbox", "SIT", "", true, null, null, null, null, null, "https://mdhhs--sit.sandbox.my.salesforce.com/services/oauth2/token" },
                    { new Guid("22222222-0001-0001-0001-000000000002"), 0, "v59.0", "https://mdhhs--uat.sandbox.my.salesforce.com", "", null, "UAT Sandbox", "UAT", "", false, null, null, null, null, null, "https://mdhhs--uat.sandbox.my.salesforce.com/services/oauth2/token" },
                    { new Guid("22222222-0001-0001-0001-000000000003"), 0, "v59.0", "https://mdhhs--training.sandbox.my.salesforce.com", "", null, "Training", "Training", "", false, null, null, null, null, null, "https://mdhhs--training.sandbox.my.salesforce.com/services/oauth2/token" }
                });
        }
    }
}
