# Working on the site

How to run the site is in the [README](../README.md#run-it). This page covers the rest: Google sign-in, emails, changing text, the logs and recording the tour.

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

## Changing text

The owner and managers change any text on the site itself. Their changes are kept in the database (tables `SiteParts` and `SiteWords`), and the texts below are what the site comes with.

English text is written in the pages as `@L["Our menu"]`. The Arabic is in `src/NileSpice.Web/Localization/UiText.ar.resx`. It is written in Egyptian dialect. A test fails if a text has no Arabic, or uses common formal words.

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

## Recording the tour

The GIFs in the [case study](https://abdulrahman0395.github.io/Nile-Spice-Restaurant/case-study/) and the picture at the top of the README are real runs of the site, recorded by [a script](../tools/tour) that signs in as each person and does what they do. The guests, staff and words are samples.

To record them again after changing the pages, run `tools/tour/tour.ps1`. It needs Node.js and Python with Pillow, and uses its own throwaway database.
