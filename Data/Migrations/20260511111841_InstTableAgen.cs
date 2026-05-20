using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VictimStatistics.Data.Migrations
{
    /// <inheritdoc />
    public partial class InstTableAgen : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Spouses_Victims_VictimId",
                table: "Spouses");

            migrationBuilder.DropPrimaryKey(
                name: "PK_Spouses",
                table: "Spouses");

            migrationBuilder.DropColumn(
                name: "ArrestDate",
                table: "Victims");

            migrationBuilder.DropColumn(
                name: "CurrentPrisonName",
                table: "Victims");

            migrationBuilder.DropColumn(
                name: "DisappearanceDate",
                table: "Victims");

            migrationBuilder.DropColumn(
                name: "Discriminator",
                table: "Victims");

            migrationBuilder.DropColumn(
                name: "GuardianId",
                table: "Victims");

            migrationBuilder.DropColumn(
                name: "GuardianName",
                table: "Victims");

            migrationBuilder.DropColumn(
                name: "GuardianPhone",
                table: "Victims");

            migrationBuilder.DropColumn(
                name: "HasChildrenUnder15",
                table: "Victims");

            migrationBuilder.DropColumn(
                name: "HealthStatusAfterArrest",
                table: "Victims");

            migrationBuilder.DropColumn(
                name: "LastKnownLocation",
                table: "Victims");

            migrationBuilder.DropColumn(
                name: "MartyrdomDate",
                table: "Victims");

            migrationBuilder.RenameTable(
                name: "Spouses",
                newName: "FamilySpouses");

            migrationBuilder.RenameIndex(
                name: "IX_Spouses_VictimId",
                table: "FamilySpouses",
                newName: "IX_FamilySpouses_VictimId");

            migrationBuilder.AddPrimaryKey(
                name: "PK_FamilySpouses",
                table: "FamilySpouses",
                column: "Id");

            migrationBuilder.CreateTable(
                name: "Martyr",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false),
                    MartyrdomDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    HasChildrenUnder15 = table.Column<bool>(type: "bit", nullable: false),
                    GuardianName = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    GuardianId = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    GuardianPhone = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Martyr", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Martyr_Victims_Id",
                        column: x => x.Id,
                        principalTable: "Victims",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Missing",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false),
                    DisappearanceDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    LastKnownLocation = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Missing", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Missing_Victims_Id",
                        column: x => x.Id,
                        principalTable: "Victims",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Prisoner",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false),
                    ArrestDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CurrentPrisonName = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    HealthStatusAfterArrest = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Prisoner", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Prisoner_Victims_Id",
                        column: x => x.Id,
                        principalTable: "Victims",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.AddForeignKey(
                name: "FK_FamilySpouses_Victims_VictimId",
                table: "FamilySpouses",
                column: "VictimId",
                principalTable: "Victims",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_FamilySpouses_Victims_VictimId",
                table: "FamilySpouses");

            migrationBuilder.DropTable(
                name: "Martyr");

            migrationBuilder.DropTable(
                name: "Missing");

            migrationBuilder.DropTable(
                name: "Prisoner");

            migrationBuilder.DropPrimaryKey(
                name: "PK_FamilySpouses",
                table: "FamilySpouses");

            migrationBuilder.RenameTable(
                name: "FamilySpouses",
                newName: "Spouses");

            migrationBuilder.RenameIndex(
                name: "IX_FamilySpouses_VictimId",
                table: "Spouses",
                newName: "IX_Spouses_VictimId");

            migrationBuilder.AddColumn<DateTime>(
                name: "ArrestDate",
                table: "Victims",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CurrentPrisonName",
                table: "Victims",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "DisappearanceDate",
                table: "Victims",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Discriminator",
                table: "Victims",
                type: "nvarchar(8)",
                maxLength: 8,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "GuardianId",
                table: "Victims",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "GuardianName",
                table: "Victims",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "GuardianPhone",
                table: "Victims",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "HasChildrenUnder15",
                table: "Victims",
                type: "bit",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "HealthStatusAfterArrest",
                table: "Victims",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LastKnownLocation",
                table: "Victims",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "MartyrdomDate",
                table: "Victims",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddPrimaryKey(
                name: "PK_Spouses",
                table: "Spouses",
                column: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_Spouses_Victims_VictimId",
                table: "Spouses",
                column: "VictimId",
                principalTable: "Victims",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
