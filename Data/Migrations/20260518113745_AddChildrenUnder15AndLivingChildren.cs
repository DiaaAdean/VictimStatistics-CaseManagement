using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VictimStatistics.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddChildrenUnder15AndLivingChildren : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "HasChildrenUnder15",
                table: "Martyrs");

            migrationBuilder.RenameColumn(
                name: "HasChildren",
                table: "Victims",
                newName: "HasLivingChildren");

            migrationBuilder.AddColumn<int>(
                name: "ChildrenUnder15Count",
                table: "Victims",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "HasChildrenUnder15",
                table: "Victims",
                type: "bit",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ChildrenUnder15Count",
                table: "Victims");

            migrationBuilder.DropColumn(
                name: "HasChildrenUnder15",
                table: "Victims");

            migrationBuilder.RenameColumn(
                name: "HasLivingChildren",
                table: "Victims",
                newName: "HasChildren");

            migrationBuilder.AddColumn<bool>(
                name: "HasChildrenUnder15",
                table: "Martyrs",
                type: "bit",
                nullable: false,
                defaultValue: false);
        }
    }
}
