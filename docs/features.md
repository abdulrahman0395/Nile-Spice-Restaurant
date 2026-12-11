# What the site does

## Who can do what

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

## Editing the site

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

## Tables and rooms

Edit site has a Tables and rooms page (`/site/tables`) with a drawing of the restaurant. It starts with twelve tables (five for 2 by the windows, four for 3 and three for 5) and two family rooms (for 8 and 12). The owner and managers can:

- drag a table or room to move it, or move it with the arrow keys or the arrow buttons. It stops at the walls;
- press one to change its number or seats. Tables have 2 to 10 seats and family rooms 4 to 20. Two tables can't share a number, but a table and a room can;
- add a table or room. It gets the next free number and the first empty spot. If there is no empty spot, it goes where it is least in the way, and the site asks to drag it into place;
- remove one. Guests can't book it anymore, but it stays in the database so past bookings still name it.

A table or room with bookings coming up can't be removed or lose seats until they are over or cancelled. Changing the family rooms changes the biggest group the site books (see below).

## Booking a table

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

## Accounts

Nobody can lock, delete or change the role of their own account, and only an owner makes or removes owners, so one owner always stays. Their own password changes only from their profile, where the current one is needed. Changing their own email needs the current password too. Locking, deleting or changing a role ends the person's open sessions at once. Only someone who may lock the account can open it again. A new password does not.

Each account has a Guid for its id, as in `/dashboard/users/9b1e4c7a-52d3-4f0e-a1c8-08de34f7a2b6`, so nobody can guess one and the ids don't tell how many accounts there are. A database from before this keeps every account with its bookings, ratings, history and Google sign-in. Everyone has to sign in once more after the update.

## Ratings and comments

Only customers rate. Each one can rate each dish once and the restaurant once, and can edit or remove their own rating at any time. A rating is 1 to 5 stars and, if they like, a comment of up to 500 characters. Both are saved together.

The site gives the staff no way to add, change or hide what customers said, good or bad. Deleting a dish deletes its ratings, and that is the only way. When an account is deleted, its ratings stay and show as "A former customer". Readers see the first name only.

The newest comments about the restaurant are on the home page, and all of them are at `/reviews`. The ones about a dish are in its card on the menu and at `/menu/{id}/reviews`.

## Photos

Dishes, the staff and customers can have a photo from a phone or computer: JPG, PNG or WebP, up to 10 MB. People change their own photo by pressing it on their profile, and those who edit the menu change a dish photo by pressing it on the dish page. A dish without a photo shows a star. Only the owner and managers can use a link to a photo on another site instead, for a dish or for themselves. The site makes a smaller WebP copy and keeps only that copy, so hidden details such as where the photo was taken are gone. A photo is deleted when nothing uses it any more.

Photos are kept in `src/NileSpice.Web/App_Data/photos`, not in the database. Back up both. To move the folder, set `Photos:Folder`.

## Mobile numbers

They are optional. People can sign in with theirs instead of their email, so no two accounts can have the same number. Egyptian mobile numbers can be typed in any common way. Numbers from other countries start with + and the country code. All are saved in one form, such as `+201012345678`. Only the person, the owner and managers see a number, and hosts see it on bookings. The site doesn't check who owns it, and never writes it to the logs or the activity history.
