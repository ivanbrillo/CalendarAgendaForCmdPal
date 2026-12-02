"""Writes two made-up calendars (work.ics, personal.ics) for screenshots and manual testing.

Event times are relative to now, so the agenda always has a meeting going on and one coming up.
Serve them locally and add the links in the extension settings:

    python tools/make_demo_calendars.py demo
    python -m http.server 8765 --bind 127.0.0.1 --directory demo

    Work | http://127.0.0.1:8765/work.ics
    Personal | http://127.0.0.1:8765/personal.ics
"""

import sys
from datetime import date, datetime, timedelta, timezone
from pathlib import Path

TEAMS = "https://teams.microsoft.com/l/meetup-join/19%3ameeting_{0}%40thread.v2/0"
ZOOM = "https://contoso.zoom.us/j/8{0}"
MEET = "https://meet.google.com/{0}"


def stamp(moment: datetime) -> str:
    return moment.astimezone(timezone.utc).strftime("%Y%m%dT%H%M%SZ")


def escape(text: str) -> str:
    return text.replace("\\", "\\\\").replace(";", "\\;").replace(",", "\\,").replace("\n", "\\n")


class Calendar:
    def __init__(self, name: str, prodid: str):
        self.lines = ["BEGIN:VCALENDAR", "VERSION:2.0", f"PRODID:{prodid}", "METHOD:PUBLISH", f"X-WR-CALNAME:{name}"]

    def event(self, uid, title, start=None, minutes=60, *, day=None, days=1, location=None,
              description=None, organizer=None, join=None, free=False, rrule=None, google=False):
        lines = ["BEGIN:VEVENT", f"UID:{uid}", f"DTSTAMP:{stamp(datetime.now())}", f"SUMMARY:{escape(title)}"]
        if day is not None:
            lines += [f"DTSTART;VALUE=DATE:{day:%Y%m%d}", f"DTEND;VALUE=DATE:{day + timedelta(days=days):%Y%m%d}"]
        else:
            lines += [f"DTSTART:{stamp(start)}", f"DTEND:{stamp(start + timedelta(minutes=minutes))}"]
        if rrule:
            lines.append(f"RRULE:{rrule}")
        if location:
            lines.append(f"LOCATION:{escape(location)}")
        if description:
            lines.append(f"DESCRIPTION:{escape(description)}")
        if organizer:
            lines.append(f"ORGANIZER;CN={escape(organizer)}:mailto:{organizer.split()[0].lower()}@contoso.com")
        if join and google:
            lines.append(f"X-GOOGLE-CONFERENCE:{join}")
        elif join:
            lines.append(f"X-MICROSOFT-SKYPETEAMSMEETINGURL:{join}" if "teams" in join else f"URL:{join}")
        lines.append("TRANSP:TRANSPARENT" if free else "TRANSP:OPAQUE")
        lines.append("END:VEVENT")
        self.lines += lines

    def save(self, path: Path):
        path.write_text("\r\n".join(self.lines + ["END:VCALENDAR", ""]), encoding="utf-8")


def main() -> None:
    out = Path(sys.argv[1] if len(sys.argv) > 1 else "demo")
    out.mkdir(parents=True, exist_ok=True)

    now = datetime.now().astimezone()
    base = now.replace(minute=now.minute - now.minute % 15, second=0, microsecond=0)
    today = now.date()

    def at(offset_days: int, hour: int, minute: int = 0) -> datetime:
        d = today + timedelta(days=offset_days)
        return datetime(d.year, d.month, d.day, hour, minute).astimezone()

    work = Calendar("Work", "-//Microsoft Corporation//Outlook 16.0 MIMEDIR//EN")
    personal = Calendar("Personal", "-//Google Inc//Google Calendar 70.9054//EN")

    # Today: one meeting going on, two coming up.
    work.event("demo-sync", "Weekly sync: Platform team", base - timedelta(minutes=15), 45,
               location="Microsoft Teams Meeting", organizer="Maria Rossi", join=TEAMS.format("sync"),
               description="Agenda:\n1. Release status\n2. On-call handover\n3. Q1 roadmap check-in")
    personal.event("demo-call", "Call with Mum", base + timedelta(minutes=45), 30,
                   join=MEET.format("kpa-zrxw-tum"), google=True)
    work.event("demo-tokyo", "Sync with Tokyo office", base + timedelta(minutes=105), 30,
               location="Zoom", organizer="Kenji Sato", join=ZOOM.format("1234567890"),
               description="Monthly check-in on the APAC launch.")

    # Tomorrow.
    work.event("demo-standup", "Daily stand-up", at(1, 9, 0), 15, location="Microsoft Teams Meeting",
               organizer="Jordan Lee", join=TEAMS.format("standup"), rrule="FREQ=DAILY;COUNT=4")
    work.event("demo-design", "Design review: onboarding flow", at(1, 10, 30), 60, location="Microsoft Teams Meeting",
               organizer="Priya Shah", join=TEAMS.format("design"),
               description="Walkthrough of the new sign-up screens. Figma link in the chat.")
    personal.event("demo-birthday", "Alex's birthday", day=today + timedelta(days=1), free=True)
    personal.event("demo-lunch", "Lunch with Sam", at(1, 12, 30), 60, location="Café Lumen, 12 Harbour St")
    work.event("demo-planning", "Quarterly planning", at(1, 14, 0), 90, location="Room 4.12 – Atlas",
               organizer="Maria Rossi", description="Bring your team's top three priorities.")
    work.event("demo-1on1", "1:1 with Jordan", at(1, 16, 0), 30, organizer="Jordan Lee", join=ZOOM.format("5550001"))
    personal.event("demo-yoga", "Yoga class", at(1, 18, 30), 60, location="Studio Nine")

    # The day after.
    work.event("demo-customer", "Customer demo – Fabrikam", at(2, 11, 0), 60, location="Microsoft Teams Meeting",
               organizer="Priya Shah", join=TEAMS.format("demo"))
    personal.event("demo-dentist", "Dentist", at(2, 15, 0), 45, location="Smile Dental, 88 Park Ave")
    work.event("demo-vendor", "Canceled: Vendor check-in", at(2, 16, 0), 30)

    # Later in the week: a multi-day event and one meeting that is on both calendars.
    work.event("demo-offsite", "Team offsite", day=today + timedelta(days=3), days=2, location="Lakeside Lodge")
    for calendar in (work, personal):
        calendar.event("demo-party", "Holiday party", at(3, 18, 0), 180, location="Rooftop terrace")
    personal.event("demo-dinner", "Dinner at Nonna's", at(4, 19, 0), 120)

    work.save(out / "work.ics")
    personal.save(out / "personal.ics")
    print(f"Wrote {out / 'work.ics'} and {out / 'personal.ics'}")


if __name__ == "__main__":
    main()
