using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Corely.IAM.DataAccessMigrations.MySql.Migrations
{
    /// <inheritdoc />
    public partial class AddOpenIdProvider : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "NativeSessionIdleTimeoutSeconds",
                table: "PlatformSecuritySettings",
                type: "int",
                nullable: false,
                defaultValue: 2592000
            );

            migrationBuilder.AddColumn<int>(
                name: "NativeSessionTtlSeconds",
                table: "PlatformSecuritySettings",
                type: "int",
                nullable: false,
                defaultValue: 7776000
            );

            migrationBuilder.AddColumn<bool>(
                name: "RecordSessionIpAddress",
                table: "PlatformSecuritySettings",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: true
            );

            migrationBuilder.AddColumn<string>(
                name: "Device",
                table: "AuthTokens",
                type: "varchar(500)",
                maxLength: 500,
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "IpAddress",
                table: "AuthTokens",
                type: "varchar(45)",
                maxLength: 45,
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "OAuthClientId",
                table: "AuthTokens",
                type: "varchar(100)",
                maxLength: 100,
                nullable: true
            );

            migrationBuilder
                .CreateTable(
                    name: "IssuerAsymmetricKeys",
                    columns: table => new
                    {
                        Id = table.Column<Guid>(type: "char(36)", nullable: false),
                        CompromisedUtc = table.Column<DateTime>(
                            type: "datetime(6)",
                            nullable: true
                        ),
                        KeyUsedFor = table.Column<string>(type: "varchar(255)", nullable: false),
                        ProviderName = table.Column<string>(type: "longtext", nullable: false),
                        Version = table.Column<int>(type: "int", nullable: false),
                        PublicKey = table.Column<string>(type: "longtext", nullable: false),
                        EncryptedPrivateKey = table.Column<string>(
                            type: "longtext",
                            nullable: false
                        ),
                        CreatedUtc = table.Column<DateTime>(
                            type: "TIMESTAMP",
                            nullable: false,
                            defaultValueSql: "(UTC_TIMESTAMP)"
                        ),
                        ModifiedUtc = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    },
                    constraints: table =>
                    {
                        table.PrimaryKey("PK_IssuerAsymmetricKeys", x => x.Id);
                    }
                )
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder
                .CreateTable(
                    name: "OAuthAuthorizationCodes",
                    columns: table => new
                    {
                        Id = table.Column<Guid>(type: "char(36)", nullable: false),
                        UserId = table.Column<Guid>(type: "char(36)", nullable: false),
                        AccountId = table.Column<Guid>(type: "char(36)", nullable: false),
                        OAuthClientId = table.Column<string>(
                            type: "varchar(100)",
                            maxLength: 100,
                            nullable: false
                        ),
                        RedirectUri = table.Column<string>(
                            type: "varchar(2000)",
                            maxLength: 2000,
                            nullable: false
                        ),
                        CodeHash = table.Column<string>(
                            type: "varchar(250)",
                            maxLength: 250,
                            nullable: false
                        ),
                        CodeChallenge = table.Column<string>(
                            type: "varchar(43)",
                            maxLength: 43,
                            nullable: false
                        ),
                        Scope = table.Column<string>(
                            type: "varchar(500)",
                            maxLength: 500,
                            nullable: false
                        ),
                        Nonce = table.Column<string>(
                            type: "varchar(255)",
                            maxLength: 255,
                            nullable: true
                        ),
                        Device = table.Column<string>(
                            type: "varchar(500)",
                            maxLength: 500,
                            nullable: true
                        ),
                        AuthenticatedUtc = table.Column<DateTime>(
                            type: "datetime(6)",
                            nullable: false
                        ),
                        ExpiresUtc = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                        RedeemedUtc = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                        AuthTokenId = table.Column<Guid>(type: "char(36)", nullable: true),
                        CreatedUtc = table.Column<DateTime>(
                            type: "TIMESTAMP",
                            nullable: false,
                            defaultValueSql: "(UTC_TIMESTAMP)"
                        ),
                    },
                    constraints: table =>
                    {
                        table.PrimaryKey("PK_OAuthAuthorizationCodes", x => x.Id);
                        table.ForeignKey(
                            name: "FK_OAuthAuthorizationCodes_Accounts_AccountId",
                            column: x => x.AccountId,
                            principalTable: "Accounts",
                            principalColumn: "Id",
                            onDelete: ReferentialAction.Cascade
                        );
                        table.ForeignKey(
                            name: "FK_OAuthAuthorizationCodes_Users_UserId",
                            column: x => x.UserId,
                            principalTable: "Users",
                            principalColumn: "Id",
                            onDelete: ReferentialAction.Cascade
                        );
                    }
                )
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_IssuerAsymmetricKeys_KeyUsedFor_Version",
                table: "IssuerAsymmetricKeys",
                columns: new[] { "KeyUsedFor", "Version" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_OAuthAuthorizationCodes_AccountId",
                table: "OAuthAuthorizationCodes",
                column: "AccountId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_OAuthAuthorizationCodes_ExpiresUtc",
                table: "OAuthAuthorizationCodes",
                column: "ExpiresUtc"
            );

            migrationBuilder.CreateIndex(
                name: "IX_OAuthAuthorizationCodes_UserId",
                table: "OAuthAuthorizationCodes",
                column: "UserId"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "IssuerAsymmetricKeys");

            migrationBuilder.DropTable(name: "OAuthAuthorizationCodes");

            migrationBuilder.DropColumn(
                name: "NativeSessionIdleTimeoutSeconds",
                table: "PlatformSecuritySettings"
            );

            migrationBuilder.DropColumn(
                name: "NativeSessionTtlSeconds",
                table: "PlatformSecuritySettings"
            );

            migrationBuilder.DropColumn(
                name: "RecordSessionIpAddress",
                table: "PlatformSecuritySettings"
            );

            migrationBuilder.DropColumn(name: "Device", table: "AuthTokens");

            migrationBuilder.DropColumn(name: "IpAddress", table: "AuthTokens");

            migrationBuilder.DropColumn(name: "OAuthClientId", table: "AuthTokens");
        }
    }
}
