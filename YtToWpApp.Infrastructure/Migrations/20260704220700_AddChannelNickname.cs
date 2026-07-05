using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace YtToWpApp.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddChannelNickname : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Nickname",
                table: "Channels",
                type: "text",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Nickname",
                table: "Channels");
        }
    }
}
