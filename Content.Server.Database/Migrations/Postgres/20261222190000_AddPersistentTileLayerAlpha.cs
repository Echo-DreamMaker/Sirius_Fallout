using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Content.Server.Database.Migrations.Postgres
{
    /// <inheritdoc />
    public partial class AddPersistentTileLayerAlpha : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<byte>(
                name: "tile_layer",
                table: "persistent_tile",
                type: "smallint",
                nullable: false,
                defaultValue: (byte)1);

            migrationBuilder.AddColumn<byte>(
                name: "tile_alpha",
                table: "persistent_tile",
                type: "smallint",
                nullable: false,
                defaultValue: (byte)255);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "tile_layer",
                table: "persistent_tile");

            migrationBuilder.DropColumn(
                name: "tile_alpha",
                table: "persistent_tile");
        }
    }
}
