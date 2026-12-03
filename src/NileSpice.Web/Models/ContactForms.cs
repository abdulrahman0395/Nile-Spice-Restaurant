using System.ComponentModel.DataAnnotations;
using NileSpice.Application.Abstractions;
using NileSpice.Application.Abstractions.Identity;
using NileSpice.Domain.Users;

namespace NileSpice.Web.Models;

/// <summary>A form with a photo from the person's device. Admins may also use a link.</summary>
public interface IPhotoForm
{
    IFormFile? PhotoFile { get; }

    string? Photo => null;

    bool TakesLink => false;

    bool NeedsPhoto => false;
}

public interface IPhoneForm
{
    string? Phone { get; }
}

public static class PhotoFormExtensions
{
    public static PhotoUpload? Upload(this IPhotoForm form) => form.PhotoFile?.Upload();

    public static PhotoUpload Upload(this IFormFile file) => new(file.OpenReadStream(), file.Length);

    /// <summary>Whether the person put this photo here. The one that comes with a Google account isn't theirs to remove.</summary>
    public static bool IsOwnPhoto(this UserDto user) =>
        !string.IsNullOrEmpty(user.Photo)
        && !(Uri.TryCreate(user.Photo, UriKind.Absolute, out var link) && link.Host.EndsWith(".googleusercontent.com", StringComparison.OrdinalIgnoreCase));
}

public sealed class PhoneForm : IPhoneForm
{
    [StringLength(40, ErrorMessage = "Use at most {1} characters")]
    public string? Phone { get; set; }

    public static PhoneForm From(UserDto user) => new() { Phone = user.Phone is { } phone ? PhoneNumber.Format(phone) : null };
}
