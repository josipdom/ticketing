using System.Diagnostics.CodeAnalysis;
using System.Security.Cryptography;
using System.Text;

namespace Tickets.Api.Tickets;

public sealed class TicketSigningOptions
{
    public const string SectionName = "Tickets";

    public required string SigningKey { get; init; }
}

// The QR code contains "<ticket id>.<signature>". A scanner can reject a forged or edited code
// without a database lookup; the database is still needed to know whether it was already used.
public sealed class TicketCodeSigner(TicketSigningOptions options)
{
    private readonly byte[] _key = Encoding.UTF8.GetBytes(options.SigningKey);

    public string CreateCode(Guid ticketId)
    {
        var id = ticketId.ToString("N");
        return $"{id}.{Sign(id)}";
    }

    public bool TryReadCode(string code, [NotNullWhen(true)] out Guid? ticketId)
    {
        ticketId = null;
        var parts = code.Split('.');
        if (parts.Length != 2 || !Guid.TryParseExact(parts[0], "N", out var id))
            return false;

        // Constant-time comparison, so the signature cannot be guessed byte by byte from timing.
        var expected = Encoding.ASCII.GetBytes(Sign(parts[0]));
        if (!CryptographicOperations.FixedTimeEquals(expected, Encoding.ASCII.GetBytes(parts[1])))
            return false;

        ticketId = id;
        return true;
    }

    private string Sign(string value) =>
        Base64Url(HMACSHA256.HashData(_key, Encoding.UTF8.GetBytes(value)));

    private static string Base64Url(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
