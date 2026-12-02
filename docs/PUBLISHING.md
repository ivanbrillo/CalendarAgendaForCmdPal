# Publishing Calendar Agenda

How Calendar Agenda gets to the Microsoft Store and WinGet. Command Palette only finds extensions that
are installed as MSIX packages (see [PowerToys#47076](https://github.com/microsoft/PowerToys/issues/47076)),
so both channels ship the MSIX built by `build-msix.ps1`.

## 1. Microsoft Store

### One-time setup

1. Sign up as an **individual developer** at <https://developer.microsoft.com/store/register>.
   Individual accounts are free; Microsoft verifies your identity with a government ID and a selfie.
2. In [Partner Center](https://partner.microsoft.com/dashboard/apps-and-games/overview), choose
   **Apps and games > New product > MSIX or PWA app** and reserve the name
   **Calendar Agenda for Command Palette**.
3. Open **Product management > Product identity** and copy:
   - `Package/Identity/Name`, for example `12345ivanbrillo.CalendarAgendaforCommandPalette`
   - `Package/Identity/Publisher`, for example `CN=1A2B3C4D-...`
   - `Package/Properties/PublisherDisplayName`
4. In the GitHub repository, go to **Settings > Secrets and variables > Actions > Variables** and add them
   as `STORE_IDENTITY_NAME`, `STORE_PUBLISHER` and `STORE_PUBLISHER_DISPLAY_NAME`.

### Each release

1. Run the **Release** workflow (Actions tab > Release > Run workflow, version e.g. `1.0.0`), or push a tag `v1.0.0`.
2. Download `CalendarAgenda_<version>.0.msixbundle` from the GitHub release.
3. In Partner Center, start a submission and fill in the sections below. Then upload the bundle under **Packages**.

### Submission details

**Pricing and availability**: Free. All markets.

**Properties**
- Category: *Productivity* (subcategory none).
- Privacy policy URL: `https://github.com/ivanbrillo/CalendarAgendaForCmdPal/blob/main/PRIVACY.md`
- Website: `https://github.com/ivanbrillo/CalendarAgendaForCmdPal`
- Support contact: `https://github.com/ivanbrillo/CalendarAgendaForCmdPal/issues`
- System requirements: keyboard, Windows 10 version 2004 or later.

**Age ratings**: complete the questionnaire. There's no user-generated content shared with others, no purchases and no location use, so it rates *3+ / Everyone*.

**Store listing (English)**

- *Product name*: Calendar Agenda for Command Palette
- *Short description*:
  > Your upcoming meetings from Outlook, Google and iCloud calendars in PowerToys Command Palette, with one-keypress join.
- *Description*:
  > See what's on now and next without opening your calendar. Calendar Agenda adds your upcoming meetings to PowerToys Command Palette: press Win+Alt+Space, type "agenda", and your day is there.
  >
  > • Upcoming events from all your calendars, grouped by day: Outlook (work, school or Outlook.com), Google Calendar, iCloud, or any calendar with an ICS link
  > • Join Teams, Zoom, Google Meet and Webex calls with one keypress
  > • "Join next meeting" command for the call that's on now or about to start
  > • Your current or next meeting shown right in the search results and in the Command Palette Dock
  > • Times, places, organizers and meeting notes in a details pane
  > • Filter by calendar; a meeting on two calendars appears once
  > • Works offline with the last downloaded copy; refreshes every 5 minutes
  >
  > No sign-in and no account permissions: paste your calendars' private ICS links in the extension settings. Your links stay on your PC, and calendars are downloaded directly from your calendar provider. There is no telemetry.
  >
  > Requires Microsoft PowerToys with Command Palette.
  >
  > Calendar Agenda is an independent project. It isn't affiliated with Microsoft, Google or Apple.
- *What's new in this version*: First release.
- *Product features* (one per line):
  - Agenda of upcoming meetings, grouped by day
  - Outlook, Google Calendar, iCloud and other ICS calendars
  - One-keypress join for Teams, Zoom, Google Meet and Webex
  - "Join next meeting" command and Dock band
  - Several calendars merged, with a calendar filter
  - Works offline, refreshes every 5 minutes
- *Screenshots*: `docs/store/screenshot-1-agenda.png`, `screenshot-2-join.png`, `screenshot-3-calendars.png` (1920×1080)
- *Store logos*: `docs/store/box-art-1080.png` or `box-art-2160.png` (1:1 box art), `docs/store/logo-300.png`
- *Search terms*: calendar, agenda, outlook, meetings, command palette, powertoys, teams
- *Copyright*: © 2026 ivanbrillo

**Submission options > Notes for certification**

> This app is an extension for Microsoft PowerToys Command Palette. It has no window of its own.
>
> To test it:
> 1. Install PowerToys (https://aka.ms/installpowertoys) and open Command Palette with Win+Alt+Space.
> 2. Type "Calendar Agenda" and select "Add your calendar links". This opens the extension settings.
> 3. Paste this demo calendar link (made-up meetings that repeat every day) and save:
>    https://raw.githubusercontent.com/ivanbrillo/CalendarAgendaForCmdPal/main/docs/demo-calendar.ics
> 4. Type "Calendar Agenda" again and press Enter to see the agenda. "Join next meeting" opens the next demo meeting link.
>
> Restricted capability runFullTrust: Command Palette extensions are out-of-process COM servers (a packaged desktop app), which is how the PowerToys extension model works. Template: https://github.com/microsoft/PowerToys/tree/main/src/modules/cmdpal/ExtensionTemplate

## 2. WinGet

WinGet lets people install from the command line, and it's how Command Palette's built-in extension search
finds extensions (it searches WinGet for the `windows-commandpalette-extension` tag).

WinGet installs the MSIX directly, so the package must be **signed with a certificate Windows trusts**.
The unsigned GitHub build won't install. Two ways to get one:

- **Re-use the Store-signed package** once the Store listing is live. The Store signs the package with a
  Microsoft certificate.
- **Sign it yourself** with a code-signing certificate, e.g. [Azure Artifact Signing](https://learn.microsoft.com/azure/trusted-signing/)
  (about US$10 a month; individual developers in the US and Canada can use it). Put the .pfx in the
  `SIGNING_PFX_BASE64` and `SIGNING_PFX_PASSWORD` secrets and the Release workflow signs every package.

Then submit the manifest with [wingetcreate](https://github.com/microsoft/winget-create):

```powershell
winget install Microsoft.WingetCreate
wingetcreate new https://github.com/ivanbrillo/CalendarAgendaForCmdPal/releases/download/v1.0.0/CalendarAgenda_1.0.0.0_x64.msix `
                 https://github.com/ivanbrillo/CalendarAgendaForCmdPal/releases/download/v1.0.0/CalendarAgenda_1.0.0.0_arm64.msix
```

Use `ivanbrillo.CalendarAgenda` as the package identifier, and add these to the locale manifest before submitting:

```yaml
Tags:
- windows-commandpalette-extension
- calendar
- outlook
- powertoys
```
