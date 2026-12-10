using Microsoft.Extensions.Localization;
using NileSpice.Domain.Site;

namespace NileSpice.Web.Localization;

/// <summary>A text on an edit page. <see cref="Label"/> says where the text shows. An optional text can be emptied to hide it.</summary>
public sealed record PartWord(string Key, Func<IStringLocalizer<UiText>, string> Label, bool IsLong = false, bool CanBeEmpty = false);

/// <summary>Which texts belong to which part of the site.</summary>
public static class PartWords
{
    public static readonly IReadOnlyDictionary<SitePart, IReadOnlyList<PartWord>> All = new Dictionary<SitePart, IReadOnlyList<PartWord>>
    {
        [SitePart.Welcome] =
        [
            new("اتفضلوا", text => text["Big word"], CanBeEmpty: true),
            new("Come in and eat.", text => text["Title"]),
            new("Koshari, molokhia, feteer and more, cooked the Egyptian way at 42 Tahrir St, Downtown Cairo.", text => text["Opening line"], IsLong: true, CanBeEmpty: true),
            new("See the menu", text => text["Menu button"]),
            new("Call", text => text["Call button, before the number"])
        ],
        [SitePart.Dishes] =
        [
            new("Our top-rated dishes", text => text["Title when every dish shown has ratings"]),
            new("From our menu", text => text["Title when some have none yet"]),
            new("See the full menu", text => text["Link to the menu"]),
            new("The menu is being updated. Call us to ask what's cooking.", text => text["When the menu is empty"], IsLong: true)
        ],
        [SitePart.Story] =
        [
            new("Our story", text => text["Title, and its link in the top bar"]),
            new("We cook the food Egyptians grow up with. Our recipes were handed down through generations, and we make every dish with love and respect for where it came from.", text => text["First paragraph"], IsLong: true),
            new("The menu travels from the streets of Cairo to the banks of the Nile: koshari with its spices, molokhia with its herbs, and hearty feteer. Every meal comes with Egyptian hospitality.", text => text["Second paragraph"], IsLong: true, CanBeEmpty: true),
            new("A cook turning skewers over a charcoal grill", text => text["What the photo shows, for people who can't see it"])
        ],
        [SitePart.Visit] =
        [
            new("Visit us", text => text["Title, and its link in the top bar"]),
            new("Find us", text => text["Title above the address"]),
            new("42 Tahrir St", text => text["Address, first line"]),
            new("Downtown, Cairo", text => text["Address, second line"], CanBeEmpty: true),
            new("Open in Google Maps", text => text["Map link"]),
            new("Book a table", text => text["Title above the phone numbers"]),
            new("Call us on either number:", text => text["Line above the phone numbers"], CanBeEmpty: true)
        ],
        [SitePart.Hours] =
        [
            new("Opening hours", text => text["Title"]),
            new("{0} to {1}", text => text["An open day, for example 10:00 AM to 11:00 PM"]),
            new("Closed", text => text["A closed day"]),
            new("Open now, until {0}", text => text["While you are open"]),
            new("Closed now, opens today at {0}", text => text["Closed, opening later that day"]),
            new("Closed now, opens tomorrow at {0}", text => text["Closed until tomorrow"]),
            new("Closed now, opens {0} at {1}", text => text["Closed for longer. {0} is the day."])
        ],
        [SitePart.Look] =
        [
            new("Nile & Spice", text => text["Restaurant name"]),
            new("Nile & Spice, Egyptian restaurant in Cairo", text => text["Home page name on the browser tab"]),
            new("Egyptian restaurant at 42 Tahrir St, Downtown Cairo. Koshari, molokhia, feteer and more.", text => text["Description for search engines"], IsLong: true),
            new("{0} LE", text => text["Prices. {0} is the number."])
        ],
        [SitePart.Footer] =
        [
            new("Photo credits", text => text["Link to the photo credits"]),
            new("Design by Abdulrahman Anwar", text => text["Designer"], CanBeEmpty: true)
        ],
        [SitePart.Emails] =
        [
            new("Reset your {0} password", text => text["Subject. {0} is the restaurant name."]),
            new("Hello {0},", text => text["Greeting of every email. {0} is the person's name."]),
            new("You asked for a new password for your {0} account. Press the button to choose one. The link works for one hour.", text => text["Message. {0} is the restaurant name."], IsLong: true),
            new("Choose your new password", text => text["Button"]),
            new("If you didn't ask for this, ignore this email.", text => text["Last line"], IsLong: true, CanBeEmpty: true),
            new("Call us on {0}", text => text["Phone numbers at the bottom of every email. {0} is the numbers."], CanBeEmpty: true)
        ],
        [SitePart.BookedEmail] =
        [
            new("Your booking at {0} is confirmed", text => text["Subject. {0} is the restaurant name."]),
            new("Your booking is confirmed", text => text["Title"]),
            new("We're holding {0} for you on {1}, {2}. Show the code below at the door.", text => text["Message. {0} is the place, {1} the day and {2} the time."], IsLong: true),
            new("Open your booking", text => text["Button. The reminder has it too."]),
            new("The ticket is there to download.", text => text["Under the button. The reminder has it too."], CanBeEmpty: true),
            new("You're getting this email because you booked at {0}.", text => text["Bottom line of every booking email. {0} is the restaurant name."], IsLong: true, CanBeEmpty: true)
        ],
        [SitePart.ReminderEmail] =
        [
            new("Your booking at {0} is coming up", text => text["Subject. {0} is the restaurant name."]),
            new("See you soon", text => text["Title"]),
            new("A reminder of your booking: {0} on {1}, {2}. Show the code below at the door.", text => text["Message. {0} is the place, {1} the day and {2} the time."], IsLong: true)
        ],
        [SitePart.CancelledEmail] =
        [
            new("Your booking at {0} is cancelled", text => text["Subject. {0} is the restaurant name."]),
            new("Your booking is cancelled", text => text["Title"]),
            new("As you asked, we cancelled {0} on {1}, {2}.", text => text["Message. {0} is the place, {1} the day and {2} the time."], IsLong: true),
            new("Book another time", text => text["Button. Every email about a cancelled booking has it."]),
            new("If you didn't ask for this, call us on {0}.", text => text["Last line. {0} is the phone numbers. Left out while the address and phones are hidden."], IsLong: true, CanBeEmpty: true)
        ],
        [SitePart.RestaurantCancelledEmail] =
        [
            new("We had to cancel your booking at {0}", text => text["Subject. {0} is the restaurant name."]),
            new("We're sorry", text => text["Title"]),
            new("We're sorry, but we had to cancel {0} on {1}, {2}.", text => text["Message. {0} is the place, {1} the day and {2} the time."], IsLong: true),
            new("Call us on {0} and we'll find you another time.", text => text["Last line. {0} is the phone numbers. Left out while the address and phones are hidden."], IsLong: true, CanBeEmpty: true)
        ],
        [SitePart.NobodyCameEmail] =
        [
            new("We missed you at {0}", text => text["Subject. {0} is the restaurant name."]),
            new("We missed you", text => text["Title"]),
            new("Nobody had come by {0}, half an hour after the start, so the booking cancelled itself.", text => text["Message. {0} is the time."], IsLong: true)
        ]
    };

    public static IReadOnlyList<PartWord> Of(SitePart part) => All[part];
}
