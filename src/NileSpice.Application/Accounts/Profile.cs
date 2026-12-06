using FluentValidation;
using NileSpice.Application.Abstractions;
using NileSpice.Application.Abstractions.Identity;
using NileSpice.Application.Abstractions.Messaging;
using NileSpice.Application.Messaging;
using NileSpice.Domain.Activities;
using NileSpice.Domain.Common;
using NileSpice.Domain.Users;

namespace NileSpice.Application.Accounts;

public sealed record ConnectedProvider(string Name, bool IsReady, bool IsConnected);

public sealed record ProfileDto(UserDto User, IReadOnlyList<ConnectedProvider> Providers);

[RequireSignIn]
public sealed record GetProfileQuery : IQuery<ProfileDto>;

[RequireSignIn]
public sealed record ChangePasswordCommand(string? CurrentPassword, string NewPassword) : ICommand, ITracked
{
    public TrackedAction Describe(Result result) => new(ActivityKind.PasswordChange);
}

// Everyone changes only their own account, so these have no id to get wrong.
[RequireSignIn]
public sealed record UploadPhotoCommand(PhotoUpload Photo) : ICommand, ITracked
{
    public TrackedAction Describe(Result result) => new(ActivityKind.EditProfile);
}

/// <summary>A link can point to any other site, so only admins may use one.</summary>
[RequireSignIn(Permission.EditSite)]
public sealed record UsePhotoLinkCommand(string? Photo) : ICommand, ITracked
{
    public TrackedAction Describe(Result result) => new(ActivityKind.EditProfile);
}

[RequireSignIn]
public sealed record DeletePhotoCommand : ICommand, ITracked
{
    public TrackedAction Describe(Result result) => new(ActivityKind.EditProfile);
}

[RequireSignIn]
public sealed record ChangePhoneCommand(string? Phone) : ICommand, ITracked
{
    public TrackedAction Describe(Result result) => new(ActivityKind.EditProfile);
}

internal sealed class UsePhotoLinkValidator : AbstractValidator<UsePhotoLinkCommand>
{
    public UsePhotoLinkValidator() =>
        RuleFor(c => c.Photo).Cascade(CascadeMode.Stop).NotEmpty().WithErrorCode("photo.required").OptionalPhoto();
}

internal sealed class ChangePhoneValidator : AbstractValidator<ChangePhoneCommand>
{
    public ChangePhoneValidator() => RuleFor(c => c.Phone).OptionalPhone();
}

internal sealed class ChangePasswordValidator : AbstractValidator<ChangePasswordCommand>
{
    public ChangePasswordValidator() => RuleFor(c => c.NewPassword).NewPassword();
}

internal sealed class GetProfileHandler(IUserAccounts users, IExternalLogins externalLogins, ICurrentUser currentUser)
    : IRequestHandler<GetProfileQuery, Result<ProfileDto>>
{
    public async Task<Result<ProfileDto>> Handle(GetProfileQuery request, CancellationToken cancellationToken)
    {
        var user = await users.FindAsync(currentUser.Id!.Value, cancellationToken);
        if (user is null) return AccountErrors.NotFound;

        var connected = await externalLogins.ListConnectedAsync(user.Id, cancellationToken);
        return new ProfileDto(user,
            [.. externalLogins.Providers.Select(p => new ConnectedProvider(p.Name, p.IsReady, connected.Contains(p.Name)))]);
    }
}

/// <summary>The three ways to change your own photo.</summary>
internal sealed class OwnPhotoHandler(IUserAccounts users, ISignInService signIn, ICurrentUser currentUser, PhotoChange photo)
    : IRequestHandler<UploadPhotoCommand, Result>, IRequestHandler<UsePhotoLinkCommand, Result>, IRequestHandler<DeletePhotoCommand, Result>
{
    public Task<Result> Handle(UploadPhotoCommand request, CancellationToken cancellationToken) => ChangeAsync(request.Photo, null, cancellationToken);

    public Task<Result> Handle(UsePhotoLinkCommand request, CancellationToken cancellationToken) => ChangeAsync(null, request.Photo, cancellationToken);

    public Task<Result> Handle(DeletePhotoCommand request, CancellationToken cancellationToken) => ChangeAsync(null, null, cancellationToken);

    private async Task<Result> ChangeAsync(PhotoUpload? upload, string? link, CancellationToken cancellationToken)
    {
        var id = currentUser.Id!.Value;
        var user = await users.FindAsync(id, cancellationToken);
        if (user is null) return Result.Failure(AccountErrors.NotFound);

        var saved = await photo.ApplyAsync(upload, link, user.Photo, newLink => users.SetPhotoAsync(id, newLink, cancellationToken), cancellationToken);

        // The photo in the top bar comes from the cookie.
        if (saved.IsSuccess) await signIn.RefreshAsync(id, cancellationToken);
        return saved;
    }
}

internal sealed class ChangePhoneHandler(IUserAccounts users, ICurrentUser currentUser) : IRequestHandler<ChangePhoneCommand, Result>
{
    public Task<Result> Handle(ChangePhoneCommand request, CancellationToken cancellationToken) =>
        users.SetPhoneAsync(currentUser.Id!.Value, PhoneNumber.Normalize(request.Phone), cancellationToken);
}

internal sealed class ChangePasswordHandler(IUserAccounts users, ISignInService signIn, ICurrentUser currentUser)
    : IRequestHandler<ChangePasswordCommand, Result>
{
    public async Task<Result> Handle(ChangePasswordCommand request, CancellationToken cancellationToken)
    {
        var id = currentUser.Id!.Value;
        var changed = await users.ChangePasswordAsync(id, request.CurrentPassword, request.NewPassword, cancellationToken);
        if (changed.IsSuccess) await signIn.RefreshAsync(id, cancellationToken);
        return changed;
    }
}
