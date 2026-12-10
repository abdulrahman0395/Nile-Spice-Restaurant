# Booking Emails Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Customers get five booking emails (confirmation, reminder, cancelled as you asked, cancelled by the restaurant, nobody came) through a database queue that a background job sends, with retries.

**Architecture:** The `Booking` aggregate owns its queue rows (`BookingEmail`), so they are saved in the same `SaveChangesAsync` as the booking change. An Application service (`IBookingMail`) sends due rows, applying the skip rules and the retry schedule held by the domain. The Web project writes every email, the password reset included, in one shared design (header band with the logo and name, a ticket box with the details and QR code, a button, a footer with the phones), behind one Application interface. An Infrastructure `BackgroundService` calls the service every 30 seconds.

**Tech Stack:** .NET 10, EF Core 10 (SQL Server), MailKit, QRCoder, xunit + WebApplicationFactory + AngleSharp.

**Spec:** `docs/superpowers/specs/2026-12-10-booking-emails-design.md`

## Global Constraints

- Reminder 3 hours before the start; none when that moment is not after the booking time. "Nobody came" due at `NoShowAt` (start + 30 min).
- Retries after 1, 5, 15 and 60 minutes; the row gives up after the 5th failure and the log gets an error line.
- Job interval 30 seconds. A setting of 0 turns the job off (the test site uses 0).
- Logs name the booking code and account id, never an email address or phone number.
- The SMTP sender never sends to an address whose domain ends in `.test`, for any email. The folder sender still saves them.
- QR code: PNG embedded in the message (`cid:`), holding `BookingQr.Link(PublicUrl, code)`. Links come from `Site:PublicUrl`, never the request.
- Arabic is Egyptian dialect with no English words. Banned: "كلمة المرور","البريد الإلكتروني","بريدك","الآن","غدًا","هذا","هذه","الذي","التي","ليس","سوف","لن ","لم ","إذا ","يمكنك","قائمتنا".
- Every new page text has Arabic (`LanguageTests.Every_page_text_has_Arabic`), every new error code has both languages.
- Email design: the mockup on the "Booking email design" canvas (hibiscus header band with the logo picture and the restaurant name and address, turmeric stripe, white card on the soft background, ticket box with a dashed QR stub, button in the main color, footer with the phones). Colors come from the Look part, so an admin's colors carry over. Tables and inline styles, 600 px wide, readable on a phone.
- Rows deleted 30 days after their booking ends, daily, whatever `Activity:KeepDays` says.
- Bookings that exist before the migration get English and no rows.
- Commits: one per task, author `98598395+AbdoAn203@users.noreply.github.com`, no Claude line. Never commit `.vscode/`.

## Review Focus

- A customer's note or name containing `<`, `&` or quotes: shown as text in the email, never as HTML. Test in Task 4.
- The Visit part hidden on Edit site: no phone line in the cancellation emails. Test in Task 4.
- The site off for hours: a late confirmation after the booking ended and a late reminder after the start are dropped; a late "nobody came" still goes. Unit tests in Task 1.
- Gmail down for every row in a batch: each row gets its own retry, and one failure doesn't stop the rest of the batch. Test in Task 5.
- A staff member cancelling their own booking: customer button, "as you asked" email, no question. Test in Task 6.

---

### Task 1: The booking owns its emails (Domain)

**Files:**
- Create: `src/NileSpice.Domain/Bookings/BookingEmail.cs` (entity + `BookingEmailKind`, `EmailOutcome`, `CancelledBy` enums)
- Modify: `src/NileSpice.Domain/Bookings/Booking.cs` (Language, Emails, Create, Cancel)
- Test: `tests/NileSpice.UnitTests/BookingEmailTests.cs`

**Interfaces:**
- Produces:
  - `enum BookingEmailKind { Confirmation, Reminder, CancelledAsAsked, CancelledByRestaurant, NobodyCame }`
  - `enum EmailOutcome { Sent, Dropped, GaveUp }`, `enum CancelledBy { Guest, Restaurant }`
  - `BookingEmail`: `int Id`, `int BookingId`, `Booking Booking`, `BookingEmailKind Kind`, `DateTimeOffset DueAt`, `DateTimeOffset? DoneAt`, `EmailOutcome? Outcome`, `int Failures`; `bool ShouldSend(DateTimeOffset now)`, `void Sent(DateTimeOffset now)`, `void Dropped(DateTimeOffset now)`, `bool Failed(DateTimeOffset now)` (true when it gave up); `const int ReminderBefore = 180` (minutes); retry delays `[1, 5, 15, 60]`.
  - `Booking.Language Language`, `Booking.IReadOnlyList<BookingEmail> Emails`
  - `Booking.Create(..., DateTimeOffset now, Language language = Language.English)`
  - `Booking.Cancel(DateTimeOffset at, bool byStaff, CancelledBy by = CancelledBy.Guest)`

