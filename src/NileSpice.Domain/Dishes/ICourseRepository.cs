namespace NileSpice.Domain.Dishes;

public interface ICourseRepository
{
    /// <summary>In menu order.</summary>
    Task<List<Course>> ListAsync(CancellationToken cancellationToken);

    Task<bool> ExistsAsync(int id, CancellationToken cancellationToken);

    void Add(Course course);

    /// <summary>False when a dish is still in the course.</summary>
    Task<bool> RemoveAsync(int id, CancellationToken cancellationToken);
}
