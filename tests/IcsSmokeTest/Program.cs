// Smoke test for the extension's ICS parsing.
//   dotnet run                      -> checks sample.ics against expected results
//   dotnet run -- <file-or-url>     -> prints the next 7 days from a real calendar (no assertions)
using CalendarAgenda.Calendar;

var failures = new List<string>();
void Check(bool condition, string message)
{
    Console.WriteLine((condition ? "  PASS  " : "  FAIL  ") + message);
    if (!condition)
    {
        failures.Add(message);
    }
}

if (args.Length > 0)
{
    var source = args[0];
    var text = source.StartsWith("http", StringComparison.OrdinalIgnoreCase) || source.StartsWith("webcal", StringComparison.OrdinalIgnoreCase)
        ? await new HttpClient().GetStringAsync(source.Replace("webcal://", "https://", StringComparison.OrdinalIgnoreCase))
        : File.ReadAllText(source);
    var from = new DateTimeOffset(DateTime.Today.AddDays(-1));
    var sw = System.Diagnostics.Stopwatch.StartNew();
    var days = args.Length > 1 && int.TryParse(args[1], out var d) ? d : 7;
    var real = IcsParser.Expand(text, from, from.AddDays(days + 1));
    Console.WriteLine($"Parsed {text.Length:N0} chars into {real.Count} occurrences (next {days} days) in {sw.ElapsedMilliseconds} ms");

    // Summary only: no titles or details are printed.
    Console.WriteLine($"  calendar name (X-WR-CALNAME): {(CalendarLinks.IsMeaningfulName(IcsParser.ReadCalendarName(text)) ? "custom" : "generic/none")}");
    Console.WriteLine($"  timed: {real.Count(e => !e.IsAllDay)}, all-day: {real.Count(e => e.IsAllDay)}, canceled: {real.Count(e => e.IsCanceled)}, with join link: {real.Count(e => e.JoinUrl is not null)}");
    Console.WriteLine($"  per day: {string.Join(", ", real.GroupBy(e => e.Start.LocalDateTime.Date).Select(g => $"{g.Key:ddd dd} {g.Count()}"))}");
    var timed = real.Where(e => !e.IsAllDay).ToList();
    if (timed.Count > 0)
    {
        Console.WriteLine($"  earliest start {timed.Min(e => e.Start.LocalDateTime.TimeOfDay):hh\\:mm}, latest start {timed.Max(e => e.Start.LocalDateTime.TimeOfDay):hh\\:mm} (local time)");
        Console.WriteLine($"  durations: {string.Join(", ", timed.GroupBy(e => EventText.Duration(e.End - e.Start)).OrderByDescending(g => g.Count()).Select(g => $"{g.Key} x{g.Count()}"))}");
        Console.WriteLine($"  start minutes past the hour: {string.Join(", ", timed.GroupBy(e => e.Start.Minute).OrderBy(g => g.Key).Select(g => $":{g.Key:00} x{g.Count()}"))}");
    }

    Console.WriteLine($"  duplicate (uid,start) pairs: {real.Count - real.Select(e => (e.Uid, e.Start)).Distinct().Count()}");
    return 0;
}

Console.WriteLine($"Local time zone: {TimeZoneInfo.Local.Id}");
var eastern = TimeZoneInfo.FindSystemTimeZoneById("Eastern Standard Time");
string Est(DateTimeOffset t) => TimeZoneInfo.ConvertTime(t, eastern).ToString("yyyy-MM-dd HH:mm");

var ics = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "sample.ics"));
var windowStart = new DateTimeOffset(2026, 11, 30, 0, 0, 0, TimeSpan.FromHours(-5));
var events = IcsParser.Expand(ics, windowStart, windowStart.AddDays(11));

Console.WriteLine("\nOccurrences (shown in Eastern time):");
foreach (var e in events)
{
    Console.WriteLine($"  {Est(e.Start)} -> {Est(e.End)}  allDay={e.IsAllDay,-5} canceled={e.IsCanceled,-5} free={e.IsFree,-5} {e.Title}  join={e.JoinUrl ?? "-"}");
}

