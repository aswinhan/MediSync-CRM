using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Modules.Practitioner.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPractitionerLastSyncedAt : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "LastSyncedAtUtc",
                schema: "practitioner",
                table: "PractitionerProfiles",
                type: "datetime2",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "LastSyncedAtUtc",
                schema: "practitioner",
                table: "PractitionerProfiles");
        }
    }
}
