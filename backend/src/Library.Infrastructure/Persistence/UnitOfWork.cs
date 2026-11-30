using Library.Application.Common.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Library.Infrastructure.Persistence;

/// <inheritdoc />
internal sealed class UnitOfWork(LibraryDbContext context) : IUnitOfWork
{
    public async Task SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (ConstraintViolationTranslator.TryTranslate(exception, out var conflict))
        {
            throw conflict!;
        }
    }

    public async Task<T> ExecuteInTransactionAsync<T>(Func<CancellationToken, Task<T>> operation, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(operation);

        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        var result = await operation(cancellationToken);
        await SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return result; // disposing an uncommitted transaction (exception path) rolls it back
    }
}
