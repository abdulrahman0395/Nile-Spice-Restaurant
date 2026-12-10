# Open-your-inbox button

Design, 2026-12-10. Approved in chat.

## Why

After "Check your email", people leave the site and look for their mail app. A button straight to their inbox saves those steps, mostly on phones.

## Approaches

- **Web links to the provider's inbox** (picked). They work everywhere. On a phone they may open the provider's website instead of its app.
- App links such as `googlegmail://` open the app, but break when it isn't installed. Not used.
- Picking the provider from the account on file would show whether an account exists. Not used: the button comes only from the address the person typed.

## Design

- The "Check your email" page after "Forgot your password?" shows one button when the typed address is at:
  - Gmail: gmail.com, googlemail.com
  - Outlook: outlook.com, hotmail.com, live.com, msn.com
  - Yahoo: yahoo.com, ymail.com
  - iCloud: icloud.com, me.com, mac.com
  - Proton: proton.me, protonmail.com, pm.me
- Capitals in the address don't matter. The button opens the inbox in a new tab. Any other address, such as a work one, gets no button.
- Under it, for every address: "Not there? Look in Spam."
- Arabic pages name the provider in Arabic letters, since they have no English words. The words can be changed with the site's other words.
- The booking page gets the same button with the booking emails (see `2026-12-10-booking-emails-design.md`).

## Not doing

App links, other providers, and looking up the account's real address.

## Tests

A Gmail address gets the Gmail button, capitals don't change that, an unknown domain gets no button, and the Arabic page shows the Arabic name.