- [ ] **Step 1: Write the failing tests** in `BookingEmailTests`, building bookings with `Booking.Create` and a fixed `now`:
  - `Booking_queues_a_confirmation_a_reminder_and_a_nobody_came_email`: kinds and due times are `now`, `start - 3h`, `start + 30 min`; `Language` is the one passed.
  - `A_booking_starting_within_three_hours_gets_no_reminder`.
  - `Cancelling_queues_the_email_for_who_asked`: `Guest` gives `CancelledAsAsked`, `Restaurant` gives `CancelledByRestaurant`, due at the cancel time; a refused cancel (already cancelled) adds nothing.
  - `ShouldSend` rules: confirmation false once cancelled and once `now >= EndsAt`; reminder false once cancelled, arrived or started; nobody-came true only when `NobodyCame(now)`; both cancellation kinds always true, also hours late.
  - `A_failed_email_waits_1_5_15_60_minutes_then_gives_up`: four `Failed` calls return false and move `DueAt` to `now + 1/5/15/60 min`; the fifth returns true with `Outcome == GaveUp` and `DoneAt` set.
- [ ] **Step 2: Run** `dotnet test tests/NileSpice.UnitTests --filter BookingEmailTests`. Expected: build fails (no `BookingEmail`).
- [ ] **Step 3: Implement.** `Emails` uses a private `_emails` list like `_places`. `Cancel` adds its row only on success.
- [ ] **Step 4: Run** the unit project. Expected: all pass.
- [ ] **Step 5: Commit** "Let a booking keep the emails it owes its guest".

### Task 2: Store the queue (Infrastructure persistence)

**Files:**
- Modify: `src/NileSpice.Infrastructure/Persistence/Configurations.cs` (Booking.Language; new `BookingEmailConfiguration`)
- Create: migration `Persistence/Migrations/20261210120000_BookingEmails.cs` (+ Designer, snapshot)
- Modify: `src/NileSpice.Domain/Bookings/IBookingRepository.cs`, `Persistence/BookingRepository.cs`
- Test: `tests/NileSpice.IntegrationTests/BookingEmailStoreTests.cs`

**Interfaces:**
- Consumes: Task 1 types.
- Produces: `IBookingRepository.ListDueEmailsAsync(DateTimeOffset now, int take, CancellationToken) -> Task<List<BookingEmail>>` (with `Booking`, oldest due first, not done); `IBookingRepository.ForgetEmailsAsync(DateTimeOffset endedBefore, CancellationToken) -> Task<int>`.

- [ ] **Step 1: Write the failing tests:**
  - `Booking_stores_its_language_and_emails`: insert through `Booking.Create(..., Language.Arabic)`, read back Language and three rows.
  - `An_old_database_gets_English_and_no_emails`: migrate a fresh database to `20261206210000_AccountGuids`, insert a booking with SQL, migrate to the latest, then the booking reads Language English and has no email rows. Use the pattern in `StartupTests` for a throwaway database if it has one; drop it afterwards.
  - `ListDueEmailsAsync` returns only due, not-done rows, oldest first, limited to `take`; `ForgetEmailsAsync` deletes rows of bookings that ended before the cutoff and keeps the rest.
- [ ] **Step 2: Run them.** Expected: fail (no column, no table).
- [ ] **Step 3: Implement.** `Language` and `Kind`/`Outcome` stored as strings (max 10 / 30 / 10) like other enums; `Language` default value `English` in the migration. Table `BookingEmails`, cascade from `Bookings`, index on `DueAt` filtered to `[DoneAt] IS NULL`. Generate with `dotnet ef migrations add BookingEmails` against Infrastructure with Web as startup, then rename to the round timestamp `20261210120000` (file names and the `[Migration]` id) like the earlier ones, with a doc comment.
- [ ] **Step 4: Run** these tests and `BookingTests`. Expected: pass.
- [ ] **Step 5: Commit** "Store the booking emails waiting to go out".

### Task 3: Senders carry pictures and skip `.test`

