using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace NileSpice.Web.Models;

public sealed class SignInForm
{
    [Required(ErrorMessage = "Enter your email")]
    [EmailAddress(ErrorMessage = "Enter a valid email")]
    public string Email { get; set; } = "";

    [Required(ErrorMessage = "Enter your password")]
    [DataType(DataType.Password)]
    public string Password { get; set; } = "";

    public bool Remember { get; set; }

    public string? ReturnUrl { get; set; }
}

public sealed class RegisterForm : IPhotoForm, IPhoneForm
{
    [Required(ErrorMessage = "Enter your name")]
    [StringLength(100, ErrorMessage = "Use at most {1} characters")]
    public string FullName { get; set; } = "";

    [Required(ErrorMessage = "Enter your email")]
    [EmailAddress(ErrorMessage = "Enter a valid email")]
    public string Email { get; set; } = "";

    [Required(ErrorMessage = "Enter your date of birth")]
    public DateOnly? BirthDate { get; set; }

    [Required(ErrorMessage = "Enter a password")]
    [MinLength(8, ErrorMessage = "Use at least {1} characters")]
    [DataType(DataType.Password)]
    public string Password { get; set; } = "";

    [Required(ErrorMessage = "Enter the password again")]
    [Compare(nameof(Password), ErrorMessage = "The passwords don't match")]
    [DataType(DataType.Password)]
    public string ConfirmPassword { get; set; } = "";

    [StringLength(40, ErrorMessage = "Use at most {1} characters")]
    public string? Phone { get; set; }

    public IFormFile? PhotoFile { get; set; }

    public string? ReturnUrl { get; set; }
}

public sealed class CompleteSignUpForm : IPhoneForm
{
    [Required(ErrorMessage = "Enter your name")]
    [StringLength(100, ErrorMessage = "Use at most {1} characters")]
    public string FullName { get; set; } = "";

    [Required(ErrorMessage = "Enter your date of birth")]
    public DateOnly? BirthDate { get; set; }

    [StringLength(40, ErrorMessage = "Use at most {1} characters")]
    public string? Phone { get; set; }

    public string? ReturnUrl { get; set; }

    [BindNever]
    [ValidateNever]
    public string Provider { get; set; } = "";

    /// <summary>Only shown. The account uses the email the provider confirmed.</summary>
    [BindNever]
    [ValidateNever]
    public string Email { get; set; } = "";
}

public sealed class ChangePasswordForm
{
    /// <summary>Only decides which fields show. The server checks the account itself.</summary>
    public bool HasPassword { get; set; }

    [DataType(DataType.Password)]
    public string? CurrentPassword { get; set; }

    [Required(ErrorMessage = "Enter a password")]
    [MinLength(8, ErrorMessage = "Use at least {1} characters")]
    [DataType(DataType.Password)]
    public string NewPassword { get; set; } = "";

    [Required(ErrorMessage = "Enter the password again")]
    [Compare(nameof(NewPassword), ErrorMessage = "The passwords don't match")]
    [DataType(DataType.Password)]
    public string ConfirmPassword { get; set; } = "";
}

public sealed class ForgotPasswordForm
{
    [Required(ErrorMessage = "Enter your email")]
    [EmailAddress(ErrorMessage = "Enter a valid email")]
    public string Email { get; set; } = "";
}

public sealed class ResetPasswordForm
{
    public string Email { get; set; } = "";

    public string Token { get; set; } = "";

    [Required(ErrorMessage = "Enter a password")]
    [MinLength(8, ErrorMessage = "Use at least {1} characters")]
    [DataType(DataType.Password)]
    public string NewPassword { get; set; } = "";

    [Required(ErrorMessage = "Enter the password again")]
    [Compare(nameof(NewPassword), ErrorMessage = "The passwords don't match")]
    [DataType(DataType.Password)]
    public string ConfirmPassword { get; set; } = "";
}
