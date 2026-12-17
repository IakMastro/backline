using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Backline.Api.Infrastructure.Database.Migrations
{
    /// <inheritdoc />
    public partial class Concerts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "venues",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    owner_id = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    search_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    city = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_venues", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "concerts",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    owner_id = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    title = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    date = table.Column<DateOnly>(type: "date", nullable: false),
                    venue_id = table.Column<Guid>(type: "uuid", nullable: false),
                    promoter = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    rating = table.Column<short>(type: "smallint", nullable: false),
                    notes = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_concerts", x => x.id);
                    table.CheckConstraint("ck_concerts_rating", "rating BETWEEN 1 AND 5");
                    table.ForeignKey(
                        name: "fk_concerts_venues_venue_id",
                        column: x => x.venue_id,
                        principalTable: "venues",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "concert_artists",
                columns: table => new
                {
                    concert_id = table.Column<Guid>(type: "uuid", nullable: false),
                    artist_id = table.Column<Guid>(type: "uuid", nullable: false),
                    billing_order = table.Column<short>(type: "smallint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_concert_artists", x => new { x.artist_id, x.concert_id });
                    table.ForeignKey(
                        name: "fk_concert_artists_artists_artist_id",
                        column: x => x.artist_id,
                        principalTable: "artists",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_concert_artists_concerts_concert_id",
                        column: x => x.concert_id,
                        principalTable: "concerts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_concert_artists_concert_id_billing_order",
                table: "concert_artists",
                columns: new[] { "concert_id", "billing_order" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_concerts_owner_id_date_venue_id",
                table: "concerts",
                columns: new[] { "owner_id", "date", "venue_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_concerts_venue_id",
                table: "concerts",
                column: "venue_id");

            migrationBuilder.CreateIndex(
                name: "ix_venues_owner_id_search_name",
                table: "venues",
                columns: new[] { "owner_id", "search_name" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "concert_artists");

            migrationBuilder.DropTable(
                name: "concerts");

            migrationBuilder.DropTable(
                name: "venues");
        }
    }
}
