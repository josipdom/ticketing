using Tickets.Api.Tickets;

namespace Tickets.Tests;

public class TicketCodeSignerTests
{
    private readonly TicketCodeSigner _signer = new(new TicketSigningOptions { SigningKey = "test-signing-key-test-signing-key" });

    [Fact]
    public void TryReadCode_CodeItCreated_ReturnsTicketId()
    {
        var ticketId = Guid.NewGuid();

        Assert.True(_signer.TryReadCode(_signer.CreateCode(ticketId), out var read));
        Assert.Equal(ticketId, read);
    }

    [Fact]
    public void TryReadCode_TicketIdChanged_IsRejected()
    {
        var signature = _signer.CreateCode(Guid.NewGuid()).Split('.')[1];
        var forged = $"{Guid.NewGuid():N}.{signature}";

        Assert.False(_signer.TryReadCode(forged, out _));
    }

    [Fact]
    public void TryReadCode_SignedWithAnotherKey_IsRejected()
    {
        var other = new TicketCodeSigner(new TicketSigningOptions { SigningKey = "another-key-another-key-another" });

        Assert.False(_signer.TryReadCode(other.CreateCode(Guid.NewGuid()), out _));
    }

    [Theory]
    [InlineData("")]
    [InlineData("not-a-code")]
    [InlineData("a.b.c")]
    public void TryReadCode_Malformed_IsRejected(string code) =>
        Assert.False(_signer.TryReadCode(code, out _));
}
