using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VictimStatistics.Data.Migrations
{
    /// <inheritdoc />
    public partial class someDetilseInAppDbContex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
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

            migrationBuilder.AddForeignKey(
                name: "FK_Martyrs_Victims_VictimId",
                table: "Martyrs",
                column: "VictimId",
                principalTable: "Victims",
                principalColumn: "VictimId");

            migrationBuilder.AddForeignKey(
                name: "FK_Missings_Victims_VictimId",
                table: "Missings",
                column: "VictimId",
                principalTable: "Victims",
                principalColumn: "VictimId");

            migrationBuilder.AddForeignKey(
                name: "FK_Prisoners_Victims_VictimId",
                table: "Prisoners",
                column: "VictimId",
                principalTable: "Victims",
                principalColumn: "VictimId");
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
    }
}
