# Booking emails

Design, 2026-12-10. Approved by the user on 2026-12-10.

## Why

A customer who books should have the booking number and the code to show at the door in their inbox, not only on the site. A reminder cuts no-shows: today a no-show keeps a table empty for half an hour before the booking cancels itself. And when the staff cancel a booking, the customer should hear about it instead of turning up for nothing. This is a practice app, so building it the way real systems send email they can't lose is part of the point.

Email sending through Gmail already works (README, "Send real emails with Gmail"). Only the password reset email exists today.

## What the customer gets

1. **Confirmation**, right after booking: the day, time and length, the number of guests, the tables or rooms, their note, the booking number, the QR code, a button that opens the booking page (where the ticket is downloaded), and the rule the site already shows everywhere: a booking cancels itself if nobody has come half an hour after the start.
2. **Reminder**, 3 hours before the start, with the same details. It is not sent if the booking was cancelled or the guests have arrived by then. A booking made less than 3 hours ahead gets no reminder.
3. **Cancelled as you asked**, when customers cancel their own booking, or staff cancel it because the guest called and asked: which booking it was, that it is cancelled, and "if you didn't ask for this, call us" with the restaurant's phone numbers when the site shows them. One email for both cases, my call: it says the same thing.
4. **Cancelled by the restaurant**, when staff cancel a booking for the restaurant's own reasons: which booking it was, that the restaurant had to cancel it and is sorry, with the phone numbers the same way.
5. **Cancelled because nobody came**, half an hour after the start when nobody has come: which booking it was, that it cancelled itself and its places are free again, and a button to book again.

Every account has an email (it is required on sign-up, and Google gives one), so every booking gets its emails.

## The staff cancel button

When the owner, a manager or a host cancels someone else's booking, the check that pops up asks who wanted it cancelled, with two buttons instead of one. The user's choice. Each sends its own email (3 or 4 above).

```
Cancel booking 4821?
Its place will be free for others again. We'll email the guest.
[ Keep it ]   [ The guest asked ]   [ We're cancelling it ]
```

Staff cancelling their own booking get the customer's button and the "as you asked" email, like any customer. A staff cancel of someone else's booking that comes without a choice (for example from a page left open since before this change) is refused with a message asking them to choose, so no guest gets the wrong email. My call.

Right after booking, the page that shows the new booking says the details were emailed, with the same "open your inbox" button as the password reset page when the account's address is at a known provider (the user asked for this). The button is already built for the password reset page and is reused. Here it comes from the signed-in account's own address, which shows nothing to anyone else.

Each email is in the language the customer used when booking. Its words can be changed on Edit site, Emails page, in both languages, like the password reset email, and each has the usual "put it back" button. The Arabic is Egyptian dialect.

## Approaches

| | A. Send inside the request | B. Queue, then a background job sends (picked) |
|---|---|---|
| How | The page sends the email before it answers, like the password reset | The booking is saved together with its "emails to send"; a background job sends them within seconds |
| Booking page | Waits about 1 s for Gmail | Answers at once |
| If Gmail is down | The email is lost, only logged | Tried again until it goes |

The user picked B. The reminder needs a background job anyway, and one job then handles all the emails.

The ticket travels as the QR code plus a button, not as an attached PDF (the user's choice: the QR code opens the booking page, which has the download). The QR code has to be a picture inside the email: Gmail doesn't load pictures from the user's computer, and doesn't show SVG in emails at all.

## How it works

- **A queue table** of emails to send. Each row has the booking, the kind of email, when to send it, when it was sent, how many tries failed, and whether it gave up. Rows are saved in the same database save as the booking change, so a booking and its emails are stored together or not at all.
  - Booking a table adds a confirmation row for now, a reminder row for 3 hours before the start when that is still ahead, and a "nobody came" row for half an hour after the start. The site never saves a no-show (a booking just counts as cancelled from then), so this row is what notices it.
  - A staff member cancelling someone's booking adds a row for now of the kind they picked: "as you asked" or "by the restaurant". A customer cancelling their own adds an "as you asked" row.
- **The booking remembers its language**, taken from the page's language when it is booked. Bookings made before this get English, the site's default.
- **A background job** checks the queue every 30 seconds, the same way the site's daily history cleanup already runs. It takes the rows that are due, oldest first, builds each email at sending time from the booking as it is then and the current words, sends it to the account's email, and marks it sent.
  - Confirmations and reminders for a booking that is cancelled by then are marked done without sending. Reminders are also dropped once the guests have arrived or the booking has started, and confirmations once the booking has ended (for example after the site was off for a while). My call.
  - A "nobody came" row is sent only if, when it is due, nobody has come and the booking wasn't cancelled. Otherwise it is marked done without sending.
  - Cancellation and "nobody came" emails still go out when late, since they stay true.
  - A failed send is tried again after 1, 5, 15 and 60 minutes. After the fifth failure the row gives up and the log gets an error line.
  - The Gmail (SMTP) sender skips addresses on the `.test` domain, for every email including the password reset. That domain can never receive mail, so the sample accounts stop bouncing into the sender's inbox. The development folder sender still saves them, so signing in as a sample customer still shows the emails as files. My call.
- **Bookings made before this ships get no queue rows**, so nothing is sent for them. My call: a burst of late confirmations would confuse more than help.
- **The QR code** holds the same link as the ticket's (the site's address, then `/bookings/{code}`). It goes in the email as a PNG picture embedded in the message. The mail sender learns to carry embedded pictures. The development folder sender saves the picture inside the saved page, so it still shows when the file is opened.
- **Rows are deleted** 30 days after their booking ends, by the existing daily cleanup.
- **Logs** name the booking number and the account id, never an email address or phone number, as today.

## Goals, non-goals, anti-goals

Goals: the five emails above, reliable delivery with retries, editable words in both languages.

Not part of this:
- An attached PDF, SMS or WhatsApp.
- Emails for bookings the staff make for phone guests. That comes with the next feature, which will reuse this queue.
- A way for customers to turn the emails off.
- More than one running copy of the site. Two copies could send the same email twice.

Must never happen:
- A booking failing, or the page waiting, because email is down.
- An email address or phone number in the logs or the activity history.
- A confirmation or reminder going out for a booking that is already cancelled.
- A "nobody came" email for guests who came, or for a booking that was cancelled first.

## Tests

- Booking adds the right queue rows, and none for the reminder when the start is under 3 hours away.
- Running the job at a set time sends the confirmation to a fake sender, with the booking number, the link and the QR picture, in the booking's language.
- The reminder goes out only once it is due, and not at all after a cancellation or an arrival.
- A staff cancellation sends the email for the choice picked, and only that one. A customer's own cancellation sends the "as you asked" email. A staff cancel of someone else's booking with no choice is refused and the booking stays.
- The "nobody came" email goes out half an hour after the start, and not at all when the guests arrived or the booking was cancelled first.
- Right after booking, the page shows the inbox button for a Gmail account and none for a `.test` one.
- A failing sender is tried again later and gives up after five tries.
- Words changed on Edit site show up in the next email.
- A database from before this still works: old bookings get English and no emails.
- The Gmail sender never sends to a `.test` address. The folder sender still saves those emails.

## Left to the builder

Names of the table, columns and classes; the email's HTML layout (start from the password reset email's); how the background job reaches the site's address and the QR code maker, which live in the web project today (the password reset texts already use an Application interface implemented in the web project); how the language reaches the booking command.
