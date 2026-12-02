using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace CalendarAgenda.Calendar;

/// <summary>One calendar link from the settings, with its display name.</summary>
public sealed record CalendarLink(string Id, string Label, Uri Url, bool HasExplicitLabel);

/// <summary>
/// Parses the "calendar links" setting: one link per line, optionally preceded by a name,
/// e.g. "Work | https://outlook.office365.com/owa/calendar/.../calendar.ics".
/// </summary>
public static partial class CalendarLinks
{
    private static readonly string[] GenericCalendarNames =
    [
        "calendar", "calendario", "calendrier", "kalender", "calendário", "agenda", "calendar (this computer only)",
    ];

    [GeneratedRegex(@"(?:https?|webcal)://\S+", RegexOptions.IgnoreCase)]
    private static partial Regex UrlRegex();

    [GeneratedRegex(@"^[0-9a-f\-]{16,}$", RegexOptions.IgnoreCase)]
    private static partial Regex OpaqueId();

    public static (List<CalendarLink> Links, List<string> Problems) Parse(string? text)
    {
        var links = new List<CalendarLink>();
        var problems = new List<string>();
        if (string.IsNullOrWhiteSpace(text))
        {
            return (links, problems);
        }

        var seenUrls = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var lineNumber = 0;
        // Command Palette's multi-line text box separates lines with a lone \r.
        foreach (var rawLine in text.ReplaceLineEndings("\n").Split('\n'))
        {
            lineNumber++;
            var line = rawLine.Trim();
            if (line.Length == 0 || line.StartsWith('#'))
            {
                continue;
            }

            var matches = UrlRegex().Matches(line);
            if (matches.Count == 0)
            {
                problems.Add($"Line {lineNumber} has no link in it: \"{Shorten(line, 40)}\"");
                continue;
            }

            // A name only makes sense when the line holds a single link.
            var label = matches.Count == 1
                ? line[..matches[0].Index].Trim().TrimEnd('|', ':', '=', '-', '–', '—', '>').Trim()
                : string.Empty;

            foreach (Match match in matches)
            {
                var url = Normalize(match.Value);
                if (url is null)
                {
                    problems.Add($"Line {lineNumber}: \"{Shorten(match.Value, 40)}\" isn't a valid link");
                    continue;
                }

                if (!seenUrls.Add(url.AbsoluteUri))
                {
                    continue;
                }

                var hasLabel = label.Length > 0;
                links.Add(new CalendarLink(IdFor(url), hasLabel ? label : DefaultLabel(url), url, hasLabel));
            }
        }

        return (links, problems);
    }

    /// <summary>A short, stable id for a link (used for cache files and filters).</summary>
    public static string IdFor(Uri url)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(url.AbsoluteUri));
        return Convert.ToHexString(hash, 0, 6).ToLowerInvariant();
    }

    /// <summary>A readable name guessed from the link: the account's domain or e-mail, or the service.</summary>
    public static string DefaultLabel(Uri url)
    {
        foreach (var segment in url.Segments)
        {
            var decoded = Uri.UnescapeDataString(segment.Trim('/'));
            var at = decoded.IndexOf('@', StringComparison.Ordinal);
            if (at > 0 && at < decoded.Length - 1)
            {
                var local = decoded[..at];
                var domain = decoded[(at + 1)..];

                // Outlook puts an opaque mailbox id before the @; Google puts the real address.
                return OpaqueId().IsMatch(local) ? domain : decoded;
            }
        }

        var host = url.Host.ToLowerInvariant();
        if (host.EndsWith("outlook.live.com", StringComparison.Ordinal))
        {
            return "Outlook.com";
        }

        if (host.EndsWith("icloud.com", StringComparison.Ordinal))
        {
            return "iCloud";
        }

        if (host.Contains("google", StringComparison.Ordinal))
        {
            return "Google";
        }

        if (host.Contains("outlook", StringComparison.Ordinal) || host.Contains("office365", StringComparison.Ordinal))
        {
            return "Outlook";
        }

        return host.StartsWith("www.", StringComparison.Ordinal) ? host[4..] : host;
    }

    /// <summary>The web calendar a link belongs to, opened on <paramref name="day"/>; null if unknown.</summary>
    public static (string Name, string Url)? WebDayView(Uri icsUrl, DateOnly day)
    {
        var host = icsUrl.Host.ToLowerInvariant();
        string At(string format) => string.Format(CultureInfo.InvariantCulture, format, day.Year, day.Month, day.Day);

        if (host.EndsWith("outlook.live.com", StringComparison.Ordinal))
        {
            return ("Outlook.com", At("https://outlook.live.com/calendar/0/view/day/{0}/{1}/{2}"));
        }

        if (host.Contains("outlook", StringComparison.Ordinal) || host.Contains("office365", StringComparison.Ordinal))
        {
            return ("Outlook", At("https://outlook.office.com/calendar/view/day/{0}/{1}/{2}"));
        }

        if (host.EndsWith("google.com", StringComparison.Ordinal))
        {
            return ("Google Calendar", At("https://calendar.google.com/calendar/r/day/{0}/{1}/{2}"));
        }

        if (host.EndsWith("icloud.com", StringComparison.Ordinal))
        {
            return ("iCloud Calendar", "https://www.icloud.com/calendar/");
        }

        return null;
    }

    /// <summary>False for names like "Calendar" that don't tell calendars apart.</summary>
    public static bool IsMeaningfulName(string? name) =>
        !string.IsNullOrWhiteSpace(name)
        && !GenericCalendarNames.Contains(name.Trim(), StringComparer.OrdinalIgnoreCase);

    private static Uri? Normalize(string url)
    {
        url = url.TrimEnd('.', ',', ';', ')', ']', '>', '"', '\'');
        if (url.StartsWith("webcal://", StringComparison.OrdinalIgnoreCase))
        {
            url = "https://" + url["webcal://".Length..];
        }

        return Uri.TryCreate(url, UriKind.Absolute, out var uri)
            && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp)
            ? uri
            : null;
    }

    private static string Shorten(string text, int max) => text.Length <= max ? text : text[..max] + "…";
}
