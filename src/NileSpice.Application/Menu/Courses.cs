using NileSpice.Application.Abstractions;
using NileSpice.Application.Abstractions.Messaging;
using NileSpice.Application.Messaging;
using NileSpice.Domain.Activities;
using NileSpice.Domain.Common;
using NileSpice.Domain.Dishes;
using NileSpice.Domain.Users;

namespace NileSpice.Application.Menu;

[RequireSignIn(Permission.EditMenu)]
public sealed record ListCoursesQuery : IQuery<IReadOnlyList<CourseDto>>;

[RequireSignIn(Permission.EditMenu)]
public sealed record AddCourseCommand(LocalizedText Name) : ICommand, ITracked
{
    public TrackedAction Describe(Result result) => new(ActivityKind.AddCourse, Subject: Name.English);
}

[RequireSignIn(Permission.EditMenu)]
public sealed record RenameCourseCommand(int Id, LocalizedText Name) : ICommand, ITracked
{
    public TrackedAction Describe(Result result) => new(ActivityKind.EditCourse, Subject: Name.English);
}

/// <summary>Swaps places with the course above or below. Returns the name of the course that moved.</summary>
[RequireSignIn(Permission.EditMenu)]
public sealed record MoveCourseCommand(int Id, bool Up) : ICommand<LocalizedText>, ITracked
{
    public TrackedAction Describe(Result result) =>
        new(ActivityKind.EditCourse, Subject: result is Result<LocalizedText> { IsSuccess: true } moved ? moved.Value.English : null);
}

[RequireSignIn(Permission.EditMenu)]
public sealed record DeleteCourseCommand(int Id) : ICommand<LocalizedText>, ITracked
{
    public TrackedAction Describe(Result result) =>
        new(ActivityKind.DeleteCourse, Subject: result is Result<LocalizedText> { IsSuccess: true } deleted ? deleted.Value.English : null);
}

internal sealed class ListCoursesHandler(IMenuReader menu) : IRequestHandler<ListCoursesQuery, Result<IReadOnlyList<CourseDto>>>
{
    public async Task<Result<IReadOnlyList<CourseDto>>> Handle(ListCoursesQuery request, CancellationToken cancellationToken) =>
        Result<IReadOnlyList<CourseDto>>.Success(await menu.ListCoursesAsync(cancellationToken));
}

internal sealed class AddCourseHandler(ICourseRepository courses, IUnitOfWork unitOfWork) : IRequestHandler<AddCourseCommand, Result>
{
    public async Task<Result> Handle(AddCourseCommand request, CancellationToken cancellationToken)
    {
        var all = await courses.ListAsync(cancellationToken);
        if (all.Exists(c => c.HasSameName(request.Name))) return Result.Failure(CourseErrors.NameTaken);

        var created = Course.Create(request.Name, all.Select(c => c.Position).DefaultIfEmpty().Max() + 1);
        if (created.IsFailure) return Result.Failure(created.Errors);

        courses.Add(created.Value);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

internal sealed class RenameCourseHandler(ICourseRepository courses, IUnitOfWork unitOfWork) : IRequestHandler<RenameCourseCommand, Result>
{
    public async Task<Result> Handle(RenameCourseCommand request, CancellationToken cancellationToken)
    {
        var all = await courses.ListAsync(cancellationToken);
        var course = all.Find(c => c.Id == request.Id);
        if (course is null) return Result.Failure(CourseErrors.NotFound);
        if (all.Exists(c => c != course && c.HasSameName(request.Name))) return Result.Failure(CourseErrors.NameTaken);

        var renamed = course.Rename(request.Name);
        if (renamed.IsSuccess) await unitOfWork.SaveChangesAsync(cancellationToken);
        return renamed;
    }
}

internal sealed class MoveCourseHandler(ICourseRepository courses, IUnitOfWork unitOfWork) : IRequestHandler<MoveCourseCommand, Result<LocalizedText>>
{
    public async Task<Result<LocalizedText>> Handle(MoveCourseCommand request, CancellationToken cancellationToken)
    {
        var all = await courses.ListAsync(cancellationToken);
        var from = all.FindIndex(c => c.Id == request.Id);
        if (from < 0) return CourseErrors.NotFound;

        var course = all[from];
        var to = Math.Clamp(request.Up ? from - 1 : from + 1, 0, all.Count - 1);
        all.RemoveAt(from);
        all.Insert(to, course);
        for (var i = 0; i < all.Count; i++) all[i].MoveTo(i + 1);

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return course.Name;
    }
}

internal sealed class DeleteCourseHandler(ICourseRepository courses) : IRequestHandler<DeleteCourseCommand, Result<LocalizedText>>
{
    public async Task<Result<LocalizedText>> Handle(DeleteCourseCommand request, CancellationToken cancellationToken)
    {
        var course = (await courses.ListAsync(cancellationToken)).Find(c => c.Id == request.Id);
        if (course is null) return CourseErrors.NotFound;

        return await courses.RemoveAsync(course.Id, cancellationToken) ? course.Name : CourseErrors.InUse;
    }
}
