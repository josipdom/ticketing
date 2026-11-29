using Booking.Application.Abstractions;
using Booking.Application.Exceptions;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Booking.Infrastructure.Persistence;

internal sealed class UnitOfWork(BookingDbContext dbContext) : IUnitOfWork
{
    public async Task ExecuteInTransactionAsync(Func<CancellationToken, Task> work, CancellationToken cancellationToken)
    {
        // A message consumer already opened a transaction that also covers its inbox record.
        // Joining it keeps the handler's changes and the inbox entry atomic.
        if (dbContext.Database.CurrentTransaction is not null)
        {
            await work(cancellationToken);
            return;
        }

        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            await work(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            dbContext.ChangeTracker.Clear();
            throw;
        }
    }

    public async Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ConcurrencyConflictException();
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation
        } postgres)
        {
            throw postgres.ConstraintName switch
            {
                BookingDbContext.OneActiveHoldIndex => new ActiveHoldExistsException(),
                BookingDbContext.OrderIdempotencyIndex => new DuplicateIdempotencyKeyException(),
                _ => exception
            };
        }
    }
}
