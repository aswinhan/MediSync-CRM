using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Modules.ActivityAudit.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddDatabaseBackupHistory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "DatabaseBackupHistory",
                schema: "audit",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TimestampUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Operation = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    FileName = table.Column<string>(type: "nvarchar(260)", maxLength: 260, nullable: false),
                    FilePath = table.Column<string>(type: "nvarchar(1024)", maxLength: 1024, nullable: false),
                    FileSizeBytes = table.Column<long>(type: "bigint", nullable: false),
                    InitiatedBy = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    Status = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    ErrorMessage = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    AuditEventId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DatabaseBackupHistory", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_DatabaseBackupHistory_Operation_Status_Timestamp",
                schema: "audit",
                table: "DatabaseBackupHistory",
                columns: new[] { "Operation", "Status", "TimestampUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_DatabaseBackupHistory_TimestampUtc",
                schema: "audit",
                table: "DatabaseBackupHistory",
                column: "TimestampUtc");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DatabaseBackupHistory",
                schema: "audit");
        }
    }
}