**Files:**
- Create: `src/NileSpice.Application/Abstractions/IEmailSender.cs` (moved from Infrastructure, now public)
- Modify: `src/NileSpice.Infrastructure/Email/EmailSenders.cs`, `Email/EmailOptions.cs`, `Email/AccountEmails.cs` (namespace only)
- Modify: `tests/NileSpice.IntegrationTests/Site.cs` (fake sender, job off)
- Test: `tests/NileSpice.UnitTests/EmailTests.cs`

**Interfaces:**
- Produces: `public interface IEmailSender { Task SendAsync(EmailMessage message, CancellationToken cancellationToken); }`; `public sealed record EmailMessage(string FromName, string ToName, string ToAddress, string Subject, string Html, IReadOnlyList<EmailPicture>? Pictures = null)`; `public sealed record EmailPicture(string Id, string MediaType, byte[] Bytes)`; `public static class EmailAddresses { public static bool CanReceive(string address); }` (false for a `.test` domain, any capitals); `EmailOptions.QueueSeconds = 30`.
- Test fixture produces: `site.Mail` (`SentMail : IEmailSender`, `List<EmailMessage> All`, `bool IsDown` makes `SendAsync` throw).

- [ ] **Step 1: Write the failing tests:** `CanReceive` false for `a@example.test` and `a@EXAMPLE.TEST`, true for `a@gmail.com` and `a@test.com`.
- [ ] **Step 2: Run.** Expected: build fails.
- [ ] **Step 3: Implement.**
  - SMTP: return early (debug log, no address) when `!CanReceive`; each picture becomes a `BodyBuilder.LinkedResources` entry whose `ContentId` is the picture's `Id`.
  - Folder: before saving, replace each `cid:{Id}` with `data:{MediaType};base64,...`.
  - Fixture: `services.AddSingleton<IEmailSender>(Mail)` and `Email:QueueSeconds=0`.
- [ ] **Step 4: Run** the unit project and the integration `AccountTests` (the reset email still flows). Expected: pass.
- [ ] **Step 5: Commit** "Let emails carry pictures and never mail the sample addresses".

### Task 4: One email design, and the five booking emails (Web)

**Files:**
- Create: `src/NileSpice.Application/Abstractions/IEmailWriter.cs` (replaces `IEmailTexts.cs`)
- Create: `src/NileSpice.Web/Emails/EmailLayout.cs` (the shared design), `src/NileSpice.Web/Emails/EmailWriter.cs` (replaces `Localization/EmailTexts.cs`)
- Modify: `src/NileSpice.Infrastructure/Email/AccountEmails.cs` (sends what the writer returns), `tests/NileSpice.IntegrationTests/EditingTests.cs` (its `EmailText` helper)
- Modify: `src/NileSpice.Web/Tickets/BookingQr.cs` (add `Png`), `Tickets/TicketPdf.cs` and `Localization/BookingText.cs` (move `Facts` there to share it), `Localization/UiText.ar.resx`, `DependencyInjection.cs`
- Test: `tests/NileSpice.IntegrationTests/BookingEmailTests.cs` (writer part)

**Interfaces:**
- Consumes: `EmailMessage`, `EmailPicture` (Task 3); `BookingEmailKind` (Task 1).
- Produces: `public interface IEmailWriter { EmailMessage PasswordReset(string toName, string toAddress, string link, Language language); EmailMessage Booking(BookingEmailKind kind, BookingDto booking, Language language, string toName, string toAddress); }`; `BookingQr.Png(string link) -> byte[]`; `BookingText.Facts(this IStringLocalizer<UiText> text, ITextFormat format, BookingDto booking)` returning the ticket's `(Label, Value, Typed)` rows.

- [ ] **Step 1: Write the failing tests** (resolve `IEmailWriter` from a scope, like `EditingTests.EmailText`):
  - The password reset email has the header with the restaurant name and a logo picture (`cid:` of a PNG), and still the reset link; the existing reset and editing tests keep passing.
  - Confirmation in English: subject names the restaurant; HTML holds the booking code, the place names, the link `https://nilespice.test/bookings/{code}`, `cid:` of the one PNG picture, and the no-show rule line.
  - Same in Arabic: `dir="rtl"`, Arabic subject.
  - `CancelledAsAsked` holds the "if you didn't ask for this" line with the site's phone numbers; with Visit hidden, no phone numbers.
  - `NobodyCame` holds a button to `https://nilespice.test/book`.
  - A note `<b>"Tom & Jerry"</b>` appears encoded, never as a `<b>` element.
