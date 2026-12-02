using System;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace CalendarAgenda.Calendar;

/// <summary>Formatting helpers for times, day headers and event details.</summary>
public static partial class EventText
{
    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-US");

    [GeneratedRegex(@"^\s*[_\-=*~]{5,}\s*$")]
    private static partial Regex SeparatorLine();

    [GeneratedRegex(@"\n{3,}")]
    private static partial Regex ManyNewlines();

    /// <summary>Clock time using the user's 12/24-hour preference.</summary>
    public static string Time(DateTimeOffset value) =>
        value.ToString(CultureInfo.CurrentCulture.DateTimeFormat.ShortTimePattern, English);

    public static string DayHeader(DateOnly day, DateOnly today)
    {
        if (day == today)
        {
            return "Today · " + day.ToString("ddd d MMM", English);
        }

        if (day == today.AddDays(1))
        {
            return "Tomorrow · " + day.ToString("ddd d MMM", English);
        }

        return day.ToString("dddd d MMMM", English);
    }

    /// <summary>"14:00 – 15:00", "All day", or a multi-day range.</summary>
    public static string Range(AgendaEvent ev)
    {
        if (ev.IsAllDay)
        {
            var lastDay = DateOnly.FromDateTime(ev.End.LocalDateTime).AddDays(-1);
            var firstDay = DateOnly.FromDateTime(ev.Start.LocalDateTime);
            return lastDay > firstDay
                ? "All day · until " + lastDay.ToString("ddd d MMM", English)
                : "All day";
        }

        var sameDay = ev.Start.LocalDateTime.Date == ev.End.LocalDateTime.Date;
        return sameDay
            ? $"{Time(ev.Start)} – {Time(ev.End)}"
            : $"{Time(ev.Start)} – {ev.End.ToString("ddd", English)} {Time(ev.End)}";
    }

    public static string Duration(TimeSpan span)
    {
        if (span.TotalMinutes < 60)
        {
            return $"{Math.Max(0, (int)Math.Round(span.TotalMinutes))} min";
        }

        var hours = (int)span.TotalHours;
        var minutes = span.Minutes;
        return minutes == 0 ? $"{hours} h" : $"{hours} h {minutes} min";
    }

    /// <summary>"in 25 min", "now", "tomorrow at 09:00", "Thu at 09:00".</summary>
    public static string Relative(DateTimeOffset start, DateTimeOffset now)
    {
        var until = start - now;
        if (until <= TimeSpan.Zero)
        {
            return "now";
        }

        if (until < TimeSpan.FromMinutes(1))
        {
            return "in less than a minute";
        }

        var startDay = start.LocalDateTime.Date;
        var today = now.LocalDateTime.Date;
        if (until < TimeSpan.FromHours(12) || startDay == today)
        {
            return "in " + Duration(TimeSpan.FromMinutes(Math.Ceiling(until.TotalMinutes)));
        }

        if (startDay == today.AddDays(1))
        {
            return "tomorrow at " + Time(start);
        }

        return start.ToString("ddd", English) + " at " + Time(start);
    }

    /// <summary>One line for the top-level command: what's on now or next.</summary>
    public static string NextSummary(AgendaEvent? ev, DateTimeOffset now)
    {
        if (ev is null)
        {
            return "No meetings coming up";
        }

        if (ev.IsOngoing(now))
        {
            return $"Now: {ev.Title} · until {Time(ev.End)}";
        }

        return $"Next: {ev.Title} · {Relative(ev.Start, now)}";
    }

    /// <summary>Tidies a plain-text event description (Outlook, Google...) for display as markdown.</summary>
    public static string CleanDescription(string? description, int maxLength = 1500)
    {
        if (string.IsNullOrWhiteSpace(description))
        {
            return string.Empty;
        }

        var lines = description.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n').Split('\n')
            .Select(l => l.TrimEnd())
            .Where(l => !SeparatorLine().IsMatch(l));
        var text = ManyNewlines().Replace(string.Join('\n', lines), "\n\n").Trim();

        if (text.Length > maxLength)
        {
            text = text[..maxLength].TrimEnd() + " …";
        }

        // Keep single line breaks in markdown.
        return text.Replace("\n", "  \n", StringComparison.Ordinal);
    }

    public static string DetailsMarkdown(AgendaEvent ev, bool showCalendar = false)
    {
        var sb = new StringBuilder();
        var day = ev.Start.ToString("dddd d MMMM", English);
        sb.Append("**").Append(day).Append(" · ").Append(Range(ev)).Append("**");
        if (!ev.IsAllDay)
        {
            sb.Append(" (").Append(Duration(ev.End - ev.Start)).Append(')');
        }

        sb.Append("\n\n");
        if (ev.IsCanceled)
        {
            sb.Append("**Canceled**\n\n");
        }

        if (showCalendar && ev.Calendar is { } calendar)
        {
            sb.Append("📅 ").Append(calendar).Append("\n\n");
        }

        if (ev.Location is { } location)
        {
            sb.Append("📍 ").Append(location).Append("\n\n");
        }

        if (ev.Organizer is { } organizer)
        {
            sb.Append("👤 ").Append(organizer).Append("\n\n");
        }

        if (ev.JoinUrl is { } join)
        {
            sb.Append("[Join online meeting](").Append(join).Append(")\n\n");
        }

        var description = CleanDescription(ev.Description);
        if (description.Length > 0)
        {
            sb.Append("---\n\n").Append(description);
        }

        return sb.ToString();
    }

    public static string PlainText(AgendaEvent ev)
    {
        var sb = new StringBuilder();
        sb.AppendLine(ev.Title);
        sb.Append(ev.Start.ToString("dddd d MMMM yyyy", English)).Append(", ").AppendLine(Range(ev));
        if (ev.Location is { } location)
        {
            sb.Append("Location: ").AppendLine(location);
        }

        if (ev.JoinUrl is { } join)
        {
            sb.Append("Join: ").AppendLine(join);
        }

        return sb.ToString().TrimEnd();
    }
}
