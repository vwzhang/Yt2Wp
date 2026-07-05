using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace YtToWpApp.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class RenameChannelIdToHandle : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "YoutubeChannelId",
                table: "Channels",
                newName: "YoutubeHandle");

            migrationBuilder.RenameIndex(
                name: "IX_Channels_YoutubeChannelId",
                table: "Channels",
                newName: "IX_Channels_YoutubeHandle");

            migrationBuilder.AddColumn<string>(
                name: "YoutubeChannelId",
                table: "Channels",
                type: "text",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Channels_YoutubeChannelId",
                table: "Channels",
                column: "YoutubeChannelId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Channels_YoutubeChannelId",
                table: "Channels");

            migrationBuilder.DropColumn(
                name: "YoutubeChannelId",
                table: "Channels");

            migrationBuilder.RenameColumn(
                name: "YoutubeHandle",
                table: "Channels",
                newName: "YoutubeChannelId");

            migrationBuilder.RenameIndex(
                name: "IX_Channels_YoutubeHandle",
                table: "Channels",
                newName: "IX_Channels_YoutubeChannelId");
        }
    }
}
