using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Ticketing.BuildingBlocks.Auth;

public static class AuthenticationExtensions
{
    public const string OrganizerPolicy = "organizer";

    // Every service validates the token itself instead of trusting the gateway.
    // Keys come from the identity provider's JWKS endpoint and rotate without a deployment.
    public static IServiceCollection AddKeycloakAuthentication(this IServiceCollection services, IConfiguration configuration)
    {
        var options = configuration.GetSection(AuthOptions.SectionName).Get<AuthOptions>()
            ?? throw new InvalidOperationException("Auth settings are not configured.");

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(bearer =>
            {
                bearer.Authority = options.Authority;
                bearer.Audience = options.Audience;
                bearer.RequireHttpsMetadata = options.RequireHttpsMetadata;
                bearer.MapInboundClaims = false;
                bearer.TokenValidationParameters.ValidIssuer = options.Authority;
                bearer.TokenValidationParameters.NameClaimType = "preferred_username";
                bearer.TokenValidationParameters.RoleClaimType = "roles";

                if (options.MetadataAddress is not null)
                    bearer.MetadataAddress = options.MetadataAddress;
            });

        services.AddAuthorizationBuilder()
            .AddPolicy(OrganizerPolicy, policy => policy.RequireRole("organizer"));

        return services;
    }

    public static string GetUserId(this ClaimsPrincipal user) =>
        user.FindFirstValue("sub") ?? throw new InvalidOperationException("The token has no 'sub' claim.");
}
