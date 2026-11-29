using Payments.Api.Domain;

namespace Payments.Tests;

public class PaymentTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 30, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Create_ZeroAmount_Throws() =>
        Assert.Throws<PaymentRuleException>(() => Payment.Create(Guid.NewGuid(), "alice", 0m, "EUR", Now));

    [Fact]
    public void MarkSucceeded_Pending_StoresProviderReference()
    {
        var payment = NewPayment();

        payment.MarkSucceeded("sim_ch_1");

        Assert.Equal(PaymentStatus.Succeeded, payment.Status);
        Assert.Equal("sim_ch_1", payment.ProviderReference);
    }

    [Fact]
    public void MarkSucceeded_AlreadyFailed_Throws()
    {
        var payment = NewPayment();
        payment.MarkFailed("Declined");

        Assert.Throws<PaymentRuleException>(() => payment.MarkSucceeded("sim_ch_1"));
    }

    [Fact]
    public void Cancel_Pending_BlocksLaterConfirmation()
    {
        var payment = NewPayment();

        Assert.True(payment.Cancel());
        Assert.Throws<PaymentRuleException>(() => payment.MarkSucceeded("sim_ch_1"));
    }

    [Fact]
    public void Cancel_AlreadySucceeded_ReturnsFalse()
    {
        var payment = NewPayment();
        payment.MarkSucceeded("sim_ch_1");

        Assert.False(payment.Cancel());
        Assert.Equal(PaymentStatus.Succeeded, payment.Status);
    }

    [Fact]
    public void MarkRefunded_NotSucceeded_Throws() =>
        Assert.Throws<PaymentRuleException>(() => NewPayment().MarkRefunded());

    private static Payment NewPayment() => Payment.Create(Guid.NewGuid(), "alice", 80m, "EUR", Now);
}
