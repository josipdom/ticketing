namespace Ticketing.BuildingBlocks.Auth;

public sealed class AuthOptions
{
    public const string SectionName = "Auth";

    // The issuer the browser sees, for example http://localhost:8080/realms/ticketing.
    public required string Authority { get; init; }

    public required string Audience { get; init; }

    // Inside Docker the service reaches Keycloak by its container name, which differs
    // from the public issuer. When set, metadata and signing keys are loaded from here.
    public string? MetadataAddress { get; init; }

    public bool RequireHttpsMetadata { get; init; } = true;
}
