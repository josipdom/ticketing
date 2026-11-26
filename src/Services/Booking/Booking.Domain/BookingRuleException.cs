namespace Booking.Domain;

public sealed class BookingRuleException(string message) : Exception(message);
