using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VictimStatistics.Data.Migrations
{
    /// <inheritdoc />
    public partial class addIdforAllStateVictim : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Martyrs_Victims_Id",
                table: "Martyrs");

            migrationBuilder.DropForeignKey(
                name: "FK_Missings_Victims_Id",
                table: "Missings");

            migrationBuilder.DropForeignKey(
                name: "FK_Prisoners_Victims_Id",
                table: "Prisoners");

            migrationBuilder.DropPrimaryKey(
                name: "PK_Prisoners",
                table: "Prisoners");

            migrationBuilder.DropPrimaryKey(
                name: "PK_Missings",
                table: "Missings");

            migrationBuilder.DropPrimaryKey(
                name: "PK_Martyrs",
                table: "Martyrs");

            migrationBuilder.RenameColumn(
                name: "Id",
                table: "Victims",
                newName: "VictimId");

            migrationBuilder.RenameColumn(
                name: "Id",
                table: "Prisoners",
                newName: "PrisonerId");

            migrationBuilder.RenameColumn(
                name: "Id",
                table: "Missings",
                newName: "MissingId");

            migrationBuilder.RenameColumn(
                name: "Id",
                table: "Martyrs",
                newName: "MartyrId");

            migrationBuilder.AddColumn<int>(
                name: "VictimId",
                table: "Prisoners",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "VictimId",
                table: "Missings",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "VictimId",
                table: "Martyrs",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddPrimaryKey(
                name: "PK_Prisoners",
                table: "Prisoners",
                column: "VictimId");

            migrationBuilder.AddPrimaryKey(
                name: "PK_Missings",
                table: "Missings",
                column: "VictimId");

            migrationBuilder.AddPrimaryKey(
                name: "PK_Martyrs",
                table: "Martyrs",
                column: "VictimId");

            migrationBuilder.AddForeignKey(
                name: "FK_Martyrs_Victims_VictimId",
                table: "Martyrs",
                column: "VictimId",
                principalTable: "Victims",
                principalColumn: "VictimId",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Missings_Victims_VictimId",
                table: "Missings",
                column: "VictimId",
                principalTable: "Victims",
                principalColumn: "VictimId",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Prisoners_Victims_VictimId",
                table: "Prisoners",
                column: "VictimId",
                principalTable: "Victims",
                principalColumn: "VictimId",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Martyrs_Victims_VictimId",
                table: "Martyrs");

            migrationBuilder.DropForeignKey(
                name: "FK_Missings_Victims_VictimId",
                table: "Missings");

            migrationBuilder.DropForeignKey(
                name: "FK_Prisoners_Victims_VictimId",
                table: "Prisoners");

            migrationBuilder.DropPrimaryKey(
                name: "PK_Prisoners",
                table: "Prisoners");

            migrationBuilder.DropPrimaryKey(
                name: "PK_Missings",
                table: "Missings");

            migrationBuilder.DropPrimaryKey(
                name: "PK_Martyrs",
                table: "Martyrs");

            migrationBuilder.DropColumn(
                name: "VictimId",
                table: "Prisoners");

            migrationBuilder.DropColumn(
                name: "VictimId",
                table: "Missings");

            migrationBuilder.DropColumn(
                name: "VictimId",
                table: "Martyrs");

            migrationBuilder.RenameColumn(
                name: "VictimId",
                table: "Victims",
                newName: "Id");

            migrationBuilder.RenameColumn(
                name: "PrisonerId",
                table: "Prisoners",
                newName: "Id");

            migrationBuilder.RenameColumn(
                name: "MissingId",
                table: "Missings",
                newName: "Id");

            migrationBuilder.RenameColumn(
                name: "MartyrId",
                table: "Martyrs",
                newName: "Id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_Prisoners",
                table: "Prisoners",
                column: "Id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_Missings",
                table: "Missings",
                column: "Id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_Martyrs",
                table: "Martyrs",
                column: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_Martyrs_Victims_Id",
                table: "Martyrs",
                column: "Id",
                principalTable: "Victims",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Missings_Victims_Id",
                table: "Missings",
                column: "Id",
                principalTable: "Victims",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Prisoners_Victims_Id",
                table: "Prisoners",
                column: "Id",
                principalTable: "Victims",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
