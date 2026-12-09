using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Modules.Submissions.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddSyncQueueBatchTracking : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "BatchId",
                schema: "submissions",
                table: "SubmissionJobs",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_SubmissionJobs_BatchId",
                schema: "submissions",
                table: "SubmissionJobs",
                column: "BatchId");

            migrationBuilder.CreateIndex(
                name: "IX_SubmissionJobs_Status_CompletedAt",
                schema: "submissions",
                table: "SubmissionJobs",
                columns: new[] { "Status", "CompletedAtUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_SubmissionJobs_BatchId",
                schema: "submissions",
                table: "SubmissionJobs");

            migrationBuilder.DropIndex(
                name: "IX_SubmissionJobs_Status_CompletedAt",
                schema: "submissions",
                table: "SubmissionJobs");

            migrationBuilder.DropColumn(
                name: "BatchId",
                schema: "submissions",
                table: "SubmissionJobs");
        }
    }
}
