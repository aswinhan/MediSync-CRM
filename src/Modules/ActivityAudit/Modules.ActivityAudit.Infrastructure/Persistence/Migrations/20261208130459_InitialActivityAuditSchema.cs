using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Modules.ActivityAudit.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialActivityAuditSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "audit");

            migrationBuilder.CreateTable(
                name: "ActivityEvents",
                schema: "audit",
                columns: table => new
                {
                    SequenceNumber = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    EventId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TimestampUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ActorUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ActorEmail = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    ActorRoleSnapshot = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    ClientIp = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    CorrelationId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    Category = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Action = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    EntityType = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    EntityId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EntityDisplayName = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    PreviousRowHash = table.Column<string>(type: "nchar(64)", fixedLength: true, maxLength: 64, nullable: false),
                    CurrentRowHash = table.Column<string>(type: "nchar(64)", fixedLength: true, maxLength: 64, nullable: false),
                    BeforeAfterDiff = table.Column<string>(type: "json", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ActivityEvents", x => x.SequenceNumber);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ActivityEvents_Actor_Timestamp",
                schema: "audit",
                table: "ActivityEvents",
                columns: new[] { "ActorUserId", "TimestampUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_ActivityEvents_Entity_Timestamp",
                schema: "audit",
                table: "ActivityEvents",
                columns: new[] { "EntityType", "EntityId", "TimestampUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_ActivityEvents_EventId",
                schema: "audit",
                table: "ActivityEvents",
                column: "EventId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ActivityEvents_TimestampUtc",
                schema: "audit",
                table: "ActivityEvents",
                column: "TimestampUtc");

            migrationBuilder.Sql("DENY UPDATE, DELETE ON [audit].[ActivityEvents] TO PUBLIC;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("REVOKE UPDATE, DELETE ON [audit].[ActivityEvents] TO PUBLIC;");

            migrationBuilder.DropTable(
                name: "ActivityEvents",
                schema: "audit");
        }
    }
}
