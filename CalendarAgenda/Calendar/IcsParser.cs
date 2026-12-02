using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ical.Net;
using Ical.Net.CalendarComponents;
using Ical.Net.DataTypes;
using IcalCalendar = Ical.Net.Calendar;

namespace CalendarAgenda.Calendar;

/// <summary>Turns an ICS file into the concrete event occurrences inside a time window.</summary>
public static class IcsParser
{
    private static readonly string[] CanceledPrefixes =
    [
        "Canceled:", "Cancelled:", "Annulé :", "Annulé:", "Annullato:", "Abgesagt:", "Cancelado:",
    ];

    public static List<AgendaEvent> Expand(string icsText, DateTimeOffset from, DateTimeOffset to)
    {
        var calendar = IcalCalendar.Load(icsText)
            ?? throw new InvalidDataException("The calendar file could not be read.");

        // Start a day early so events already in progress at the window start are included.
        var occurrences = calendar
            .GetOccurrences(new CalDateTime(from.UtcDateTime.AddDays(-1), "UTC"))
            .TakeWhileBefore(new CalDateTime(to.UtcDateTime, "UTC"));

        var results = new List<AgendaEvent>();
        var seen = new HashSet<(string Uid, DateTimeOffset Start)>();

        foreach (var occurrence in occurrences)
        {
            if (occurrence.Source is not CalendarEvent ev)
            {
                continue;
            }

            var period = occurrence.Period;
            var startTime = period.StartTime;
            var endTime = period.EffectiveEndTime
                ?? (period.EffectiveDuration is { } duration ? startTime.Add(duration) : null);
            var isAllDay = ev.IsAllDay || !startTime.HasTime;

            DateTimeOffset start;
            DateTimeOffset end;
            if (isAllDay)
            {
                var startDate = startTime.Date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);
                var endDate = endTime is not null
                    ? endTime.Date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified)
                    : startDate.AddDays(1);
                if (endDate <= startDate)
                {
                    endDate = startDate.AddDays(1);
                }

                start = new DateTimeOffset(startDate, TimeZoneInfo.Local.GetUtcOffset(startDate));
                end = new DateTimeOffset(endDate, TimeZoneInfo.Local.GetUtcOffset(endDate));
            }
            else
            {
                start = ToLocal(startTime);
                end = endTime is not null ? ToLocal(endTime) : start;
            }

            if (end <= from)
            {
                continue;
            }

            if (end < start)
            {
                end = start;
            }

            var summary = (ev.Summary ?? string.Empty).Trim();
            var canceledPrefix = CanceledPrefixes.FirstOrDefault(p => summary.StartsWith(p, StringComparison.OrdinalIgnoreCase));
            var isCanceled = canceledPrefix is not null
                || string.Equals(ev.Status, "CANCELLED", StringComparison.OrdinalIgnoreCase);
            if (canceledPrefix is not null)
            {
                summary = summary[canceledPrefix.Length..].Trim();
            }

            if (summary.Length == 0)
            {
                summary = "(No title)";
            }

            var uid = string.IsNullOrEmpty(ev.Uid) ? summary : ev.Uid;
            if (!seen.Add((uid, start)))
            {
                continue;
            }

            var busyStatus = GetProperty(ev, "X-MICROSOFT-CDO-BUSYSTATUS");
            var isFree = string.Equals(busyStatus, "FREE", StringComparison.OrdinalIgnoreCase)
                || string.Equals(GetProperty(ev, "TRANSP"), "TRANSPARENT", StringComparison.OrdinalIgnoreCase);

            var location = NullIfBlank(ev.Location);
            var description = NullIfBlank(ev.Description);

            results.Add(new AgendaEvent
            {
                Uid = uid,
                Title = summary,
                Start = start,
                End = end,
                IsAllDay = isAllDay,
                IsCanceled = isCanceled,
                IsFree = isFree,
                Location = location,
                Description = description,
                Organizer = NullIfBlank(ev.Organizer?.CommonName),
                JoinUrl = MeetingLinks.Find(
                    GetProperty(ev, "X-MICROSOFT-SKYPETEAMSMEETINGURL"),
                    GetProperty(ev, "X-MICROSOFT-ONLINEMEETINGCONFLINK"),
                    GetProperty(ev, "X-GOOGLE-CONFERENCE"),
                    location,
                    ev.Url?.ToString(),
                    description),
            });
        }

        results.Sort(CalendarMerger.Compare);
        return results;
    }

    /// <summary>The calendar's own name (X-WR-CALNAME), without parsing the whole file.</summary>
    public static string? ReadCalendarName(string icsText)
    {
        const string Key = "X-WR-CALNAME";
        var start = icsText.IndexOf("\n" + Key, StringComparison.OrdinalIgnoreCase);
        if (start < 0)
        {
            return null;
        }

        var colon = icsText.IndexOf(':', start);
        if (colon < 0)
        {
            return null;
        }

        var end = icsText.IndexOfAny(['\r', '\n'], colon);
        var value = (end < 0 ? icsText[(colon + 1)..] : icsText[(colon + 1)..end])
            .Replace("\\,", ",", StringComparison.Ordinal)
            .Replace("\\;", ";", StringComparison.Ordinal)
            .Trim();
        return value.Length == 0 ? null : value;
    }

    private static DateTimeOffset ToLocal(CalDateTime value)
    {
        if (value.TzId is null)
        {
            // Floating time (no time zone): it means the same wall-clock time everywhere.
            return new DateTimeOffset(DateTime.SpecifyKind(value.Value, DateTimeKind.Local));
        }

        var utc = DateTime.SpecifyKind(value.AsUtc, DateTimeKind.Utc);
        return new DateTimeOffset(utc).ToLocalTime();
    }

    private static string? GetProperty(CalendarEvent ev, string name)
    {
        foreach (var property in ev.Properties)
        {
            if (string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase))
            {
                return NullIfBlank(property.Value?.ToString());
            }
        }

        return null;
    }

    private static string? NullIfBlank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
