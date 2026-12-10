# Open-your-inbox button Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** The "Check your email" page after "Forgot your password?" shows a button to the person's webmail inbox when the typed address is at a known provider.

**Architecture:** A small lookup in the Web project turns an email address into an inbox (button text and web address) or nothing. The forgot-password action passes it to the sent page as its model. The button text is a normal page text, so it has Arabic and can be edited with the site's other words.

**Tech Stack:** ASP.NET Core MVC, IStringLocalizer<UiText> with UiText.ar.resx, xunit, AngleSharp.

**Spec:** `docs/superpowers/specs/2026-12-10-inbox-button-design.md`

## Global Constraints

- Providers and domains, exactly: Gmail (gmail.com, googlemail.com), Outlook (outlook.com, hotmail.com, live.com, msn.com), Yahoo (yahoo.com, ymail.com), iCloud (icloud.com, me.com, mac.com), Proton (proton.me, protonmail.com, pm.me).
- Inbox addresses: https://mail.google.com/mail/, https://outlook.live.com/mail/, https://mail.yahoo.com/, https://www.icloud.com/mail/, https://mail.proton.me/.
- Capitals in the address don't matter. The button opens in a new tab (`target="_blank" rel="noopener"`). Other domains get no button.
- "Not there? Look in Spam." shows for every address.
- Arabic is Egyptian dialect with no English words; provider names in Arabic letters. Banned words from the earlier sessions stay banned.
- The button comes only from the typed address, never from the account on file.

## Review Focus

- An address with spaces around it or a trailing dot in the domain: the form's email check already refuses these, so no button logic is needed. Covered by the existing validation.
- A subdomain such as `mail.gmail.com` or a lookalike such as `gmail.co`: no button. Unit test below.
- An address with two `@`: refused by the form's email check before the lookup runs.

---

### Task 1: The lookup, the sent page and its words

**Files:**
- Create: `src/NileSpice.Web/Models/Inboxes.cs`
- Modify: `src/NileSpice.Web/Controllers/AccountController.cs` (forgot-password POST, the `return View("ForgotPasswordSent")` line)
- Modify: `src/NileSpice.Web/Views/Account/ForgotPasswordSent.cshtml`
- Modify: `src/NileSpice.Web/Localization/UiText.ar.resx`
- Test: `tests/NileSpice.UnitTests/InboxTests.cs`, `tests/NileSpice.IntegrationTests/AccountTests.cs`

**Interfaces:**
- Produces: `public sealed record Inbox(Func<IStringLocalizer<UiText>, string> Label, string Url)` and `public static class Inboxes { public static Inbox? For(string email); }` in namespace `NileSpice.Web.Models`. The booking emails work reuses `Inboxes.For` on the booking page.

- [ ] **Step 1: Write the failing tests**

Unit (`InboxTests`): a theory over all 15 domains asserting `Inboxes.For($"sara@{domain}")!.Url` equals the provider's address; `Inboxes.For("Sara@GMAIL.com")!.Url == "https://mail.google.com/mail/"`; `Inboxes.For(x)` is null for `sara@example.test`, `sara@mail.gmail.com`, `sara@gmail.co`.

Integration (`AccountTests`):
- `Forgot_password_links_a_Gmail_address_to_its_inbox`: after sending a `@gmail.com` address, the page has one `a[target=_blank]` with href `https://mail.google.com/mail/`, text `Open Gmail`, rel containing `noopener`, and the text `Not there? Look in Spam.`.
- `Forgot_password_finds_the_inbox_whatever_the_capitals`: `@GMAIL.COM` gets the same link.
- `Forgot_password_shows_no_inbox_for_other_addresses`: a `NewEmail()` (`.test`) address gets no `a[target=_blank]` but still the spam line.
- `Forgot_password_names_the_inbox_in_Arabic`: in Arabic, a `@hotmail.com` address gets link text `افتح أوتلوك`.

- [ ] **Step 2: Run them and see them fail**

Run: `dotnet test tests/NileSpice.UnitTests --filter InboxTests` (fails to build: no `Inboxes`), then the four integration tests by name (fail: no link).

- [ ] **Step 3: Build it**

- `Inboxes.For`: take the part after the last `@`, look it up in a case-insensitive dictionary of the 15 domains. Each provider's label is `text => text["Open Gmail"]` and so on, written that way so the Arabic check finds the keys.
- Controller: `return View("ForgotPasswordSent", Inboxes.For(form.Email));`
- View: `@model Inbox?`; when not null, `<p><a class="btn btn--primary" href="@Model.Url" target="_blank" rel="noopener">@Model.Label(L)</a></p>`; then `<p>@L["Not there? Look in Spam."]</p>` before "Back to sign in".
- Arabic: Open Gmail = افتح الجيميل, Open Outlook = افتح أوتلوك, Open Yahoo Mail = افتح ياهو, Open iCloud Mail = افتح آي كلاود, Open Proton Mail = افتح بروتون, Not there? Look in Spam. = مش لاقي الإيميل؟ بُص في السبام.

- [ ] **Step 4: Run the tests and see them pass**

Run the unit project and the integration `AccountTests`, `LanguageTests` (both projects) and the existing forgot-password tests. Expected: all pass.

- [ ] **Step 5: Commit**

One commit with the code, tests, this plan and the spec, author `98598395+AbdoAn203@users.noreply.github.com`, no Claude line.
