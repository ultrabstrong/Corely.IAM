using Corely.DataAccess.Extensions;
using Corely.IAM.Accounts.Models;
using Corely.IAM.Accounts.Processors;
using Corely.IAM.ApiKeys.Processors;
using Corely.IAM.ApiKeys.Providers;
using Corely.IAM.Audits.Models;
using Corely.IAM.Audits.Providers;
using Corely.IAM.BasicAuths.Processors;
using Corely.IAM.DataAccess;
using Corely.IAM.EmailVerifications.Processors;
using Corely.IAM.EmailVerifications.Providers;
using Corely.IAM.FederatedIdentities.Processors;
using Corely.IAM.Groups.Processors;
using Corely.IAM.IdentityProviders.Models;
using Corely.IAM.IdentityProviders.Providers;
using Corely.IAM.IdentityProviders.Types;
using Corely.IAM.Invitations.Processors;
using Corely.IAM.OAuthAuthorizationCodes.Processors;
using Corely.IAM.Passkeys.Processors;
using Corely.IAM.Passkeys.Providers;
using Corely.IAM.PasswordRecoveries.Entities;
using Corely.IAM.PasswordRecoveries.Processors;
using Corely.IAM.Permissions;
using Corely.IAM.Permissions.Processors;
using Corely.IAM.Permissions.Providers;
using Corely.IAM.Platform;
using Corely.IAM.Platform.Models;
using Corely.IAM.Platform.Providers;
using Corely.IAM.RecoveryCodes.Processors;
using Corely.IAM.Roles.Processors;
using Corely.IAM.Security.Models;
using Corely.IAM.Security.Processors;
using Corely.IAM.Security.Providers;
using Corely.IAM.Services;
using Corely.IAM.TotpAuths.Processors;
using Corely.IAM.TotpAuths.Providers;
using Corely.IAM.Users.Processors;
using Corely.IAM.Users.Providers;
using Corely.IAM.Validators;
using Corely.IAM.Validators.FluentValidators;
using Corely.Security.Encryption.Factories;
using Corely.Security.Hashing.Factories;
using Corely.Security.Secrets;
using Corely.Security.Signature.Factories;
using FluentValidation;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Corely.IAM;

