# Nile & Spice

A website for an Egyptian restaurant, in English and Egyptian Arabic. Guests read the menu, and customers rate the dishes and the restaurant, and can add a comment. The staff each have a role, from owner to waiter, and see only what their work needs. The owner and managers edit the whole site, the menu and the accounts without code, and see who signs in.

Built with ASP.NET Core MVC on .NET 10, Entity Framework Core and SQL Server.

## Take the tour

Every picture here is a real run of the site, recorded by [a script](tools/tour) that signs in as each person and does what they do. The guests, staff and words are samples.

### Guests

**Signing up.** One short form, then the site greets you by name. Your profile, bookings and sign out are under your name in the top bar.

![Filling in the sign-up form, landing on the home page signed in, and opening the menu under your name](docs/tour/account.gif)

**The menu and what guests say.** Pressing a dish opens it bigger, with its rating and a place to add yours.

![The home page, the menu, a dish opened bigger, and the comments guests left on it](docs/tour/menu.gif)

**Booking a table.** How many you are, the day and the time, then a table on the drawing of the room. The page and the email bring the ticket and its code to scan at the door.

![Choosing a day and time, picking a free table on the floor plan, adding a note, the booking page, your bookings, and the confirmation email](docs/tour/booking.gif)

**The same in Arabic, on a phone.** Every page is in English and Egyptian Arabic, right to left, and the emails come in the language you booked in.

<img src="docs/tour/arabic-phone.gif" width="300" alt="On a phone in Arabic: signing in, the home page, booking a table, and the Arabic confirmation email">

### Staff

**A host's day.** Staff sign in on the same page and land on their own home. The host opens today's bookings and marks a guest arrived.

