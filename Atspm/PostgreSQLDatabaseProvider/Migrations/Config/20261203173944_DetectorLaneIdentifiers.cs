using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Utah.Udot.PostgreSQLDatabaseProvider.Migrations.Config
{
    /// <inheritdoc />
    public partial class DetectorLaneIdentifiers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "LaneIdentifiers",
                table: "Detectors",
                type: "character varying(256)",
                maxLength: 256,
                nullable: false,
                defaultValueSql: "'[]'");

            migrationBuilder.Sql(
                """
                UPDATE "Detectors"
                SET "LaneIdentifiers" = '["' || CAST("LaneNumber" AS varchar(250)) || '"]'
                WHERE "LaneNumber" IS NOT NULL;
                """);

            migrationBuilder.DropColumn(
                name: "LaneNumber",
                table: "Detectors");

            migrationBuilder.UpdateData(
                table: "DetectionTypes",
                keyColumn: "Id",
                keyValue: 0,
                column: "Description",
                value: "NA");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "LaneNumber",
                table: "Detectors",
                type: "integer",
                nullable: true);

            migrationBuilder.Sql(
                """
                UPDATE "Detectors"
                SET "LaneNumber" = CAST(SUBSTRING("LaneIdentifiers" FROM '^\["(-?[0-9]+)"\]$') AS integer)
                WHERE "LaneIdentifiers" ~ '^\["-?[0-9]+"\]$';
                """);

            migrationBuilder.DropColumn(
                name: "LaneIdentifiers",
                table: "Detectors");

            migrationBuilder.UpdateData(
                table: "DetectionTypes",
                keyColumn: "Id",
                keyValue: 0,
                column: "Description",
                value: "Unknown");
        }
    }
}
