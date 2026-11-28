# ADR 0008: Blazor WebAssembly served by the gateway

Status: Accepted

## Context
The browser app calls two services and a SignalR hub, and must log in with Keycloak.

## Decision
The gateway (YARP) serves the Blazor WebAssembly files and proxies `/api/catalog`, `/api/booking`
and `/hubs` to the services. The browser sees one origin.

## Alternatives
- **Separate static hosting** (S3 + CloudFront) and CORS on the services. Common in production and
  cheaper for static files; more configuration locally.
- **Blazor Server or a JavaScript framework.** Blazor Server keeps a connection per user on the
  server, which conflicts with the stateless goal. A JavaScript framework is a valid choice for a
  frontend team; Blazor keeps the demo in one language.

## Consequences
- No CORS, cookies or tokens across origins. The gateway is the single entry point.
- In AWS the static files can move behind CloudFront without changing the app.
