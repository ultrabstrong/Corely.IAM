using System.Net;
using System.Security.Cryptography;
using Corely.DataAccess.EntityFramework.Configurations;
using Corely.IAM.DataAccess;
using Corely.IAM.Models;
using Corely.IAM.Services;
using Corely.IAM.Users.Entities;
using Corely.IAM.WebApp.Auditing;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Corely.IAM.Web.E2ETests.Infrastructure;

public sealed class BrowserAppFactory : WebApplicationFactory<Program>
{
    public const string USERNAME = "owner";
    public const string EMAIL = "owner@example.com";
    public const string PASSWORD = "Test1234";
    public const string RELYING_PARTY_ID = "localhost";

    private readonly string _databasePath = Path.Combine(
        Path.GetTempPath(),
        $"corely-iam-browser-{Guid.NewGuid():N}.db"
    );

    private readonly bool _openId;
    private readonly int _port;

    public BrowserAppFactory(bool openId = false)
    {
        _openId = openId;
        _port = openId ? FreeLoopbackPort() : 0;
        UseKestrel(options => options.Listen(IPAddress.Loopback, _port));
    }

    public Uri RootUri { get; private set; } = null!;

    public string OpenIdIssuer => $"http://{IPAddress.Loopback}:{_port}";

    private string ConnectionString => $"Data Source={_databasePath};Pooling=False";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(Environments.Development);
        foreach (
            var (key, value) in new Dictionary<string, string>
            {
                ["ConnectionStrings:DefaultConnection"] = ConnectionString,
                ["Database:Provider"] = "mssql",
                ["Security:SystemKey"] = CreateSystemKey(),
                ["SecurityOptions:RequireVerifiedEmail"] = "false",
                ["SecurityOptions:PasskeyRelyingPartyId"] = RELYING_PARTY_ID,
                ["SecurityOptions:PasskeyRelyingPartyName"] = "Corely IAM browser tests",
                ["DemoFeatures:PlatformOwnerTotpSecret"] = "",
            }
        )
        {
            builder.UseSetting(key, value);
        }
        if (_openId)
            builder.UseSetting(WebApp.WebAppOpenId.ISSUER_KEY, OpenIdIssuer);

        builder.ConfigureTestServices(services =>
        {
            services.RemoveAllKeyed<IEFConfiguration>(EFConfigurationKeys.IAM);
            services.AddKeyedSingleton<IEFConfiguration>(
                EFConfigurationKeys.IAM,
                (_, _) => new SqliteFileConfiguration(ConnectionString)
            );
            foreach (
                var cleanup in services
                    .Where(d => d.ImplementationType == typeof(AuditCleanupService))
                    .ToList()
            )
            {
                services.Remove(cleanup);
            }
            services.AddLogging(logging => logging.SetMinimumLevel(LogLevel.Warning));
        });
    }

    public async Task StartAsync()
    {
        await using (var context = new IamDbContext(new SqliteFileConfiguration(ConnectionString)))
            await context.Database.EnsureCreatedAsync();

        StartServer();

        Guid userId;
        using (var scope = Services.CreateScope())
        {
            var registered = await scope
                .ServiceProvider.GetRequiredService<IRegistrationService>()
                .RegisterUserAsync(new RegisterUserRequest(USERNAME, EMAIL, PASSWORD));
            if (registered.ResultCode != RegisterUserResultCode.Success)
                throw new InvalidOperationException(registered.Message);
            userId = registered.CreatedUserId;
        }

        using (var scope = Services.CreateScope())
        {
            var signIn = await scope
                .ServiceProvider.GetRequiredService<IAuthenticationService>()
                .SignInAsync(new SignInRequest(USERNAME, PASSWORD, "seed-device"));
            if (signIn.ResultCode != SignInResultCode.Success)
                throw new InvalidOperationException(signIn.Message);
            var account = await scope
                .ServiceProvider.GetRequiredService<IRegistrationService>()
                .RegisterAccountAsync(new RegisterAccountRequest("Browser test account", userId));
            if (account.ResultCode != RegisterAccountResultCode.Success)
                throw new InvalidOperationException(account.Message);
        }

        var address = Services
            .GetRequiredService<IServer>()
            .Features.Get<IServerAddressesFeature>()!
            .Addresses.First();
        RootUri = new UriBuilder(address)
        {
            Host = _openId ? IPAddress.Loopback.ToString() : RELYING_PARTY_ID,
        }.Uri;
    }

    private static int FreeLoopbackPort()
    {
        var listener = new System.Net.Sockets.TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }

    public async Task<int> PasskeyCountAsync()
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<IamDbContext>();
        return await db.Passkeys.CountAsync(p =>
            db.Set<UserEntity>().Any(u => u.Id == p.UserId && u.Username == USERNAME)
        );
    }

    private static string CreateSystemKey()
    {
        using var aes = Aes.Create();
        aes.GenerateKey();
        return Convert.ToBase64String(aes.Key);
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
        {
            SqliteConnection.ClearAllPools();
            File.Delete(_databasePath);
        }
    }

    private sealed class SqliteFileConfiguration(string connectionString)
        : EFSqliteConfigurationBase(connectionString)
    {
        public override void Configure(DbContextOptionsBuilder optionsBuilder) =>
            optionsBuilder.UseSqlite(connectionString);
    }
}