- [ ] **Step 2: Run.** Expected: build fails.
- [ ] **Step 3: Implement.** Switch the culture to the booking's language the way `EmailTexts` does and make the `ITextFormat` inside that switch. Build `EmailLayout` from the mockup, with colors from the Look part and every typed text encoded. The logo picture is the drawn mark as PNG (`img/logo/app-icon.png`) unless the site has its own PNG or JPG logo. Greeting reuses `"Hello {0},"`. Details reuse the ticket's labels through `Facts` plus place names and booking number. Each email's own words (subject, first line, button, last line) are new keys with Egyptian Arabic. Reminder and confirmation carry the QR and the "open your booking" button.
- [ ] **Step 4: Run** the writer tests, `TicketTests`, and both `LanguageTests`. Expected: pass.
- [ ] **Step 5: Commit** "Give the emails the restaurant's look and write the booking emails".

### Task 5: Send the queue

**Files:**
- Create: `src/NileSpice.Application/Abstractions/IBookingMail.cs`, `src/NileSpice.Application/Bookings/BookingMail.cs`
- Create: `src/NileSpice.Infrastructure/Email/BookingMailer.cs`
- Modify: `src/NileSpice.Infrastructure/Activities/ActivityCleanup.cs`, `Infrastructure/DependencyInjection.cs`, `Application/DependencyInjection.cs`
- Test: `tests/NileSpice.IntegrationTests/BookingEmailTests.cs` (sending part)

**Interfaces:**
- Consumes: Tasks 1-4 (`IEmailWriter.Booking`).
- Produces: `public interface IBookingMail { Task SendDueAsync(DateTimeOffset now, CancellationToken cancellationToken); Task ForgetOldAsync(DateTimeOffset now, CancellationToken cancellationToken); }`; test helper `site.SendBookingEmails(DateTimeOffset now)`.

- [ ] **Step 1: Write the failing tests** (book through the browser, then call `SendDueAsync` with chosen times):
  - `A_booking_is_confirmed_by_email`: one message to the customer's address in the page's language; a second run sends nothing more.
  - `The_reminder_goes_three_hours_before`: nothing at booking time beyond the confirmation; the reminder at `start - 3h + 1 min`.
  - `A_cancelled_booking_gets_no_reminder`.
  - `Nobody_came_is_sent_half_an_hour_after_the_start` and not after the guests arrived (insert a booking near now, mark arrived, run at `NoShowAt + 1 min`).
  - `A_failed_email_is_tried_again`: with `site.Mail.IsDown`, two due rows both get `Failures == 1` and a later `DueAt`; once it is back, running at `now + 1 min` sends both.
  - `Old_email_rows_are_forgotten`: `ForgetOldAsync(now)` deletes rows of a booking that ended 31 days ago and keeps one that ended 29 days ago.
- [ ] **Step 2: Run.** Expected: fail.
- [ ] **Step 3: Implement.** `BookingMail` takes up to 50 due rows, saves after each row. It drops a row when `!ShouldSend(now)`, and otherwise reads the `BookingDto` and the account (`IUserAccounts.FindAsync`), writes, sends and marks it sent. On an exception other than cancellation it calls `Failed`: a warning while retrying, an error when it gives up, naming kind, booking code and account id only. `BookingMailer` (BackgroundService) returns at once when `QueueSeconds <= 0`, else runs on a `PeriodicTimer(QueueSeconds, clock)` in its own scope, catching and logging like `ActivityCleanup`. `ActivityCleanup` drops its early return: it always calls `ForgetOldAsync` daily and deletes activity only when `KeepDays > 0`.
- [ ] **Step 4: Run** these tests and `ActivityTests` (both projects). Expected: pass.
- [ ] **Step 5: Commit** "Send the booking emails from a queue".

### Task 6: Booking and cancelling feed the queue (Application + Web)

**Files:**
- Modify: `src/NileSpice.Application/Bookings/Bookings.cs` (`BookTableCommand`, `CancelBookingCommand` and handlers), `src/NileSpice.Domain/Bookings/BookingErrors.cs`, error resx files
- Modify: `src/NileSpice.Web/Controllers/BookController.cs`, `BookingsController.cs`, `Views/Bookings/Show.cshtml`, `Views/Bookings/_BookingItem.cshtml`, new `Views/Bookings/_CancelForm.cshtml`, `wwwroot/js/site.js`, `Views/Shared/_Layout.cshtml`, css
- Test: `tests/NileSpice.IntegrationTests/BookingTests.cs`, `BookingEmailTests.cs`

**Interfaces:**
- Produces: `BookTableCommand(..., string? Note, Language Language = Language.English)`; `CancelBookingCommand(string Code, CancelledBy? By = null)`; error `booking.cancel.who` when staff cancel someone else's booking with no `By`.

