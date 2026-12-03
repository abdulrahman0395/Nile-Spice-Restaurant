namespace NileSpice.Application.Abstractions;

/// <summary>Unit of work: saves everything a handler changed in one go.</summary>
public interface IUnitOfWork
{
    Task SaveChangesAsync(CancellationToken cancellationToken);
}
