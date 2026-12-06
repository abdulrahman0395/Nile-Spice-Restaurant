using NileSpice.Application.Abstractions;
using NileSpice.Application.Abstractions.Identity;
using NileSpice.Application.Abstractions.Messaging;
using NileSpice.Application.Messaging;
using NileSpice.Domain.Activities;
using NileSpice.Domain.Common;
using NileSpice.Domain.Dishes;
using NileSpice.Domain.Users;

namespace NileSpice.Application.Menu;

/// <summary>An uploaded photo is used instead of the link in the details.</summary>
[RequireSignIn(Permission.EditMenu)]
public sealed record AddDishCommand(DishDetails Details, PhotoUpload? Photo = null) : ICommand<DishDto>, ITracked
{
    public TrackedAction Describe(Result result) => new(ActivityKind.AddDish, Subject: Details.Name.English);
}

[RequireSignIn(Permission.EditMenu)]
public sealed record EditDishCommand(int Id, DishDetails Details, PhotoUpload? Photo = null) : ICommand<DishDto>, ITracked
{
    public TrackedAction Describe(Result result) => new(ActivityKind.EditDish, Subject: Details.Name.English);
}

[RequireSignIn(Permission.PriceMenu)]
public sealed record DeleteDishCommand(int Id) : ICommand<DishDto>, ITracked
{
    public TrackedAction Describe(Result result) =>
        new(ActivityKind.DeleteDish, Subject: result is Result<DishDto> { IsSuccess: true } deleted ? deleted.Value.Name.English : null);
}

internal sealed class AddDishHandler(IDishRepository dishes, ICourseRepository courses, IUnitOfWork unitOfWork, PhotoChange photo, ICurrentUser me)
    : IRequestHandler<AddDishCommand, Result<DishDto>>
{
    public async Task<Result<DishDto>> Handle(AddDishCommand request, CancellationToken cancellationToken)
    {
        if (!me.MayShow(request.Photo, request.Details.Photo, current: null)) return DishErrors.PhotoElsewhere;

        return await photo.ApplyAsync<Result<DishDto>>(request.Photo, request.Details.Photo, oldLink: null, async link =>
        {
            var created = Dish.Create(request.Details with { Photo = link ?? "" });
            if (created.IsFailure) return Result<DishDto>.Failure(created.Errors);
            if (!await courses.ExistsAsync(request.Details.CourseId, cancellationToken)) return DishErrors.CourseInvalid;

            dishes.Add(created.Value);
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return DishDto.From(created.Value);
        }, cancellationToken);
    }
}

internal sealed class EditDishHandler(IDishRepository dishes, ICourseRepository courses, IUnitOfWork unitOfWork, PhotoChange photo, ICurrentUser me)
    : IRequestHandler<EditDishCommand, Result<DishDto>>
{
    public async Task<Result<DishDto>> Handle(EditDishCommand request, CancellationToken cancellationToken)
    {
        var dish = await dishes.FindAsync(request.Id, cancellationToken);
        if (dish is null) return DishErrors.NotFound;
        if (request.Details.Price != dish.Price && !me.Can(Permission.PriceMenu)) return DishErrors.PriceLocked;
        if (!me.MayShow(request.Photo, request.Details.Photo, dish.Photo)) return DishErrors.PhotoElsewhere;

        return await photo.ApplyAsync<Result<DishDto>>(request.Photo, request.Details.Photo, dish.Photo, async link =>
        {
            if (!await courses.ExistsAsync(request.Details.CourseId, cancellationToken)) return DishErrors.CourseInvalid;

            var updated = dish.Update(request.Details with { Photo = link ?? "" });
            if (updated.IsFailure) return Result<DishDto>.Failure(updated.Errors);

            await unitOfWork.SaveChangesAsync(cancellationToken);
            return DishDto.From(dish);
        }, cancellationToken);
    }
}

internal static class DishPhotoRule
{
    /// <summary>
    /// A photo on another site is fetched from there by every guest's browser, so only those who edit the site may pick one,
    /// as with their own photo. Uploads, paths on this site and the photo the dish already has are fine for anyone.
    /// </summary>
    public static bool MayShow(this ICurrentUser me, PhotoUpload? upload, string? link, string? current) =>
        upload is not null || !PhotoLink.IsElsewhere(link) || link!.Trim() == current || me.Can(Permission.EditSite);
}

internal sealed class DeleteDishHandler(IDishRepository dishes, IUnitOfWork unitOfWork, PhotoChange photo) : IRequestHandler<DeleteDishCommand, Result<DishDto>>
{
    public async Task<Result<DishDto>> Handle(DeleteDishCommand request, CancellationToken cancellationToken)
    {
        var dish = await dishes.FindAsync(request.Id, cancellationToken);
        if (dish is null) return DishErrors.NotFound;

        dishes.Remove(dish);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await photo.ForgetAsync(dish.Photo);
        return DishDto.From(dish);
    }
}
