using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Corely.IAM.DataAccessMigrations.MySql.Migrations
{
    /// <inheritdoc />
    public partial class AddPasskeys : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "TotpRecoveryCodeCount",
                table: "PlatformSecuritySettings",
                newName: "RecoveryCodeCount"
            );

            migrationBuilder.AddColumn<int>(
                name: "PreferredSecondFactor",
                table: "Users",
                type: "int",
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "WebAuthnUserHandle",
                table: "Users",
                type: "varchar(64)",
                unicode: false,
                maxLength: 64,
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "PasskeyRelyingPartyId",
                table: "PlatformSecuritySettings",
                type: "varchar(253)",
                maxLength: 253,
                nullable: false,
                defaultValue: ""
            );

            migrationBuilder.AddColumn<string>(
                name: "PasskeyRelyingPartyName",
                table: "PlatformSecuritySettings",
                type: "varchar(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: ""
            );

            migrationBuilder
                .CreateTable(
                    name: "PasskeyChallenges",
                    columns: table => new
                    {
                        Id = table.Column<Guid>(type: "char(36)", nullable: false),
                        UserId = table.Column<Guid>(type: "char(36)", nullable: false),
                        Purpose = table.Column<int>(type: "int", nullable: false),
                        Challenge = table.Column<string>(
                            type: "varchar(64)",
                            unicode: false,
                            maxLength: 64,
                            nullable: false
                        ),
                        MfaChallengeId = table.Column<Guid>(type: "char(36)", nullable: true),
                        ExpiresUtc = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                        UsedUtc = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                        CreatedUtc = table.Column<DateTime>(
                            type: "TIMESTAMP",
                            nullable: false,
                            defaultValueSql: "(UTC_TIMESTAMP)"
                        ),
                    },
                    constraints: table =>
                    {
                        table.PrimaryKey("PK_PasskeyChallenges", x => x.Id);
                        table.ForeignKey(
                            name: "FK_PasskeyChallenges_Users_UserId",
                            column: x => x.UserId,
                            principalTable: "Users",
                            principalColumn: "Id",
                            onDelete: ReferentialAction.Cascade
                        );
                    }
                )
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder
                .CreateTable(
                    name: "Passkeys",
                    columns: table => new
                    {
                        Id = table.Column<Guid>(type: "char(36)", nullable: false),
                        UserId = table.Column<Guid>(type: "char(36)", nullable: false),
                        CredentialId = table.Column<string>(
                            type: "varchar(342)",
                            unicode: false,
                            maxLength: 342,
                            nullable: false
                        ),
                        PublicKey = table.Column<string>(
                            type: "varchar(1024)",
                            unicode: false,
                            maxLength: 1024,
                            nullable: false
                        ),
                        Algorithm = table.Column<int>(type: "int", nullable: false),
                        SignCount = table.Column<long>(type: "bigint", nullable: false),
                        Name = table.Column<string>(
                            type: "varchar(100)",
                            maxLength: 100,
                            nullable: false
                        ),
                        IsUserVerified = table.Column<bool>(type: "tinyint(1)", nullable: false),
                        Transports = table.Column<string>(
                            type: "varchar(200)",
                            unicode: false,
                            maxLength: 200,
                            nullable: false
                        ),
                        LastUsedUtc = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                        CreatedUtc = table.Column<DateTime>(
                            type: "TIMESTAMP",
                            nullable: false,
                            defaultValueSql: "(UTC_TIMESTAMP)"
                        ),
                    },
                    constraints: table =>
                    {
                        table.PrimaryKey("PK_Passkeys", x => x.Id);
                        table.ForeignKey(
                            name: "FK_Passkeys_Users_UserId",
                            column: x => x.UserId,
                            principalTable: "Users",
                            principalColumn: "Id",
                            onDelete: ReferentialAction.Cascade
                        );
                    }
                )
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder
                .CreateTable(
                    name: "RecoveryCodes",
                    columns: table => new
                    {
                        Id = table.Column<Guid>(type: "char(36)", nullable: false),
                        UserId = table.Column<Guid>(type: "char(36)", nullable: false),
                        CodeHash = table.Column<string>(
                            type: "varchar(250)",
                            maxLength: 250,
                            nullable: false
                        ),
                        UsedUtc = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                        CreatedUtc = table.Column<DateTime>(
                            type: "TIMESTAMP",
                            nullable: false,
                            defaultValueSql: "(UTC_TIMESTAMP)"
                        ),
                    },
                    constraints: table =>
                    {
                        table.PrimaryKey("PK_RecoveryCodes", x => x.Id);
                        table.ForeignKey(
                            name: "FK_RecoveryCodes_Users_UserId",
                            column: x => x.UserId,
                            principalTable: "Users",
                            principalColumn: "Id",
                            onDelete: ReferentialAction.Cascade
                        );
                    }
                )
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.Sql(
                "INSERT INTO `RecoveryCodes` (`Id`, `UserId`, `CodeHash`, `UsedUtc`, `CreatedUtc`) "
                    + "SELECT c.`Id`, t.`UserId`, c.`CodeHash`, c.`UsedUtc`, c.`CreatedUtc` "
                    + "FROM `TotpRecoveryCodes` AS c INNER JOIN `TotpAuths` AS t ON t.`Id` = c.`TotpAuthId`;"
            );

            migrationBuilder.DropTable(name: "TotpRecoveryCodes");

            migrationBuilder.CreateIndex(
                name: "IX_Users_WebAuthnUserHandle",
                table: "Users",
                column: "WebAuthnUserHandle",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_PasskeyChallenges_Challenge",
                table: "PasskeyChallenges",
                column: "Challenge",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_PasskeyChallenges_ExpiresUtc",
                table: "PasskeyChallenges",
                column: "ExpiresUtc"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PasskeyChallenges_UserId",
                table: "PasskeyChallenges",
                column: "UserId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_Passkeys_CredentialId",
                table: "Passkeys",
                column: "CredentialId",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_Passkeys_UserId",
                table: "Passkeys",
                column: "UserId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_RecoveryCodes_UserId",
                table: "RecoveryCodes",
                column: "UserId"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "PasskeyChallenges");

            migrationBuilder.DropTable(name: "Passkeys");

            migrationBuilder.DropIndex(name: "IX_Users_WebAuthnUserHandle", table: "Users");

            migrationBuilder.DropColumn(name: "PreferredSecondFactor", table: "Users");

            migrationBuilder.DropColumn(name: "WebAuthnUserHandle", table: "Users");

            migrationBuilder.DropColumn(
                name: "PasskeyRelyingPartyId",
                table: "PlatformSecuritySettings"
            );

            migrationBuilder.DropColumn(
                name: "PasskeyRelyingPartyName",
                table: "PlatformSecuritySettings"
            );

            migrationBuilder.RenameColumn(
                name: "RecoveryCodeCount",
                table: "PlatformSecuritySettings",
                newName: "TotpRecoveryCodeCount"
            );

            migrationBuilder
                .CreateTable(
                    name: "TotpRecoveryCodes",
                    columns: table => new
                    {
                        Id = table.Column<Guid>(type: "char(36)", nullable: false),
                        TotpAuthId = table.Column<Guid>(type: "char(36)", nullable: false),
                        CodeHash = table.Column<string>(
                            type: "varchar(250)",
                            maxLength: 250,
                            nullable: false
                        ),
                        CreatedUtc = table.Column<DateTime>(
                            type: "TIMESTAMP",
                            nullable: false,
                            defaultValueSql: "(UTC_TIMESTAMP)"
                        ),
                        UsedUtc = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    },
                    constraints: table =>
                    {
                        table.PrimaryKey("PK_TotpRecoveryCodes", x => x.Id);
                        table.ForeignKey(
                            name: "FK_TotpRecoveryCodes_TotpAuths_TotpAuthId",
                            column: x => x.TotpAuthId,
                            principalTable: "TotpAuths",
                            principalColumn: "Id",
                            onDelete: ReferentialAction.Cascade
                        );
                    }
                )
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_TotpRecoveryCodes_TotpAuthId",
                table: "TotpRecoveryCodes",
                column: "TotpAuthId"
            );

            migrationBuilder.Sql(
                "INSERT INTO `TotpRecoveryCodes` (`Id`, `TotpAuthId`, `CodeHash`, `CreatedUtc`, `UsedUtc`) "
                    + "SELECT r.`Id`, t.`Id`, r.`CodeHash`, r.`CreatedUtc`, r.`UsedUtc` "
                    + "FROM `RecoveryCodes` AS r INNER JOIN `TotpAuths` AS t ON t.`UserId` = r.`UserId`;"
            );

            migrationBuilder.DropTable(name: "RecoveryCodes");
        }
    }
}
