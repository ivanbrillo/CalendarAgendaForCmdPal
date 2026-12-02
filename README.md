<p align="center">
  <img src="docs/hero.png" alt="Calendar Agenda for Command Palette" width="900">
</p>

# Calendar Agenda for Command Palette

Your upcoming meetings in [PowerToys Command Palette](https://learn.microsoft.com/windows/powertoys/command-palette/overview), from all your calendars at once: Outlook (work, school or Outlook.com), Google Calendar, iCloud, or any calendar that has an ICS link. Press <kbd>Win</kbd>+<kbd>Alt</kbd>+<kbd>Space</kbd>, type `agenda`, and see what's on now and next. You can join the Teams, Zoom or Meet call with one keypress.

No sign-in and no account permissions. It reads the calendar links you paste in, the same links calendar apps use to subscribe to a calendar.

## Features

- **Agenda by day**: today, tomorrow and the rest of the week, with times, places and organizers.
- **Join in one keypress**: Teams, Zoom, Google Meet, Webex, GoTo, Whereby and Chime links are found in the invite. <kbd>Enter</kbd> joins and <kbd>Ctrl</kbd>+<kbd>Enter</kbd> copies the link.
- **"Join next meeting"** command: opens the call that's on now, or the next one within the hour. Bind it to a hotkey in Command Palette.
- **Now and next as you type**: the result for `agenda` shows your current or next meeting, as does the Command Palette Dock band.
- **Several calendars together**: work and personal accounts side by side, each with its own colour. A meeting that's on two calendars is listed once, and you can filter to a single calendar.
- **Event details**: date, location, organizer, join link and description. You can open the event in Outlook, Google Calendar or iCloud on the web.
- **Works offline**: the last copy of each calendar is kept and refreshed every 5 minutes.
- Recurring events, exceptions, time zones and all-day and multi-day events all handled. Canceled meetings are hidden unless you want them.

| Agenda | Actions |
| --- | --- |
| ![Agenda grouped by day, with details of the current meeting](docs/screenshots/agenda.png) | ![Actions: join meeting, copy join link, copy details](docs/screenshots/actions.png) |
| **Calendars** | **Search** |
| ![Filter by calendar; a meeting on two calendars listed once](docs/screenshots/calendars.png) | ![The current meeting shown in the search results](docs/screenshots/search.png) |

*Screenshots use made-up demo calendars.*

## Install

Calendar Agenda needs [PowerToys](https://learn.microsoft.com/windows/powertoys/install) with Command Palette (Windows 10 2004 or later, or Windows 11).

- **Microsoft Store**: coming soon. Command Palette picks the extension up automatically once it's installed.
- **WinGet**: coming soon. It will also show up in Command Palette's built-in extension search.
- **From source**: see [Build from source](#build-from-source).

## Set up your calendars

Open Command Palette, type `Calendar Agenda`, and choose **Add your calendar links**. You can also go to Command Palette settings > Extensions > Calendar Agenda. Paste one link per line, with an optional name in front:

```text
Work | https://outlook.office365.com/owa/calendar/…/calendar.ics
Personal | https://calendar.google.com/calendar/ical/…/basic.ics
```

Where to find each link:

| Calendar | Where to get the link |
| --- | --- |
| **Outlook** (work or school) | [Outlook on the web](https://outlook.office.com/mail/options/calendar/SharedCalendars) > Settings > Calendar > Shared calendars > **Publish a calendar**. Choose the calendar and **Can view all details**, select **Publish**, then copy the **ICS** link. |
| **Outlook.com** | [outlook.live.com](https://outlook.live.com/calendar/0/options/calendar/SharedCalendars) > Settings > Calendar > Shared calendars > Publish a calendar. Same steps as above. |
| **Google Calendar** (including Google Workspace) | [Google Calendar settings](https://calendar.google.com/calendar/r/settings) > pick the calendar under *Settings for my calendars* > **Integrate calendar** > copy **Secret address in iCal format**. |
| **iCloud** | Calendar app > share the calendar > turn on **Public Calendar** > copy the link (`webcal://` links work too). |
| **Anything else** | Any `https://` or `webcal://` link to an `.ics` file. |

To try the extension before adding your own calendars, paste this demo calendar. It holds made-up meetings that repeat every day:
`https://raw.githubusercontent.com/ivanbrillo/CalendarAgendaForCmdPal/main/docs/demo-calendar.ics`

If you have several accounts, add one link for each. Some organizations turn off calendar publishing. In that case, ask IT whether ICS publishing can be enabled for your account.

Settings:

- **How far ahead to show**: today only, 3, 7 (default), 14 or 30 days.
- **Show all-day events**: holidays, out-of-office and multi-day events. On by default.
- **Show canceled meetings**: off by default. When on, canceled meetings are marked as such.

## Privacy

- Your calendar links are stored only on your PC, in the extension's app data folder.
- The extension downloads your calendars directly from the provider (Microsoft, Google, Apple…) over HTTPS. Nothing is sent anywhere else, and there is no telemetry.
- **Treat calendar links like passwords**: anyone who has one can read that calendar. If a link leaks, reset it in your calendar's sharing settings.

See [PRIVACY.md](PRIVACY.md).

## Build from source

Requirements: Windows with [PowerToys](https://learn.microsoft.com/windows/powertoys/install), the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0), and [Developer Mode](https://learn.microsoft.com/windows/apps/get-started/enable-your-device-for-development) turned on. Visual Studio isn't needed.

```powershell
git clone https://github.com/ivanbrillo/CalendarAgendaForCmdPal
cd CalendarAgendaForCmdPal
.\install.ps1          # builds, registers the extension, restarts Command Palette
```

Run `install.ps1` again after changing the code; your settings are kept.

Other scripts:

```powershell
dotnet run --project tests/IcsSmokeTest            # parser, links and merging checks
.\build-msix.ps1                                   # MSIX packages (x64, arm64) + .msixbundle in .\artifacts
python tools/make_demo_calendars.py demo           # made-up calendars for testing and screenshots
```

### Project layout

```text
CalendarAgenda/
  Calendar/   ICS parsing (Ical.Net), meeting-link detection, merging, text formatting
  Helpers/    downloads and caching, settings, icons
  Pages/      the agenda page and calendar filter
  Commands/   refresh and "join next meeting"
tests/IcsSmokeTest/   console checks for the Calendar/ code
tools/                icon, demo calendar and screenshot generators
```

## Releasing

Pushing a tag such as `v1.0.0` runs the **Release** workflow. It builds x64 and arm64 MSIX packages and a `.msixbundle`, then attaches them to a GitHub release. The packages are unsigned unless the `SIGNING_PFX_BASE64` and `SIGNING_PFX_PASSWORD` secrets are set. Unsigned packages are fine for the Microsoft Store, which signs them itself. To build for the Store listing, set the repository variables `STORE_IDENTITY_NAME`, `STORE_PUBLISHER` and `STORE_PUBLISHER_DISPLAY_NAME` to the values Partner Center shows under *Product identity*. [docs/PUBLISHING.md](docs/PUBLISHING.md) has the full Store and WinGet steps.

## Credits

Calendar Agenda is an independent project. It isn't affiliated with or endorsed by Microsoft, Google or Apple. Built with the [Command Palette extension toolkit](https://github.com/microsoft/PowerToys) (MIT), [Ical.Net](https://github.com/ical-org/ical.net) (MIT) and [Shmuelie.WinRTServer](https://github.com/shmuelie/Shmuelie.WinRTServer) (MIT).

## License

[MIT](LICENSE)
