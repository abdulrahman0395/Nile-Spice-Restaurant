namespace NileSpice.Application.Menu;

/// <summary>Reads dishes together with their ratings. Changes go through the repositories instead.</summary>
public interface IMenuReader
{
    /// <summary>In menu order, with the empty ones.</summary>
    Task<IReadOnlyList<CourseDto>> ListCoursesAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<MenuItem>> ListAsync(int? customerId, CancellationToken cancellationToken);

    /// <summary>Best average first. Dishes nobody rated come last.</summary>
    Task<IReadOnlyList<MenuItem>> ListTopAsync(int count, CancellationToken cancellationToken);

    Task<MenuItem?> FindAsync(int dishId, int? customerId, CancellationToken cancellationToken);
}
