using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Corely.IAM.DataAccessMigrations.MySql.Migrations
{
    /// <inheritdoc />
    public partial class AddTotpCodeReplayAndLockout : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "FailedCodesSinceLastSuccess",
                table: "TotpAuths",
                type: "int",
                nullable: false,
                defaultValue: 0
            );

            migrationBuilder.AddColumn<long>(
                name: "LastUsedTimeStep",
                table: "TotpAuths",
                type: "bigint",
                nullable: true
            );

            migrationBuilder.AddColumn<DateTime>(
                name: "LockedUtc",
                table: "TotpAuths",
                type: "datetime(6)",
                nullable: true
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(name: "FailedCodesSinceLastSuccess", table: "TotpAuths");

            migrationBuilder.DropColumn(name: "LastUsedTimeStep", table: "TotpAuths");

            migrationBuilder.DropColumn(name: "LockedUtc", table: "TotpAuths");
        }
    }
}