Console.WriteLine("\nChecks:");
var lab = events.Where(e => e.Uid.EndsWith("LAB0001", StringComparison.Ordinal)).ToList();
Check(lab.Any(e => Est(e.Start) == "2026-12-01 10:00"), "weekly event on Tue 1 Dec 10:00");
Check(!lab.Any(e => Est(e.Start).StartsWith("2026-12-03", StringComparison.Ordinal)), "EXDATE removes Thu 3 Dec");
Check(lab.Any(e => Est(e.Start) == "2026-12-08 14:00" && e.Title.Contains("déplacée", StringComparison.Ordinal)), "moved instance on Tue 8 Dec at 14:00");
Check(!lab.Any(e => Est(e.Start) == "2026-12-08 10:00"), "original 8 Dec 10:00 slot is gone");
Check(lab.Any(e => Est(e.Start) == "2026-12-10 10:00"), "weekly event on Thu 10 Dec 10:00");
Check(lab.All(e => e.End - e.Start == TimeSpan.FromHours(1)), "weekly occurrences last 1 h");

var sync = events.SingleOrDefault(e => e.Title == "Project sync");
Check(sync is not null && Est(sync.Start) == "2026-12-02 13:30" && Est(sync.End) == "2026-12-02 14:00", "Teams meeting at 13:30-14:00");
Check(sync?.JoinUrl?.StartsWith("https://teams.microsoft.com/l/meetup-join/", StringComparison.Ordinal) == true, "Teams join link found");

var holiday = events.SingleOrDefault(e => e.Title == "Holiday");
Check(holiday is { IsAllDay: true, IsFree: true } && holiday.Start.ToString("yyyy-MM-dd") == "2026-12-04" && holiday.End - holiday.Start == TimeSpan.FromDays(1), "all-day holiday on 4 Dec, free");

var zoom = events.SingleOrDefault(e => e.Uid.EndsWith("ZOOM001", StringComparison.Ordinal));
Check(zoom is { IsCanceled: true, Title: "Zoom call" }, "'Canceled:' prefix detected and stripped");
Check(zoom?.JoinUrl == "https://contoso.zoom.us/j/123456789?pwd=abc", "Zoom link found in location");

var google = events.SingleOrDefault(e => e.Title == "Group meeting (Google)");
Check(google?.JoinUrl == "https://meet.google.com/abc-defg-hij", "Google Meet link read from X-GOOGLE-CONFERENCE");

var conf = events.SingleOrDefault(e => e.Title == "Conference");
Check(conf is not null && EventText.Range(conf) == "All day · until Fri 11 Dec", "multi-day all-day range text");
Check(!events.Any(e => e.Title == "Old event"), "events outside the window are excluded");
Check(events.SequenceEqual(events.OrderBy(e => e.Start)), "sorted by start time");

Console.WriteLine("\nMeeting link detection:");
Check(MeetingLinks.Find("Learn more<https://aka.ms/JoinTeamsMeeting>") is null, "help links are not join links");
Check(MeetingLinks.Find("x https://teams.microsoft.com/meetingOptions/?a=b y") is null, "Teams meeting options link ignored");
Check(MeetingLinks.Find("Join: https://meet.google.com/abc-defg-hij.") == "https://meet.google.com/abc-defg-hij", "Google Meet link, trailing period trimmed");
Check(MeetingLinks.Find("https://teams.microsoft.com/meet/2345?p=xyz") is not null, "new-style Teams /meet/ link");

Console.WriteLine("\nText formatting:");
var now = new DateTimeOffset(2026, 12, 1, 9, 35, 0, TimeSpan.Zero);
Check(EventText.Relative(now.AddMinutes(25), now) == "in 25 min", "relative: in 25 min");
Check(EventText.Relative(now.AddMinutes(24).AddSeconds(10), now) == "in 25 min", "relative rounds up partial minutes");
Check(EventText.Relative(now.AddMinutes(70), now) == "in 1 h 10 min", "relative: in 1 h 10 min");
Check(EventText.Relative(now.AddMinutes(-5), now) == "now", "relative: now");
var cleaned = EventText.CleanDescription(sync?.Description);
Check(!cleaned.Contains("_____", StringComparison.Ordinal) && cleaned.Contains("Agenda: review figures", StringComparison.Ordinal), "description separators removed");

Console.WriteLine("\nCalendar links setting:");
var (links, problems) = CalendarLinks.Parse(
    "Work | https://outlook.office365.com/owa/calendar/1a2b3c4d5e6f7a8b9c0d@contoso.com/abc/calendar.ics\r\n"
    + "\n"
    + "# a comment line\n"
    + "https://outlook.office365.com/owa/calendar/ffeeddccbbaa99887766@contoso.com/def/calendar.ics\n"
    + "webcal://p52-caldav.icloud.com/published/2/MTIzNDU2\n"
    + "this is not a link\n"
    + "Personal: https://outlook.live.com/owa/calendar/00000000-0000-0000-0000-000000000000/abc/cid-1234/calendar.ics\n"
    + "https://calendar.google.com/calendar/ical/alex.doe%40gmail.com/private-abc/basic.ics\n"
    + "Work again | https://outlook.office365.com/owa/calendar/1a2b3c4d5e6f7a8b9c0d@contoso.com/abc/calendar.ics\n");
