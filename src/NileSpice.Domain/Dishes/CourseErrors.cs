using NileSpice.Domain.Common;

namespace NileSpice.Domain.Dishes;

public static class CourseErrors
{
    public static readonly Error NameRequired = new("course.name.required", "Name");
    public static readonly Error NameTooLong = new("course.name.too-long", "Name");
    public static readonly Error NameTaken = Error.Conflict("course.name.taken", "Name");
    public static readonly Error NotFound = Error.NotFound("course.not-found");
    public static readonly Error InUse = Error.Conflict("course.in-use");
}
