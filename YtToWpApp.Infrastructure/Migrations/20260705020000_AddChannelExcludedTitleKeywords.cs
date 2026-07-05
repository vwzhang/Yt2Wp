using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace YtToWpApp.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddChannelExcludedTitleKeywords : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ExcludedTitleKeywords",
                table: "Channels",
                type: "text",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ExcludedTitleKeywords",
                table: "Channels");
        }
    }
}
