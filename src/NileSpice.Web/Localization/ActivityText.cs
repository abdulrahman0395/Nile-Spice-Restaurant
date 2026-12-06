using Microsoft.Extensions.Localization;
using NileSpice.Application.Abstractions;
using NileSpice.Application.Dashboard;
using NileSpice.Domain.Activities;
using NileSpice.Domain.Users;

namespace NileSpice.Web.Localization;

/// <summary>Names for the things on the dashboard, in the visitor's language.</summary>
public static class ActivityText
{
    public static string Title(this IStringLocalizer<UiText> text, ActivityDto entry) => entry.Kind switch
    {
        ActivityKind.SignIn => text["Sign-in"],
        ActivityKind.SignOut => text["Sign-out"],
        ActivityKind.SignUp => text["New account"],
        ActivityKind.PasswordChange => text["Password change"],
        ActivityKind.PasswordResetRequest => text["Reset link requested"],
        ActivityKind.PasswordReset => text["Password reset"],
        ActivityKind.ConnectLogin => text["Connecting Google"],
        ActivityKind.DisconnectLogin => text["Disconnecting Google"],
        ActivityKind.EditProfile => text["Photo or mobile number change"],
        ActivityKind.AddDish => text["Adding a dish"],
        ActivityKind.EditDish => text["Editing a dish"],
        ActivityKind.DeleteDish => text["Deleting a dish"],
        ActivityKind.RateDish => text["Rating a dish"],
        ActivityKind.RemoveRating => text["Removing a rating"],
        ActivityKind.RateRestaurant => text["Rating the restaurant"],
        ActivityKind.RemoveRestaurantRating => text["Removing a rating of the restaurant"],
        ActivityKind.AddCourse => text["Adding a course"],
        ActivityKind.EditCourse => text["Editing a course"],
        ActivityKind.DeleteCourse => text["Deleting a course"],
        ActivityKind.AddEmployee => text["Adding an employee"],
        ActivityKind.EditEmployee => text["Editing an employee"],
        ActivityKind.DeleteEmployee => text["Deleting an employee"],
        ActivityKind.AddPerson => text["Adding an account"],
        ActivityKind.EditPerson => text["Editing an account"],
        ActivityKind.ChangeRole => text["Changing a role"],
        ActivityKind.LockPerson => text["Locking an account"],
        ActivityKind.UnlockPerson => text["Unlocking an account"],
        ActivityKind.DeletePerson => text["Deleting an account"],
        ActivityKind.EditWelcome => text["Editing the welcome"],
        ActivityKind.EditTopDishes => text["Editing the dishes on the home page"],
        ActivityKind.EditStory => text["Editing the story"],
        ActivityKind.EditVisit => text["Editing the address and phones"],
        ActivityKind.EditHours => text["Editing the opening hours"],
        ActivityKind.EditLook => text["Editing the name and look"],
        ActivityKind.EditFooter => text["Editing the bottom of the pages"],
        ActivityKind.EditWords => text["Editing words"],
        ActivityKind.AddPlace => text["Adding a table or room"],
        ActivityKind.EditPlace => text["Editing a table or room"],
        ActivityKind.DeletePlace => text["Removing a table or room"],
        ActivityKind.BookTable => text["Booking a table"],
        ActivityKind.CancelBooking => text["Cancelling a booking"],
        ActivityKind.MarkArrived => text["Marking guests as arrived"],
        ActivityKind.AccessDenied => text["Blocked page"],
        _ => entry.Kind.ToString()
    };

    public static string Method(this IStringLocalizer<UiText> text, string method) =>
        method == SignInMethods.Password ? text["With a password"] : text["With Google"];

    public static string Role(this IStringLocalizer<UiText> text, string role) => role switch
    {
        Roles.Owner => text["Owner"],
        Roles.Manager => text["Manager"],
        Roles.Host => text["Host"],
        Roles.Chef => text["Chef"],
        Roles.Waiter => text["Waiter"],
        Roles.Customer => text["Customer"],
        _ => role
    };
}
