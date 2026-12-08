using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Modules.SalesforceIntegration.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialSalesforceIntegrationSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "salesforce");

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
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "EnvironmentStates",
                schema: "salesforce");
        }
    }
}