- [ ] **Step 1: Write the failing tests:**
  - Booking on the Arabic page stores Arabic.
  - A host on a customer's booking: `Press(page, "The guest asked")` queues `CancelledAsAsked`; `Press(page, "We're cancelling it")` queues `CancelledByRestaurant`; a raw post with no `by` is refused with the new message and the booking stays.
  - A customer cancelling their own queues `CancelledAsAsked`; so does a host cancelling their own booking, whose page shows the single "Cancel booking" button.
  - Update the existing staff-cancel tests that press "Cancel booking" on someone else's booking to press a choice.
- [ ] **Step 2: Run.** Expected: fail.
- [ ] **Step 3: Implement.**
  - `BookController` passes `format.Language`.
  - The cancel handler uses `CancelledBy.Guest` for the account's own booking. On someone else's booking it requires `By`.
  - `_CancelForm` is the one cancel form for both views. For someone else's booking it holds two real submit buttons, `name="by"` with values `Guest` and `Restaurant`. With scripts on, they are replaced by one "Cancel booking" button. That button opens the shared confirm dialog showing "Keep it" and the two choices, and the chosen one submits through its real button (`requestSubmit(button)`). Without scripts the two buttons show as they are.
  - The dialog text adds "We'll email the guest."
- [ ] **Step 4: Run** `BookingTests`, `BookingEmailTests`, both `LanguageTests`. Expected: pass. Check the dialog once in a throwaway copy on port 5399 with Playwright, then stop it and drop its database.
- [ ] **Step 5: Commit** "Ask staff who wanted a booking cancelled".

### Task 7: Edit the booking emails' words

**Files:**
- Modify: `src/NileSpice.Domain/Site/SitePart.cs` (add `BookedEmail, ReminderEmail, CancelledEmail, RestaurantCancelledEmail, NobodyCameEmail`), `src/NileSpice.Web/Localization/PartWords.cs`, `Models/SiteForms.cs`, `Controllers/SiteController.cs`, `Views/Site/Index.cshtml`, new `Views/Site/BookingEmails.cshtml` (list) and `Views/Site/BookingEmail.cshtml` (one email), any `Reset` switch over `SitePart`
- Test: `tests/NileSpice.IntegrationTests/EditingTests.cs`

**Interfaces:**
- Consumes: the new word keys of Task 4.
- Produces: pages `/site/booking-emails` and `/site/booking-emails/{slug}` with slugs `booked`, `reminder`, `cancelled`, `restaurant-cancelled`, `nobody-came`; `BookingEmailForm : PartForm` whose `Part` comes from the slug.

- [ ] **Step 1: Write the failing tests:** saving a new English and Arabic subject on `/site/booking-emails/booked` changes the next written confirmation in both languages; "put it back" on that page restores it and leaves the reminder's changed words alone; an unknown slug is a 404.
- [ ] **Step 2: Run.** Expected: fail.
- [ ] **Step 3: Implement.** Each part's `PartWords` lists that email's own keys with labels saying where they show. The greeting stays in the password email's part, labelled as the greeting of every email. Edit site lists "Booking emails" under the password email.
- [ ] **Step 4: Run** `EditingTests`, `SiteTests`, both `LanguageTests`. Expected: pass.
- [ ] **Step 5: Commit** "Let the owner edit the booking emails".

### Task 8: The booking page points to the inbox

**Files:**
- Modify: `src/NileSpice.Web/Controllers/BookController.cs`, `BookingsController.cs` (Show), `Views/Bookings/Show.cshtml`, `UiText.ar.resx`
- Test: `tests/NileSpice.IntegrationTests/BookingTests.cs`

**Interfaces:**
- Consumes: `Inboxes.For(string email)` (already built).

- [ ] **Step 1: Write the failing tests:** a customer signed up with a `@gmail.com` address books, follows the redirect, and sees "The details are on their way to your email." and one `a[target=_blank]` to `https://mail.google.com/mail/`. A `.test` customer sees the line and no link. Opening the booking page again later shows neither.
- [ ] **Step 2: Run.** Expected: fail.
- [ ] **Step 3: Implement.** `BookController` sets a one-time TempData flag with the redirect. `Show` looks up the signed-in account's email only when the flag is there and the booking is theirs, and passes the `Inbox?` in the page model.
- [ ] **Step 4: Run** `BookingTests` and both `LanguageTests`, then the full unit and integration suites. Expected: all pass, apart from failures shown to exist before this work.
- [ ] **Step 5: Commit** "Point to the inbox after booking".
