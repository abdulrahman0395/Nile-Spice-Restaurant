using System.ComponentModel.DataAnnotations;
using NileSpice.Application.Abstractions.Identity;
using NileSpice.Domain.Users;

namespace NileSpice.Web.Models;

public abstract class PersonForm : IPhotoForm, IPhoneForm
{
    [Required(ErrorMessage = "Enter the name")]
    [StringLength(100, ErrorMessage = "Use at most {1} characters")]
    public string FullName { get; set; } = "";

    [Required(ErrorMessage = "Enter the email")]
    [EmailAddress(ErrorMessage = "Enter a valid email")]
    public string Email { get; set; } = "";

    [StringLength(40, ErrorMessage = "Use at most {1} characters")]
    public string? Phone { get; set; }

    public IFormFile? PhotoFile { get; set; }

    public string? Photo { get; set; }

    public bool TakesLink => true;
}

public abstract class EmployeeForm : PersonForm
{
    [Required(ErrorMessage = "Enter the date of birth")]
    public DateOnly? BirthDate { get; set; }
}

public class AddEmployeeForm : EmployeeForm
{
    [Required(ErrorMessage = "Enter a password")]
    [MinLength(8, ErrorMessage = "Use at least {1} characters")]
    [DataType(DataType.Password)]
    public string Password { get; set; } = "";

    [Required(ErrorMessage = "Enter the password again")]
    [Compare(nameof(Password), ErrorMessage = "The passwords don't match")]
    [DataType(DataType.Password)]
    public string ConfirmPassword { get; set; } = "";

    public string Role { get; set; } = Roles.Waiter;
}

/// <summary>The same as adding someone to the team, for any role, customers included.</summary>
public sealed class AddPersonForm : AddEmployeeForm;

public sealed class EditPersonForm : PersonForm
{
    /// <summary>Accounts made with Google have none.</summary>
    public DateOnly? BirthDate { get; set; }

    [MinLength(8, ErrorMessage = "Use at least {1} characters")]
    [DataType(DataType.Password)]
    public string? NewPassword { get; set; }

    /// <summary>For owners who change their own email.</summary>
    [DataType(DataType.Password)]
    public string? CurrentPassword { get; set; }

    public static EditPersonForm From(UserDto user) => new()
    {
        FullName = user.FullName,
        Email = user.Email,
        BirthDate = user.BirthDate,
        Photo = user.Photo,
        Phone = user.Phone is { } phone ? PhoneNumber.Format(phone) : null
    };
}

public sealed class EditEmployeeForm : EmployeeForm
{
    [MinLength(8, ErrorMessage = "Use at least {1} characters")]
    [DataType(DataType.Password)]
    public string? NewPassword { get; set; }

    public static EditEmployeeForm From(UserDto user) => new()
    {
        FullName = user.FullName,
        Email = user.Email,
        BirthDate = user.BirthDate,
        Photo = user.Photo,
        Phone = user.Phone is { } phone ? PhoneNumber.Format(phone) : null
    };
}
