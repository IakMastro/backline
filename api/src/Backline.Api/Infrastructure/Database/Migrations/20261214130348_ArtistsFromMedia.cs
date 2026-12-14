using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Backline.Api.Infrastructure.Database.Migrations
{

    /// <inheritdoc />
    public partial class ArtistsFromMedia : Migration
    {
        private const string NormalizedArtist = """
        translate(lower(trim(regexp_replace(artist, '\s+', ' ', 'g'))), 'άέήίόύώϊϋΐΰςàáâãäåèéêëìíîïòóôõöùúûüýÿñç', 'αεηιουωιυιυσaaaaaaeeeeiiiiooooouuuuyync')
    """;

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "artist_id",
                table: "media_items",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "artists",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    owner_id = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    search_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_artists", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_artists_owner_id_search_name",
                table: "artists",
                columns: new[] { "owner_id", "search_name" },
                unique: true);

            migrationBuilder.Sql($"""
                INSERT INTO artists (id, owner_id, name, search_name)
                SELECT DISTINCT ON (owner_id, {NormalizedArtist})
                    gen_random_uuid(),
                    owner_id,
                    artist,
                    {NormalizedArtist} as search_artist
                FROM media_items
                ORDER BY owner_id, {NormalizedArtist}, created_at;
            """);

            migrationBuilder.Sql($"""
                UPDATE media_items m
                SET artist_id = a.id
                FROM artists a
                WHERE a.owner_id = m.owner_id
                    AND a.search_name = {NormalizedArtist};
            """);

            migrationBuilder.AlterColumn<Guid>(
                name: "artist_id",
                table: "media_items",
                type: "uuid",
                nullable: false,
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);

            migrationBuilder.DropIndex(
                name: "ix_media_items_owner_id_format_artist_title_release_year",
                table: "media_items");

            migrationBuilder.DropColumn(
                name: "artist",
                table: "media_items");

            migrationBuilder.CreateIndex(
                          name: "ix_media_items_artist_id",
                          table: "media_items",
                          column: "artist_id");

            migrationBuilder.CreateIndex(
                name: "ix_media_items_owner_id_format_artist_id_title_release_year",
                table: "media_items",
                columns: new[] { "owner_id", "format", "artist_id", "title", "release_year" },
                unique: true)
                .Annotation("Npgsql:NullsDistinct", false);

            migrationBuilder.AddForeignKey(
                name: "fk_media_items_artists_artist_id",
                table: "media_items",
                column: "artist_id",
                principalTable: "artists",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_media_items_artist_id",
                table: "media_items");

            migrationBuilder.DropIndex(
                name: "ix_media_items_owner_id_format_artist_id_title_release_year",
                table: "media_items");

            migrationBuilder.AddColumn<string>(
                name: "artist",
                table: "media_items",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.Sql("""
                UPDATE media_items m
                SET artist = a.name
                FROM artists a
                WHERE a.id = m.artist_id;
            """);

            migrationBuilder.AlterColumn<string>(
                name: "artist",
                table: "media_items",
                type: "character varying(200)",
                maxLength: 200,
                nullable: false,
                oldType: "character varying(200)",
                oldMaxLength: 200,
                oldNullable: true);

            migrationBuilder.DropForeignKey(
                name: "fk_media_items_artists_artist_id",
                table: "media_items");

            migrationBuilder.DropColumn(
                name: "artist_id",
                table: "media_items");

            migrationBuilder.CreateIndex(
                name: "ix_media_items_owner_id_format_artist_title_release_year",
                table: "media_items",
                columns: new[] { "owner_id", "format", "artist", "title", "release_year" },
                unique: true)
                .Annotation("Npgsql:NullsDistinct", false);

            migrationBuilder.DropTable(
                name: "artists");
        }
    }
}
