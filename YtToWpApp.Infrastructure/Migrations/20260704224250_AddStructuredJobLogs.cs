using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace YtToWpApp.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddStructuredJobLogs : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "PublishedToWordPressAt",
                table: "Videos",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LastCheckErrorMessage",
                table: "Channels",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "LastCheckStatus",
                table: "Channels",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "LastSuccessfulCheckedAt",
                table: "Channels",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "JobRuns",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    JobType = table.Column<int>(type: "integer", nullable: false),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    StartedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    FinishedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    DurationMs = table.Column<int>(type: "integer", nullable: true),
                    ItemsTotal = table.Column<int>(type: "integer", nullable: false),
                    ItemsSucceeded = table.Column<int>(type: "integer", nullable: false),
                    ItemsFailed = table.Column<int>(type: "integer", nullable: false),
                    ItemsSkipped = table.Column<int>(type: "integer", nullable: false),
                    ErrorCode = table.Column<string>(type: "text", nullable: true),
                    ErrorMessage = table.Column<string>(type: "text", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_JobRuns", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "JobItemLogs",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    JobRunId = table.Column<Guid>(type: "uuid", nullable: false),
                    ChannelId = table.Column<Guid>(type: "uuid", nullable: true),
                    VideoItemId = table.Column<Guid>(type: "uuid", nullable: true),
                    Action = table.Column<int>(type: "integer", nullable: false),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    ErrorCode = table.Column<string>(type: "text", nullable: true),
                    ErrorMessage = table.Column<string>(type: "text", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_JobItemLogs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_JobItemLogs_JobRuns_JobRunId",
                        column: x => x.JobRunId,
                        principalTable: "JobRuns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_JobItemLogs_ChannelId",
                table: "JobItemLogs",
                column: "ChannelId");

            migrationBuilder.CreateIndex(
                name: "IX_JobItemLogs_JobRunId_Action",
                table: "JobItemLogs",
                columns: new[] { "JobRunId", "Action" });

            migrationBuilder.CreateIndex(
                name: "IX_JobItemLogs_VideoItemId",
                table: "JobItemLogs",
                column: "VideoItemId");

            migrationBuilder.CreateIndex(
                name: "IX_JobRuns_JobType_StartedAt",
                table: "JobRuns",
                columns: new[] { "JobType", "StartedAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "JobItemLogs");

            migrationBuilder.DropTable(
                name: "JobRuns");

            migrationBuilder.DropColumn(
                name: "PublishedToWordPressAt",
                table: "Videos");

            migrationBuilder.DropColumn(
                name: "LastCheckErrorMessage",
                table: "Channels");

            migrationBuilder.DropColumn(
                name: "LastCheckStatus",
                table: "Channels");

            migrationBuilder.DropColumn(
                name: "LastSuccessfulCheckedAt",
                table: "Channels");
        }
    }
}
