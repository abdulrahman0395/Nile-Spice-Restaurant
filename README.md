# Nile & Spice

A website for an Egyptian restaurant, in English and Egyptian Arabic. Guests read the menu, rate the dishes and book a table on a drawing of the room. The staff each have a role, from owner to waiter, and see only what their work needs.

![The Nile & Spice home page](docs/tour/home.png)

**[See the case study](https://abdulrahman0395.github.io/Nile-Spice-Restaurant/case-study/)** for how it was built and why, with GIFs of guests, staff and the owner using the site.

## Features

- A menu with photos, where customers give each dish and the restaurant 1 to 5 stars, with a comment if they like
- Booking a table in three steps on a drawing of the room, with a PDF ticket, a QR code to scan at the door, and emails in the guest's language
- Six roles, from customer to owner, each seeing only what its work needs
- The owner and managers edit every word, the opening hours, the tables and the booking emails without code. The owner also sets the name, logo and colors
- A dashboard of accounts and sign-ins, and a history of who did what
- Sign in with an email or mobile number, or with Google
- Every page in English and Egyptian Arabic, right to left, on phones too

## Built with

ASP.NET Core MVC on .NET 10, Entity Framework Core and SQL Server, ASP.NET Core Identity with Google sign-in, MailKit, QuestPDF and QRCoder for the tickets, SkiaSharp for photos, FluentValidation, Serilog, and xUnit.

## How it's organized

Clean architecture in four projects. Each may only use the ones above it, except that Web also uses Infrastructure to start everything up.

| Project | What is inside |
| --- | --- |
| `src/NileSpice.Domain` | The rules of the restaurant: dishes, courses, prices, phone numbers, opening hours, tables and rooms, bookings |
| `src/NileSpice.Application` | Everything people can do, one small class per action |
| `src/NileSpice.Infrastructure` | The database, Identity accounts, Google, email, photo files, the activity history |
| `src/NileSpice.Web` | Pages, forms, both languages, booking tickets and the log files |

Controllers send each action as a request through a mediator. On the way, every request is logged, checked for permission, checked for mistakes, then added to the activity history. The design patterns and where they are used are in [docs/architecture.md](docs/architecture.md).

## Run it

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download) and SQL Server LocalDB, which comes with Visual Studio.

```sh
dotnet run --project src/NileSpice.Web --launch-profile http
```

Open http://localhost:5154. The first run creates the database and fills it with sample dishes, a sample team and a customer. Sign in as the customer with `customer@nilespice.test` and the password `Guest123!`.

Your copy has no owner until you make one. Pick your own email and password, then restart the site:

```sh
dotnet user-secrets set "FirstAdmin:Email" "your email" --project src/NileSpice.Web
dotnet user-secrets set "FirstAdmin:Password" "your password" --project src/NileSpice.Web
```

They stay on your computer and are never part of the code. Once there is an owner, these settings do nothing, so you can remove the password. To see what the other roles see, open Dashboard, then Users, and give one of the sample staff a new password: Mariam is a manager, Salma a host, Youssef a chef and Omar a waiter.

In Visual Studio, open `NileSpice.sln` and press F5. To use a different SQL Server, change `ConnectionStrings:NileSpice` in `src/NileSpice.Web/appsettings.json`.

## Tests

```sh
dotnet test
```

Unit and integration tests. They create their own temporary databases and delete them afterwards.

## More

- [What the site does](docs/features.md): every role, booking rules, editing the site, ratings, photos
- [Working on the site](docs/development.md): Google sign-in, emails and Gmail, changing text, logs, recording the tour
- [Putting it online](docs/deployment.md): settings, updating the database, moving from the old version
- [How the code is organized](docs/architecture.md): the layers and the design patterns

## Contact

The staff logins are private. If you'd like to see the site running, [message me on LinkedIn](https://www.linkedin.com/in/abdulrahman203/) and I'll show you.