Check(links.Count == 5, $"5 distinct links found (got {links.Count})");
Check(links.Select(l => l.Label).SequenceEqual(["Work", "contoso.com", "iCloud", "Personal", "alex.doe@gmail.com"]), "labels: " + string.Join(" / ", links.Select(l => l.Label)));
Check(links[0].HasExplicitLabel && !links[1].HasExplicitLabel, "explicit vs guessed names");
Check(links[2].Url.Scheme == "https", "webcal:// turned into https://");
Check(problems.Count == 1 && problems[0].Contains("Line 6", StringComparison.Ordinal), "a line without a link is reported");
Check(links.Select(l => l.Id).Distinct().Count() == links.Count && links[0].Id == CalendarLinks.IdFor(links[0].Url), "ids are unique and stable");
Check(CalendarLinks.Parse("https://outlook.office365.com/owa/calendar/x@contoso.com/y/calendar.ics").Links.Single().Label == "x@contoso.com", "short local part kept as an address");
Check(CalendarLinks.Parse("https://calendar.google.com/calendar/ical/sam.lee%40fabrikam.org/private-0123abcd/basic.ics").Links.Single().Label == "sam.lee@fabrikam.org", "Google Workspace link named after the address");
var crOnly = CalendarLinks.Parse("Work | https://example.org/a.ics\rHome | https://example.org/b.ics").Links;
Check(crOnly.Select(l => l.Label).SequenceEqual(["Work", "Home"]), "lines separated by a lone \\r (Command Palette's text box) keep their names");
Check(CalendarLinks.Parse(null).Links.Count == 0 && CalendarLinks.Parse("  \n ").Problems.Count == 0, "empty setting is fine");
Check(!CalendarLinks.IsMeaningfulName("Calendar") && !CalendarLinks.IsMeaningfulName("Calendrier") && CalendarLinks.IsMeaningfulName("Courses"), "generic calendar names ignored");
Check(IcsParser.ReadCalendarName(ics) == "Calendar", "reads X-WR-CALNAME");
var day = new DateOnly(2026, 12, 3);
Check(CalendarLinks.WebDayView(links[0].Url, day) is { Name: "Outlook", Url: "https://outlook.office.com/calendar/view/day/2026/12/3" }, "work Outlook link opens Outlook on the web");
Check(CalendarLinks.WebDayView(links[3].Url, day)?.Url == "https://outlook.live.com/calendar/0/view/day/2026/12/3", "Outlook.com link opens Outlook.com");
Check(CalendarLinks.WebDayView(links[4].Url, day) is { Name: "Google Calendar", Url: "https://calendar.google.com/calendar/r/day/2026/12/3" }, "Google link opens Google Calendar");
Check(CalendarLinks.WebDayView(links[2].Url, day)?.Name == "iCloud Calendar", "iCloud link opens iCloud");
Check(CalendarLinks.WebDayView(new Uri("https://example.org/team.ics"), day) is null, "unknown host: no web calendar");

Console.WriteLine("\nMerging calendars:");
var shared = events.Single(e => e.Title == "Project sync");
var personal = new List<AgendaEvent>
{
    shared with { Description = null },
    new() { Uid = "p1", Title = "Dentist", Start = shared.Start.AddHours(-3), End = shared.Start.AddHours(-2) },
};
var mergedEvents = CalendarMerger.Merge([("w", "Work", events), ("p", "Personal", personal)]);
var mergedSync = mergedEvents.Where(e => e.Title == "Project sync").ToList();
Check(mergedSync.Count == 1, "a meeting on both accounts is listed once");
Check(mergedSync[0].Calendar == "Work + Personal" && mergedSync[0].CalendarIds.SequenceEqual(["w", "p"]), "...tagged with both calendars");
Check(mergedSync[0].Description is not null && mergedSync[0].JoinUrl is not null, "...keeping the description and join link");
Check(mergedEvents.Single(e => e.Title == "Dentist").Calendar == "Personal", "other events keep their own calendar");
Check(mergedEvents.Count == events.Count + 1, "nothing lost or duplicated");
Check(mergedEvents.SequenceEqual(mergedEvents.OrderBy(e => e.Start)), "merged agenda sorted by start");

Console.WriteLine(failures.Count == 0 ? "\nAll checks passed." : $"\n{failures.Count} check(s) failed.");
return failures.Count == 0 ? 0 : 1;
