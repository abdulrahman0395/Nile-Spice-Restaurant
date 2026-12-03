using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NileSpice.Domain.Dishes;

namespace NileSpice.Infrastructure.Persistence;

internal sealed class CourseRepository(AppDbContext db) : ICourseRepository
{
    private const int StillInUse = 547;

    public Task<List<Course>> ListAsync(CancellationToken cancellationToken) =>
        db.Courses.OrderBy(c => c.Position).ThenBy(c => c.Id).ToListAsync(cancellationToken);

    public Task<bool> ExistsAsync(int id, CancellationToken cancellationToken) => db.Courses.AnyAsync(c => c.Id == id, cancellationToken);

    public void Add(Course course) => db.Courses.Add(course);

    public async Task<bool> RemoveAsync(int id, CancellationToken cancellationToken)
    {
        try
        {
            return await db.Courses.Where(c => c.Id == id).ExecuteDeleteAsync(cancellationToken) > 0;
        }
        catch (SqlException e) when (e.Number == StillInUse)
        {
            return false;
        }
    }
}
