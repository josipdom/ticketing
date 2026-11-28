# ADR 0004: Keycloak as identity provider, token validation in every service

Status: Accepted

## Context
Customers and organizers need to log in. Services need to know who the caller is and what role
they have.

## Decision
- Keycloak issues tokens (OpenID Connect). The web app uses the authorization code flow with PKCE.
- Every service validates the JWT itself (signature from JWKS, issuer, audience `ticketing-api`,
  lifetime). Roles come from a flat `roles` claim added by a Keycloak mapper.
- In Docker the public issuer (`localhost:8080`) differs from the internal address (`keycloak:8080`),
  so services load metadata from the internal address and validate the public issuer.

## Alternatives
- **Own token endpoint with a symmetric key.** Fine for a demo, but no real login, no key rotation,
  and every service would need the secret.
- **Validate only at the gateway** and pass user headers inside. Less work per service, but any
  component that can reach a service directly can impersonate a user.
- **A cloud identity provider** (Cognito, Entra ID, Auth0). Good for production; Keycloak runs
  locally in Docker with no account.

## Consequences
- No password handling in our code. GDPR data requests touch one system.
- Keycloak is one more container to run and must be highly available in production.
