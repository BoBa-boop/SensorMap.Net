using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SensorMap.Migrations
{
    /// <inheritdoc />
    public partial class PLC_Fields_ChangeFromDeviceToMech : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ConnectionParametersJson",
                table: "Devices");

            migrationBuilder.DropColumn(
                name: "Host",
                table: "Devices");

            migrationBuilder.DropColumn(
                name: "Protocol",
                table: "Devices");

            migrationBuilder.AddColumn<string>(
                name: "ConnectionParametersJson",
                table: "Mechanisms",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Host",
                table: "Mechanisms",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Protocol",
                table: "Mechanisms",
                type: "TEXT",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ConnectionParametersJson",
                table: "Mechanisms");

            migrationBuilder.DropColumn(
                name: "Host",
                table: "Mechanisms");

            migrationBuilder.DropColumn(
                name: "Protocol",
                table: "Mechanisms");

            migrationBuilder.AddColumn<string>(
                name: "ConnectionParametersJson",
                table: "Devices",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Host",
                table: "Devices",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Protocol",
                table: "Devices",
                type: "TEXT",
                nullable: false,
                defaultValue: "");
        }
    }
}
