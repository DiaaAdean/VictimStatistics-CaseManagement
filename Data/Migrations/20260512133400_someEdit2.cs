using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VictimStatistics.Data.Migrations
{
    /// <inheritdoc />
    public partial class someEdit2 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Martyr_Victims_Id",
                table: "Martyr");

            migrationBuilder.DropForeignKey(
                name: "FK_Missing_Victims_Id",
                table: "Missing");

            migrationBuilder.DropForeignKey(
                name: "FK_Prisoner_Victims_Id",
                table: "Prisoner");

            migrationBuilder.DropPrimaryKey(
                name: "PK_Prisoner",
                table: "Prisoner");

            migrationBuilder.DropPrimaryKey(
                name: "PK_Missing",
                table: "Missing");

            migrationBuilder.DropPrimaryKey(
                name: "PK_Martyr",
                table: "Martyr");

            migrationBuilder.RenameTable(
                name: "Prisoner",
                newName: "Prisoners");

            migrationBuilder.RenameTable(
                name: "Missing",
                newName: "Missings");

            migrationBuilder.RenameTable(
                name: "Martyr",
                newName: "Martyrs");

            migrationBuilder.AlterColumn<string>(
                name: "Status",
                table: "Victims",
                type: "nvarchar(max)",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AlterColumn<string>(
                name: "SelectedWallet",
                table: "Victims",
                type: "nvarchar(max)",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "SelectedBank",
                table: "Victims",
                type: "nvarchar(max)",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "ProviderType",
                table: "Victims",
                type: "nvarchar(max)",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AlterColumn<string>(
                name: "MaritalStatus",
                table: "Victims",
                type: "nvarchar(max)",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AlterColumn<string>(
                name: "Gender",
                table: "Victims",
                type: "nvarchar(max)",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AlterColumn<string>(
                name: "Address",
                table: "Victims",
                type: "nvarchar(max)",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "int");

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

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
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

            migrationBuilder.RenameTable(
                name: "Prisoners",
                newName: "Prisoner");

            migrationBuilder.RenameTable(
                name: "Missings",
                newName: "Missing");

            migrationBuilder.RenameTable(
                name: "Martyrs",
                newName: "Martyr");

            migrationBuilder.AlterColumn<int>(
                name: "Status",
                table: "Victims",
                type: "int",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");

            migrationBuilder.AlterColumn<int>(
                name: "SelectedWallet",
                table: "Victims",
                type: "int",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)",
                oldNullable: true);

            migrationBuilder.AlterColumn<int>(
                name: "SelectedBank",
                table: "Victims",
                type: "int",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)",
                oldNullable: true);

            migrationBuilder.AlterColumn<int>(
                name: "ProviderType",
                table: "Victims",
                type: "int",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");

            migrationBuilder.AlterColumn<int>(
                name: "MaritalStatus",
                table: "Victims",
                type: "int",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");

            migrationBuilder.AlterColumn<int>(
                name: "Gender",
                table: "Victims",
                type: "int",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");

            migrationBuilder.AlterColumn<int>(
                name: "Address",
                table: "Victims",
                type: "int",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");

            migrationBuilder.AddPrimaryKey(
                name: "PK_Prisoner",
                table: "Prisoner",
                column: "Id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_Missing",
                table: "Missing",
                column: "Id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_Martyr",
                table: "Martyr",
                column: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_Martyr_Victims_Id",
                table: "Martyr",
                column: "Id",
                principalTable: "Victims",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Missing_Victims_Id",
                table: "Missing",
                column: "Id",
                principalTable: "Victims",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Prisoner_Victims_Id",
                table: "Prisoner",
                column: "Id",
                principalTable: "Victims",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