public static class ServiceRegistrationExtensions
{
    extension(IServiceCollection serviceCollection)
    {
        public IServiceCollection AddIAMServices(IAMOptions options)
        {
            ArgumentNullException.ThrowIfNull(serviceCollection);
            ArgumentNullException.ThrowIfNull(options);

            if (options.EFConfigurationFactory != null)
            {
                var efConfigurationFactory = options.EFConfigurationFactory;
                serviceCollection.AddKeyedScoped(
                    EFConfigurationKeys.IAM,
                    (sp, _) => efConfigurationFactory(sp)
                );
                serviceCollection.AddKeyedSingleton(
                    EFConfigurationKeys.IAM,
                    new IamCompiledModel(options.CompiledModel)
                );
                serviceCollection.AddDbContext<IamDbContext>();
                serviceCollection.RegisterEntityFrameworkReposAndUoW();
            }
            else
            {
                serviceCollection.RegisterMockReposAndUoW();
            }

            serviceCollection.AddSingleton(TimeProvider.System);

            var registry = new ResourceTypeRegistry();
            foreach (var type in options.CustomResourceTypes.Values)
                registry.Register(type);
            serviceCollection.AddSingleton<IResourceTypeRegistry>(registry);

            serviceCollection.AddValidatorsFromAssemblyContaining<FluentValidationProvider>(
                includeInternalTypes: true
            );
            serviceCollection.AddScoped<IFluentValidatorFactory, FluentValidatorFactory>();
            serviceCollection.AddScoped<IValidationProvider, FluentValidationProvider>();

            serviceCollection.AddSingleton<
                ISymmetricEncryptionProviderFactory,
                SymmetricEncryptionProviderFactory
            >(_ => new SymmetricEncryptionProviderFactory(options.SymmetricEncryptionCode));

            serviceCollection.AddSingleton<
                IAsymmetricEncryptionProviderFactory,
                AsymmetricEncryptionProviderFactory
            >(_ => new AsymmetricEncryptionProviderFactory(options.AsymmetricEncryptionCode));

            serviceCollection.AddSingleton<
                IAsymmetricSignatureProviderFactory,
                AsymmetricSignatureProviderFactory
            >(_ => new AsymmetricSignatureProviderFactory(options.AsymmetricSignatureCode));

            serviceCollection.AddSingleton<IHashProviderFactory, HashProviderFactory>(
                _ => new HashProviderFactory(options.HashCode)
            );
            serviceCollection.AddSingleton(
                new IamHashCodes(options.HashCode, options.TokenHashCode)
            );
            serviceCollection.AddSingleton<ISecretProvider>(_ => new RandomSecretProvider(
                PasswordRecoveryEntity.TOKEN_SECRET_LENGTH
            ));

            serviceCollection.AddSingleton<ISecurityProvider, SecurityProvider>();

            serviceCollection.AddSingleton(_ => options.SecurityConfigurationProvider);
            serviceCollection.Configure<SecurityOptions>(
                options.Configuration.GetSection(SecurityOptions.NAME)
            );
            serviceCollection.AddSingleton(ConfiguredSecurityPolicy.From(options.Configuration));
            serviceCollection.AddSingleton<SecurityPolicyCache>();
            serviceCollection.AddScoped<ISecurityPolicyProvider, SecurityPolicyProvider>();

            serviceCollection.Configure<AuditOptions>(
                options.Configuration.GetSection(AuditOptions.NAME)
            );
            serviceCollection.AddSingleton<AuditSettingsCache>();
            serviceCollection.AddScoped<IAuditPolicy, AuditPolicy>();
            serviceCollection.AddScoped<IAuditProvider, AuditProvider>();
            serviceCollection.AddScoped<IAuditAccessProvider, AuditAccessProvider>();

            serviceCollection.AddScoped<IPlatformAccessProvider, PlatformAccessProvider>();
            serviceCollection.TryAddScoped<IRequestOriginProvider, NoRequestOriginProvider>();
            serviceCollection.AddScoped<ISessionTokenProvider, SessionTokenProvider>();
            serviceCollection.AddScoped<IAuthenticationProvider, AuthenticationProvider>();
            serviceCollection.AddScoped<
                IApiKeyAuthenticationProvider,
                ApiKeyAuthenticationProvider
            >();
            serviceCollection.AddScoped<IReauthenticationProvider, ReauthenticationProvider>();
            serviceCollection.AddScoped<UserContextProvider>();
            serviceCollection.AddScoped<IUserContextProvider>(sp =>
                sp.GetRequiredService<UserContextProvider>()
            );
            serviceCollection.AddScoped<IUserContextSetter>(sp =>
                sp.GetRequiredService<UserContextProvider>()
            );
            serviceCollection.AddScoped<AuthorizationProvider>();
            serviceCollection.AddScoped<IAuthorizationProvider>(sp =>
                sp.GetRequiredService<AuthorizationProvider>()
            );
            serviceCollection.AddScoped<IAuthorizationCacheClearer>(sp =>
                sp.GetRequiredService<AuthorizationProvider>()
            );

            serviceCollection.AddScoped<IRegistrationService, RegistrationService>();
            serviceCollection.Decorate<
                IRegistrationService,
                RegistrationServiceAuthorizationDecorator
            >();
            serviceCollection.Decorate<IRegistrationService, RegistrationServiceAuditDecorator>();
            serviceCollection.Decorate<
                IRegistrationService,
                RegistrationServiceTelemetryDecorator
            >();
            serviceCollection.AddScoped<IDeregistrationService, DeregistrationService>();
            serviceCollection.Decorate<
                IDeregistrationService,
                DeregistrationServiceAuthorizationDecorator
            >();
            serviceCollection.Decorate<
                IDeregistrationService,
                DeregistrationServiceAuditDecorator
            >();
            serviceCollection.Decorate<
                IDeregistrationService,
                DeregistrationServiceTelemetryDecorator
            >();
            serviceCollection.AddScoped<IRetrievalService, RetrievalService>();
            serviceCollection.Decorate<IRetrievalService, RetrievalServiceAuditDecorator>();
            serviceCollection.Decorate<IRetrievalService, RetrievalServiceTelemetryDecorator>();
            serviceCollection.AddScoped<IPlatformService, PlatformService>();
            serviceCollection.AddScoped<PlatformSupportDefaults>();
            serviceCollection.Decorate<IPlatformService, PlatformServiceAuthorizationDecorator>();
            serviceCollection.Decorate<IPlatformService, PlatformServiceAuditDecorator>();
            serviceCollection.AddHostedService<PlatformDefaultsStartup>();
            serviceCollection.AddHostedService<OwnerDefaultsStartup>();
            serviceCollection.AddHostedService<SecurityPolicyStartup>();
            serviceCollection.AddScoped<IModificationService, ModificationService>();
            serviceCollection.Decorate<
                IModificationService,
                ModificationServiceAuthorizationDecorator
            >();
            serviceCollection.Decorate<IModificationService, ModificationServiceAuditDecorator>();
            serviceCollection.Decorate<
                IModificationService,
                ModificationServiceTelemetryDecorator
            >();
            serviceCollection.AddScoped<AuthenticationService>();
            serviceCollection.AddScoped<IAuthenticationService>(sp =>
                sp.GetRequiredService<AuthenticationService>()
            );
            serviceCollection.Decorate<
                IAuthenticationService,
                AuthenticationServiceAuditDecorator
            >();
            serviceCollection.Decorate<
                IAuthenticationService,
                AuthenticationServiceTelemetryDecorator
            >();

            serviceCollection.AddScoped<IMfaService, MfaService>();
            serviceCollection.Decorate<IMfaService, MfaServiceAuthorizationDecorator>();
            serviceCollection.Decorate<IMfaService, MfaServiceAuditDecorator>();
            serviceCollection.Decorate<IMfaService, MfaServiceTelemetryDecorator>();

            serviceCollection.AddScoped<IFederatedIdentityService, FederatedIdentityService>();
            serviceCollection.Decorate<
                IFederatedIdentityService,
                FederatedIdentityServiceAuthorizationDecorator
            >();
            serviceCollection.Decorate<
                IFederatedIdentityService,
                FederatedIdentityServiceAuditDecorator
            >();
            serviceCollection.Decorate<
                IFederatedIdentityService,
                FederatedIdentityServiceTelemetryDecorator
            >();

            serviceCollection.AddScoped<IFederatedSignInService, FederatedSignInService>();
            serviceCollection.Decorate<
                IFederatedSignInService,
                FederatedSignInServiceAuditDecorator
            >();
            serviceCollection.Decorate<
                IFederatedSignInService,
                FederatedSignInServiceTelemetryDecorator
            >();

            serviceCollection.AddScoped<IOpenIdProviderService, OpenIdProviderService>();
            serviceCollection.Decorate<
                IOpenIdProviderService,
                OpenIdProviderServiceAuthorizationDecorator
            >();
            serviceCollection.Decorate<
                IOpenIdProviderService,
                OpenIdProviderServiceAuditDecorator
            >();
            serviceCollection.Decorate<
                IOpenIdProviderService,
                OpenIdProviderServiceTelemetryDecorator
            >();

            serviceCollection.AddScoped<IInvitationService, InvitationService>();
            serviceCollection.Decorate<IInvitationService, InvitationServiceAuditDecorator>();
            serviceCollection.Decorate<IInvitationService, InvitationServiceTelemetryDecorator>();

            serviceCollection.AddScoped<IPasswordRecoveryService, PasswordRecoveryService>();
            serviceCollection.Decorate<
                IPasswordRecoveryService,
                PasswordRecoveryServiceAuditDecorator
            >();
            serviceCollection.Decorate<
                IPasswordRecoveryService,
                PasswordRecoveryServiceTelemetryDecorator
            >();

            serviceCollection.AddScoped<IEmailVerificationService, EmailVerificationService>();
            serviceCollection.Decorate<
                IEmailVerificationService,
                EmailVerificationServiceAuthorizationDecorator
            >();
            serviceCollection.Decorate<
                IEmailVerificationService,
                EmailVerificationServiceAuditDecorator
            >();
            serviceCollection.Decorate<
                IEmailVerificationService,
                EmailVerificationServiceTelemetryDecorator
            >();

            serviceCollection.AddScoped<IAuditService, AuditService>();
            serviceCollection.Decorate<IAuditService, AuditServiceAuthorizationDecorator>();
            serviceCollection.Decorate<IAuditService, AuditServiceAuditDecorator>();
            serviceCollection.Decorate<IAuditService, AuditServiceTelemetryDecorator>();

            serviceCollection.AddScoped<IUserOwnershipProcessor, UserOwnershipProcessor>();

            serviceCollection.AddScoped<IAccountProcessor, AccountProcessor>();
            serviceCollection.Decorate<IAccountProcessor, AccountProcessorAuthorizationDecorator>();
            serviceCollection.Decorate<IAccountProcessor, AccountProcessorTelemetryDecorator>();

            serviceCollection.AddSingleton(
                new AccountDeletionPolicy(options.PurgesAccountDataOnDeletion)
            );
            serviceCollection.AddScoped<IAccountClosureProcessor, AccountClosureProcessor>();
            serviceCollection.Decorate<
                IAccountClosureProcessor,
                AccountClosureProcessorAuthorizationDecorator
            >();
            serviceCollection.Decorate<
                IAccountClosureProcessor,
                AccountClosureProcessorTelemetryDecorator
            >();

            serviceCollection.AddScoped<IKeyRotationProcessor, KeyRotationProcessor>();
            serviceCollection.Decorate<
                IKeyRotationProcessor,
                KeyRotationProcessorAuthorizationDecorator
            >();
            serviceCollection.Decorate<
                IKeyRotationProcessor,
                KeyRotationProcessorTelemetryDecorator
            >();

            serviceCollection.AddScoped<IAccountKeyProcessor, AccountKeyProcessor>();
            serviceCollection.Decorate<
                IAccountKeyProcessor,
                AccountKeyProcessorAuthorizationDecorator
            >();
            serviceCollection.Decorate<
                IAccountKeyProcessor,
                AccountKeyProcessorTelemetryDecorator
            >();

            serviceCollection.AddScoped<IIssuerKeyProcessor, IssuerKeyProcessor>();
            serviceCollection.Decorate<IIssuerKeyProcessor, IssuerKeyProcessorTelemetryDecorator>();
            serviceCollection.AddScoped<IIdTokenProvider, IdTokenProvider>();

            serviceCollection.AddScoped<
                IOAuthAuthorizationCodeProcessor,
                OAuthAuthorizationCodeProcessor
            >();
            serviceCollection.Decorate<
                IOAuthAuthorizationCodeProcessor,
                OAuthAuthorizationCodeProcessorAuthorizationDecorator
            >();
            serviceCollection.Decorate<
                IOAuthAuthorizationCodeProcessor,
                OAuthAuthorizationCodeProcessorTelemetryDecorator
            >();

            serviceCollection.AddScoped<IUserProcessor, UserProcessor>();
            serviceCollection.Decorate<IUserProcessor, UserProcessorAuthorizationDecorator>();
            serviceCollection.Decorate<IUserProcessor, UserProcessorTelemetryDecorator>();

            serviceCollection.AddScoped<BasicAuthProcessor>();
            serviceCollection.AddScoped<IBasicAuthProcessor>(sp =>
                sp.GetRequiredService<BasicAuthProcessor>()
            );
            serviceCollection.Decorate<
                IBasicAuthProcessor,
                BasicAuthProcessorAuthorizationDecorator
            >();
            serviceCollection.Decorate<IBasicAuthProcessor, BasicAuthProcessorTelemetryDecorator>();

            serviceCollection.AddScoped<IGroupProcessor, GroupProcessor>();
            serviceCollection.Decorate<IGroupProcessor, GroupProcessorAuthorizationDecorator>();
            serviceCollection.Decorate<IGroupProcessor, GroupProcessorTelemetryDecorator>();

            serviceCollection.AddScoped<IApiKeyProcessor, ApiKeyProcessor>();
            serviceCollection.Decorate<IApiKeyProcessor, ApiKeyProcessorAuthorizationDecorator>();
            serviceCollection.Decorate<IApiKeyProcessor, ApiKeyProcessorTelemetryDecorator>();

            serviceCollection.AddScoped<IRoleProcessor, RoleProcessor>();
            serviceCollection.Decorate<IRoleProcessor, RoleProcessorAuthorizationDecorator>();
            serviceCollection.Decorate<IRoleProcessor, RoleProcessorTelemetryDecorator>();

            serviceCollection.AddScoped<IPermissionProcessor, PermissionProcessor>();
            serviceCollection.Decorate<
                IPermissionProcessor,
                PermissionProcessorAuthorizationDecorator
            >();
            serviceCollection.Decorate<
                IPermissionProcessor,
                PermissionProcessorTelemetryDecorator
            >();

            serviceCollection.AddScoped<IInvitationProcessor, InvitationProcessor>();
            serviceCollection.Decorate<
                IInvitationProcessor,
                InvitationProcessorAuthorizationDecorator
            >();
            serviceCollection.Decorate<
                IInvitationProcessor,
                InvitationProcessorTelemetryDecorator
            >();

            serviceCollection.AddScoped<IPasswordRecoveryProcessor, PasswordRecoveryProcessor>();
            serviceCollection.Decorate<
                IPasswordRecoveryProcessor,
                PasswordRecoveryProcessorTelemetryDecorator
            >();

            serviceCollection.AddScoped<EmailVerificationRequirement>();
            serviceCollection.AddScoped<IEmailVerificationProcessor, EmailVerificationProcessor>();
            serviceCollection.Decorate<
                IEmailVerificationProcessor,
                EmailVerificationProcessorTelemetryDecorator
            >();

            serviceCollection.AddSingleton<ITotpProvider, TotpProvider>();
            serviceCollection.AddScoped<ITotpAuthProcessor, TotpAuthProcessor>();
            serviceCollection.Decorate<
                ITotpAuthProcessor,
                TotpAuthProcessorAuthorizationDecorator
            >();
            serviceCollection.Decorate<ITotpAuthProcessor, TotpAuthProcessorTelemetryDecorator>();

            serviceCollection.AddScoped<IRecoveryCodeProcessor, RecoveryCodeProcessor>();
            serviceCollection.Decorate<
                IRecoveryCodeProcessor,
                RecoveryCodeProcessorAuthorizationDecorator
            >();
            serviceCollection.Decorate<
                IRecoveryCodeProcessor,
                RecoveryCodeProcessorTelemetryDecorator
            >();

            serviceCollection.AddSingleton<IWebAuthnProvider, WebAuthnProvider>();
            serviceCollection.AddScoped<IPasskeyProcessor, PasskeyProcessor>();
            serviceCollection.Decorate<IPasskeyProcessor, PasskeyProcessorAuthorizationDecorator>();
            serviceCollection.Decorate<IPasskeyProcessor, PasskeyProcessorTelemetryDecorator>();
            serviceCollection.AddScoped<ISecondFactorProvider, SecondFactorProvider>();

            serviceCollection.TryAddSingleton(_ => FederationHttp.Create());
            serviceCollection.AddSingleton<IFederationClient, FederationClient>();
            serviceCollection.AddSingleton<IdentityProviderCatalog>();
            serviceCollection.AddSingleton<IdentityProviderCredentialCipher>();
            serviceCollection.AddSingleton<IdentityProviderSettingsCache>();
            serviceCollection.AddSingleton(ConfiguredIdentityProviders.From(options.Configuration));
            serviceCollection.AddScoped<
                IIdentityProviderSettingsProvider,
                IdentityProviderSettingsProvider
            >();
            serviceCollection.AddScoped<IFederatedIdentityProcessor, FederatedIdentityProcessor>();
            serviceCollection.Decorate<
                IFederatedIdentityProcessor,
                FederatedIdentityProcessorAuthorizationDecorator
            >();
            serviceCollection.Decorate<
                IFederatedIdentityProcessor,
                FederatedIdentityProcessorTelemetryDecorator
            >();

            return serviceCollection;
        }
    }
}
