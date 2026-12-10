#nullable disable

namespace Modules.SalesforceIntegration.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddMasterPicklistItems : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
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
                name: "MasterPicklistItems",
                schema: "salesforce");
        }
    }
}
