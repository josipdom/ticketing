# ADR 0012: HMAC-signed QR codes

Status: Accepted

## Context
A ticket is shown as a QR code and scanned at the venue entrance. People can screenshot, edit or
invent codes. The scanner must reject fakes quickly, also when the network at the venue is poor.

## Decision
The QR code contains `<ticket id>.<signature>`, where the signature is HMAC-SHA256 of the ticket ID
with a secret key held by the Tickets service. The signature is compared with
`CryptographicOperations.FixedTimeEquals`. Images are generated with QRCoder as PNG data URIs.

## Alternatives
- **Random token only**: also unguessable, but every scan needs a database lookup to tell a fake
  from a real ticket.
- **Asymmetric signature (ECDSA)**: scanners could verify with a public key and never hold the
  secret. Better for third-party scanners, but larger codes and key distribution to manage.

## Consequences
- A forged or edited code is rejected without the database.
- The database is still needed for "already used" (first scan wins), so check-in stays a
  conditional `UPDATE`.
- A leaked key allows forging codes; the key lives in a secret store and can be rotated by
  accepting two keys for a while.
