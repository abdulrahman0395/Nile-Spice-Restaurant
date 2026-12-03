using NileSpice.Domain.Common;

namespace NileSpice.Domain.Dishes;

/// <summary>A part of the menu, such as starters. Admins choose which ones there are.</summary>
public sealed class Course
{
    public const int MaxNameLength = 60;

    // For EF Core.
    private Course()
    {
    }

    public int Id { get; private set; }

    public LocalizedText Name { get; private set; } = null!;

    /// <summary>Where it comes on the menu. Smaller numbers come first.</summary>
    public int Position { get; private set; }

    public static Result<Course> Create(LocalizedText name, int position)
    {
        var course = new Course { Position = position };
        var result = course.Rename(name);
        return result.IsSuccess ? course : Result<Course>.Failure(result.Errors);
    }

    public Result Rename(LocalizedText name)
    {
        if (name.English.Length == 0) return Result.Failure(CourseErrors.NameRequired);
        if (name.English.Length > MaxNameLength || name.Arabic?.Length > MaxNameLength) return Result.Failure(CourseErrors.NameTooLong);

        Name = name;
        return Result.Success();
    }

    public void MoveTo(int position) => Position = position;

    /// <summary>Two courses with the same name in either language would look like a mistake on the menu.</summary>
    public bool HasSameName(LocalizedText name) =>
        string.Equals(Name.English, name.English, StringComparison.OrdinalIgnoreCase) || (Name.Arabic is not null && Name.Arabic == name.Arabic);
}