![A host signing in, the staff home page, today's bookings, and marking a guest arrived](docs/tour/host-arrival.gif)

**When the restaurant cancels.** Staff say who wanted a booking cancelled, and the guest gets the email that fits.

![Tomorrow's bookings, a booking, the choice between "The guest asked" and "We're cancelling it", and the email the guest gets](docs/tour/host-cancel.gif)

**The chef.** Chefs keep the menu and its photos. Only the owner and managers change a price once it is set.

![A chef signing in, the menu with "Add a dish", and the form to edit a dish in both languages](docs/tour/chef.gif)

### Owner and managers

**The dashboard.** Sign-ins, new and locked accounts, every account, and a history of who did what.

![The dashboard numbers, the list of accounts, and the activity history](docs/tour/owner-dashboard.gif)

**Editing the site without code.** Every part of the site, every word in both languages, the booking emails and the tables on the floor plan.

![The parts of the site to edit, every word in English and Arabic, the words of the booking email, and the floor plan editor](docs/tour/owner-editing.gif)

**Recoloring the site.** The page shows the new colors as you pick them, and the site refuses colors that would be hard to read.

![The home page in teal, the colors on the edit page, the same colors changed to blue, and the home page in blue](docs/tour/recolor.gif)

The staff logins are private. If you'd like to see the site running, [message me on LinkedIn](https://www.linkedin.com/in/abdulrahman203/) and I'll show you.

To record the tour again after changing the pages, run `tools/tour/tour.ps1`. It needs Node.js and Python with Pillow, and uses its own throwaway database.

## What people can do

| Who | What they can do |
| --- | --- |
| Visitor | Read the home page and menu, open a dish to see a bigger photo, read what customers said, search and sort dishes, see which tables are free, switch language, create an account |
| Customer | Everything above, plus a profile with a photo and mobile number, book a table or family room, download its ticket and cancel it, and give each dish and the restaurant 1 to 5 stars, with a comment if they like |
| Waiter | Their own profile, the staff home page, the team, each day's bookings without the guests' mobile numbers, and letting guests in at the door |
| Chef | Their own profile, the staff home page, the team, and the menu: add and edit dishes and their photos, and add, rename, reorder and delete courses (only empty ones). A chef sets the price of a new dish, but only the owner or a manager changes it later or deletes a dish |
| Host | What a waiter does, plus the guests' mobile numbers and cancelling any booking |
| Manager | What a host and a chef do, plus prices and deleting dishes, the tables and family rooms, the site's texts, hours, story and contact details (see below), and the dashboard. They see every account, lock customers and the crew (hosts, chefs and waiters), move people between crew roles, and add, edit and remove the crew on the team page |
| Owner | Everything. Only the owner changes the restaurant's name, logo, colors and letters, adds, edits and deletes any account, makes or removes owners and managers, and sees the activity history |

Each person has one role. Nobody on the staff can add, change or remove a rating or a comment.

People sign in with their email or mobile number and a password, or with Google. Forgotten passwords are reset by email. Once signed in, pressing their name in the top bar opens their profile, their bookings (customers only) and Sign out.

### Editing the site

Sign in as the owner or a manager and open Edit site in the top bar (`/site`), or press "Edit this part" on the home page. Changes show to guests as soon as they are saved. The name, logo, colors and letters, and their words, are only for the owner.

| Page | What can change |
| --- | --- |
| Welcome | Big word, title, opening line, buttons, and a photo instead of the drawn pattern |
| Dishes on the home page | How many show (1 to 12), their titles, or hide them |
| Our story | Title, text and photo, or hide it |
| Opening hours | Opening and closing time of each day, and closed days |
| Address and phones | Address, map link and up to 4 phone numbers, or hide them |
| Name, logo and colors | Restaurant name, logo, 5 colors, letters and currency. English pages can have letters of their own. |
| Bottom of the pages | Photo credits, and the designer's name and link |
| Emails | The words of the password reset email, and the greeting and "call us" line every email uses |
| Booking emails | The words of the five emails about a booking: confirmed, reminder, cancelled as asked, cancelled by the restaurant, and nobody came. Some lines can be left empty, and the email then leaves them out. |
| All other words | Every other text and message on the site, in both languages |

Each part has a button that puts it back the way it was at first. The site refuses colors that would make text hard to read, and opening hours that overlap. Some texts keep parts in curly brackets, such as `{0}`, where the page puts a name or a number.

The photos the site came with may only be used if their makers are named. Keep them in the photo credits for as long as those photos are used.

### Tables and rooms

Edit site has a Tables and rooms page (`/site/tables`) with a drawing of the restaurant. It starts with twelve tables (five for 2 by the windows, four for 3 and three for 5) and two family rooms (for 8 and 12). The owner and managers can:

- drag a table or room to move it, or move it with the arrow keys or the arrow buttons. It stops at the walls;
- press one to change its number or seats. Tables have 2 to 10 seats and family rooms 4 to 20. Two tables can't share a number, but a table and a room can;
- add a table or room. It gets the next free number and the first empty spot. If there is no empty spot, it goes where it is least in the way, and the site asks to drag it into place;
- remove one. Guests can't book it anymore, but it stays in the database so past bookings still name it.

A table or room with bookings coming up can't be removed or lose seats until they are over or cancelled. Changing the family rooms changes the biggest group the site books (see below).

### Booking a table

Anyone can open the floor at `/book`, and customers book there in three steps: how many they are (press - and + or type the number), the day, how long they stay and the time; then a table on the drawing; then the ticket, with a note if they like.

- Times start every half hour from opening time. A stay is an hour or more in half hours, 2 hours unless they change it, and can last until closing time, so a family can stay the whole day. Bookings open 14 days ahead.
- A group gets the smallest free table or room that seats them. Bigger ones are kept for bigger groups until the smaller ones are taken. When no single table or room is free, the group picks tables to push together, or more than one family room, no more than it needs. Tables and rooms aren't mixed in one booking.
- A booked place shows when it is free again for the same stay. Pressing it moves the time there.
- A booking is for 1 person up to as many as all the family rooms seat together (20 with the rooms the site starts with). If there are no rooms, it is all the tables together. Bigger groups are asked to call. A customer can have 3 bookings coming up, and two of theirs can't overlap. Two people pressing at the same moment can't get the same table.
- Customers find their bookings under their name in the top bar, and can cancel one until it starts. The owner, managers and hosts can cancel until half an hour after it starts, for guests who call to say they can't come. When they cancel someone else's booking, they say whether the guest asked or the restaurant is cancelling it. Waiters can look but not cancel.
- Everyone on the staff but the chefs sees each day's bookings at `/bookings`, with the name of who booked. The owner, managers and hosts also see their mobile number. A day's list runs from 6 AM to 6 AM, so a booking at 1 AM after Friday is on Friday's list. The staff home page counts today's.
- Every booking has an 8-character booking number and a square code to scan (a QR code). The customer can download a one-page PDF ticket with both, in the site's colors and letters and in the language they use the site in.
- At the door, the staff scan the code with a phone. It opens the booking, where they press Mark arrived. They can do that from an hour before the booking starts until half an hour after, also from the day's list. Once the guests are in, nobody can cancel the booking.
- If nobody has come half an hour after the start, the booking cancels itself and its places are free to book again. Coming late doesn't make a booking longer: one from 5:00 to 6:00 ends at 6:00 even if the guests come at 5:29. The booking page, the booking and the ticket all say so.
- The guest gets emails about the booking, in the language they booked in: one when they book, a reminder 3 hours before, one if it is cancelled (saying whether they asked or the restaurant did), and one if nobody came. The first two carry the code to scan. An email that no longer fits, such as a reminder for a cancelled booking or a confirmation after the booking is over, isn't sent. Right after booking, the booking page says the email is on its way, with a button that opens the inbox for Gmail, Outlook, Yahoo, iCloud and Proton addresses.

### Accounts

Nobody can lock, delete or change the role of their own account, and only an owner makes or removes owners, so one owner always stays. Their own password changes only from their profile, where the current one is needed. Changing their own email needs the current password too. Locking, deleting or changing a role ends the person's open sessions at once. Only someone who may lock the account can open it again. A new password does not.

Each account has a Guid for its id, as in `/dashboard/users/9b1e4c7a-52d3-4f0e-a1c8-08de34f7a2b6`, so nobody can guess one and the ids don't tell how many accounts there are. A database from before this keeps every account with its bookings, ratings, history and Google sign-in. Everyone has to sign in once more after the update.

### Ratings and comments

Only customers rate. Each one can rate each dish once and the restaurant once, and can edit or remove their own rating at any time. A rating is 1 to 5 stars and, if they like, a comment of up to 500 characters. Both are saved together.

The site gives the staff no way to add, change or hide what customers said, good or bad. Deleting a dish deletes its ratings, and that is the only way. When an account is deleted, its ratings stay and show as "A former customer". Readers see the first name only.

The newest comments about the restaurant are on the home page, and all of them are at `/reviews`. The ones about a dish are in its card on the menu and at `/menu/{id}/reviews`.

### Photos

Dishes, the staff and customers can have a photo from a phone or computer: JPG, PNG or WebP, up to 10 MB. People change their own photo by pressing it on their profile, and those who edit the menu change a dish photo by pressing it on the dish page. A dish without a photo shows a star. Only the owner and managers can use a link to a photo on another site instead, for a dish or for themselves. The site makes a smaller WebP copy and keeps only that copy, so hidden details such as where the photo was taken are gone. A photo is deleted when nothing uses it any more.

Photos are kept in `src/NileSpice.Web/App_Data/photos`, not in the database. Back up both. To move the folder, set `Photos:Folder`.

### Mobile numbers

They are optional. People can sign in with theirs instead of their email, so no two accounts can have the same number. Egyptian mobile numbers can be typed in any common way. Numbers from other countries start with + and the country code. All are saved in one form, such as `+201012345678`. Only the person, the owner and managers see a number, and hosts see it on bookings. The site doesn't check who owns it, and never writes it to the logs or the activity history.

## Run it on your computer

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

In Visual Studio, open `NileSpice.sln` and press F5.

To use a different SQL Server, change `ConnectionStrings:NileSpice` in `src/NileSpice.Web/appsettings.json`.

## Turn on Google sign-in

You don't need a domain. Google allows localhost.

The button works once its two keys are in the settings. Until then it is grey on your computer and hidden on a live site.

1. In the [Google Cloud console](https://console.cloud.google.com/apis/credentials), create an OAuth client ID of type "Web application".
2. Under "Authorized redirect URIs", add `http://localhost:5154/signin-google`. To also run the site over https, add `https://localhost:7154/signin-google`.
3. Save the two keys Google gives you:

```sh
dotnet user-secrets set "Authentication:Google:ClientId" "your id" --project src/NileSpice.Web
dotnet user-secrets set "Authentication:Google:ClientSecret" "your secret" --project src/NileSpice.Web
```

4. Restart the site.

The keys stay on your computer and are never part of the code. Each person who runs the project adds their own.

If someone's Google email already has an account here, the site does not join the two by itself. They sign in with their password, then connect Google from their profile. This stops someone from getting into an account just by using its email.

A new Google account always uses the email Google confirmed. Nobody can type a different one. The first time someone resets their password by email, Google is disconnected if the email was never confirmed before. They can connect it again from their profile.

## Dashboard and logs

Sign in as the owner or a manager and open Dashboard in the top bar (`/dashboard`). Only the owner sees the Activity page and each person's history.

| Page | What it shows |
| --- | --- |
| Overview | Number of users, how many use Google, who registered today and in the last 7 days, sign-ins and failed sign-ins today, locked accounts, the latest registrations, and charts of registrations and sign-ins in the last 14 days |
| Users | Every account, when it was made, when it was last used, and whether it uses a password or Google. Accounts are added, edited, locked and deleted here |
| Activity | Every sign-in, sign-out, sign-up, password change, profile change, dish change, rating, comment, course change, booking, account change, site change and blocked page: who, when, from where, and if it worked |

Google itself only shows totals for the whole project, so this list is kept in the site's own database. Accounts and sign-ins from before the dashboard was added have no dates.

The site also writes a text log with [Serilog](https://serilog.net), one file per day, in `src/NileSpice.Web/App_Data/logs`. Each line says when, how serious (`INF` for what's normal, `WRN` for warnings, `ERR` for errors), where it came from, and what happened:

```
2026-12-06 17:55:03 +02:00 INF Request: GET /book answered 200 in 5 ms, user 9b1e4c7a-52d3-4f0e-a1c8-08de34f7a2b6, ::1
```

| | Activity page | Log files |
| --- | --- | --- |
| Where | Database table `Activities` | `App_Data/logs` |
| Kept for | 365 days (`Activity:KeepDays`, 0 means forever) | 30 days (`Logs:KeepDays`) |
| Has emails | Yes | No, only account ids. An email address inside an error shows as `[email]` |
| Has IP addresses | Yes | Yes |
| Has passwords or reset links | No | No |

To move the log files, set `Logs:Folder`.

## Put it online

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
| `Authentication:...` | The Google keys. Also add `https://your-site/signin-google` in the Google Cloud console. |

Update the database before starting a new version:

```sh
dotnet tool restore
dotnet ef database update --project src/NileSpice.Infrastructure --startup-project src/NileSpice.Web
```

Sample dishes and accounts are only created on a developer's computer, never on a live site.

Booking tickets are made with [QuestPDF](https://www.questpdf.com/license/). It is free for businesses that earn under 1 million US dollars a year; above that, the restaurant needs a paid licence. The letters on the tickets are in `src/NileSpice.Web/Fonts` and are built into the site, so tickets look the same on any server. The same letters are in `src/NileSpice.Web/wwwroot/fonts` for the pages. They are all free to use under the SIL Open Font License, which is next to each font.

### Moving from the old version

Back up the database first. The update keeps all dishes and users. Old dish ratings are removed, because an admin typed them in. Ratings from customers are kept. Dishes that are not samples start as main dishes, and the staff who edit the menu can move them. Admins become owners and employees become waiters.

The old site stored passwords as plain text. The first start after the update turns them into secure hashes, so start the site right after updating. Everyone keeps their password.

If two old accounts share an email, the older account keeps it. The other gets `#` and its id added (for example `name@mail.com#12`).

## Emails during development

No mail server is needed. Emails are saved in `src/NileSpice.Web/App_Data/mail` as web pages, with their pictures inside. Open the newest file and click the link. Booking emails are saved there too, within half a minute of when they are due.

### Send real emails with Gmail

You don't need a domain. The emails come from your own Gmail address.

1. Turn on 2-Step Verification on your Google account. Google asks for it before it makes app passwords.
2. Open [App passwords](https://myaccount.google.com/apppasswords), make one named "Nile Spice" and copy it.
3. Save the settings. Put your own Gmail address where it says `you@gmail.com`, the one you made the app password on. In PowerShell, the last line asks for the app password and hides it as you paste it, so it never shows on the screen or in the terminal's history:

```powershell
dotnet user-secrets set "Email:Host" "smtp.gmail.com" --project src/NileSpice.Web
dotnet user-secrets set "Email:User" "you@gmail.com" --project src/NileSpice.Web
dotnet user-secrets set "Email:FromAddress" "you@gmail.com" --project src/NileSpice.Web
dotnet user-secrets set "Email:Password" $([Net.NetworkCredential]::new('', (Read-Host 'App password' -AsSecureString)).Password.Replace(' ', '')) --project src/NileSpice.Web
```

4. Restart the site, press "Forgot password" for an account with your real email, and the email should arrive. Booking a table with that account sends the booking email too.

The settings stay on your computer, and the tests never use them. From then on, every booking on your copy sends real emails to its guest. Emails to the sample accounts (`@nilespice.test`) aren't sent, because those addresses are made up. If a password reset email fails, the page still works and the log says "Could not send the password reset email". A booking email that fails is tried again after 1, 5, 15 and 60 minutes, and the log says "Could not send the ... email for booking ..." each time. To save emails as files again, run `dotnet user-secrets remove "Email:Host" --project src/NileSpice.Web`. The app password can be cancelled at any time on the same Google page.

## How the code is organized

The project follows clean architecture. Each part may only use the parts above it in this table, except that Web also uses Infrastructure to start everything up.

| Project | What is inside |
| --- | --- |
| `src/NileSpice.Domain` | The rules of the restaurant: dishes, courses, prices, phone numbers, opening hours, tables and rooms, bookings, what counts as an activity |
| `src/NileSpice.Application` | Everything people can do, one small class per action |
| `src/NileSpice.Infrastructure` | The database, Identity accounts, Google, email, photo files, the activity history |
| `src/NileSpice.Web` | Pages, forms, both languages, booking tickets and the log files |
| `tests` | Automatic tests |

| Design pattern | Where | Why |
| --- | --- | --- |
| CQRS | `Application` | Actions that change data are separate from ones that only read |
| Mediator | `Sender` | Controllers send a request without knowing who handles it |
| Chain of responsibility | `Application/Messaging` | Every request is logged, checked for permission, checked for mistakes, then added to the activity history |
| Repository, Unit of work | `DishRepository`, `CourseRepository`, `RatingRepository`, `BookingRepository`, `AppDbContext` | Rules don't depend on the database |
| Adapter | `UserAccounts`, `ExternalLogins`, `PhotoStore` | The rest of the app never touches Identity or photo files directly |
| Decorator | `EditableLocalizer` | Texts the staff changed go on top of the ones the site came with |
| Strategy | `TextFormat`, `IEmailSender` | Swap how text is written or email is sent |
| Factory | `Dish.Create`, `Course.Create`, `TextFormatFactory` | An invalid dish or course can't exist; the right language is picked in one place |
| Value object | `LocalizedText` | English and Arabic text always travel together |
| Result | `Result` | Expected problems are returned, not thrown |
| Options | `SiteOptions`, `EmailOptions`, `ActivityOptions`, `PhotoOptions` | Settings are typed and checked |

### Changing text

The owner and managers change any text on the site itself. Their changes are kept in the database (tables `SiteParts` and `SiteWords`), and the texts below are what the site comes with.

English text is written in the pages as `@L["Our menu"]`. The Arabic is in `src/NileSpice.Web/Localization/UiText.ar.resx`. It is written in Egyptian dialect. A test fails if a text has no Arabic, or uses common formal words.

## Tests

```sh
dotnet test
```

The tests create their own temporary databases and delete them afterwards.
