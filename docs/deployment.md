# Putting it online

## Settings

Set these as environment variables on the server. Write `__` instead of `:` (for example `Site__PublicUrl`).

| Setting | What it is for |
| --- | --- |
| `ConnectionStrings:NileSpice` | The database |
| `Site:PublicUrl` | The site's address, used in emails and in the code on booking tickets. The site won't start without it. |
| `AllowedHosts` | The site's domain name |
| `ASPNETCORE_FORWARDEDHEADERS_ENABLED` | Set to `true` if the site sits behind a proxy such as nginx. Google sign-in needs it there. The proxy also has to pass the site's domain name on. |
| `FirstAdmin:Email`, `FirstAdmin:Password` | Creates the first owner if there isn't one. Remove the password after the first start. |
| `Email:Host`, `Port`, `User`, `Password`, `FromAddress` | The mail server for the password reset and booking emails. The sender's name is the restaurant's name. |
| `Email:QueueSeconds` | How often, in seconds, the site sends the booking emails that are due. 30 unless set. 0 turns sending them off, and they wait in the database. |
| `Photos:Folder` | Where uploaded photos are kept. Choose a folder that stays when you put a new version online. The site needs to be able to write there. |
| `Logs:Folder`, `Logs:KeepDays`, `Activity:KeepDays` | Where the log files go, and how many days logs and activity are kept. All have defaults. |
| `Authentication:...` | The Google keys (see [Turn on Google sign-in](development.md#turn-on-google-sign-in)). Also add `https://your-site/signin-google` in the Google Cloud console. |

## Updating the database

Update the database before starting a new version:

```sh
dotnet tool restore
dotnet ef database update --project src/NileSpice.Infrastructure --startup-project src/NileSpice.Web
```

Sample dishes and accounts are only created on a developer's computer, never on a live site.

## Tickets and fonts

Booking tickets are made with [QuestPDF](https://www.questpdf.com/license/). It is free for businesses that earn under 1 million US dollars a year; above that, the restaurant needs a paid licence. The letters on the tickets are in `src/NileSpice.Web/Fonts` and are built into the site, so tickets look the same on any server. The same letters are in `src/NileSpice.Web/wwwroot/fonts` for the pages. They are all free to use under the SIL Open Font License, which is next to each font.

## Moving from the old version

Back up the database first. The update keeps all dishes and users. Old dish ratings are removed, because an admin typed them in. Ratings from customers are kept. Dishes that are not samples start as main dishes, and the staff who edit the menu can move them. Admins become owners and employees become waiters.

The old site stored passwords as plain text. The first start after the update turns them into secure hashes, so start the site right after updating. Everyone keeps their password.

If two old accounts share an email, the older account keeps it. The other gets `#` and its id added (for example `name@mail.com#12`).
