using System;
using System.Text.RegularExpressions;

namespace CalendarAgenda.Calendar;

/// <summary>Finds an online-meeting join link (Teams, Zoom, Meet, Webex...) in event fields.</summary>
public static partial class MeetingLinks
{
    [GeneratedRegex(@"https?://[^\s<>""'\)\]\}|]+", RegexOptions.IgnoreCase)]
    private static partial Regex UrlRegex();

    /// <summary>Returns the first join link found, checking the sources in order.</summary>
    public static string? Find(params string?[] sources)
    {
        foreach (var source in sources)
        {
            if (string.IsNullOrWhiteSpace(source))
            {
                continue;
            }

            foreach (Match match in UrlRegex().Matches(source))
            {
                var candidate = match.Value.TrimEnd('.', ',', ';', ':', '!', '?');
                if (IsJoinLink(candidate))
                {
                    return candidate;
                }
            }
        }

        return null;
    }

    public static bool IsJoinLink(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            return false;
        }

        var host = uri.Host.ToLowerInvariant();
        var path = uri.AbsolutePath.ToLowerInvariant();

        if (HostIs(host, "teams.microsoft.com") || HostIs(host, "teams.live.com") || HostIs(host, "teams.cloud.microsoft"))
        {
            return path.Contains("/meetup-join/", StringComparison.Ordinal)
                || path.StartsWith("/meet/", StringComparison.Ordinal)
                || path.StartsWith("/l/meet/", StringComparison.Ordinal);
        }

        if (HostIs(host, "zoom.us") || HostIs(host, "zoomgov.com"))
        {
            return path.StartsWith("/j/", StringComparison.Ordinal)
                || path.StartsWith("/my/", StringComparison.Ordinal)
                || path.StartsWith("/w/", StringComparison.Ordinal)
                || path.StartsWith("/s/", StringComparison.Ordinal);
        }

        if (HostIs(host, "meet.google.com"))
        {
            return path.Length > 1;
        }

        if (HostIs(host, "webex.com"))
        {
            return path.Contains("/meet/", StringComparison.Ordinal)
                || path.Contains("/j.php", StringComparison.Ordinal)
                || path.Contains("/join/", StringComparison.Ordinal);
        }

        return HostIs(host, "meet.goto.com")
            || HostIs(host, "gotomeeting.com")
            || HostIs(host, "whereby.com")
            || HostIs(host, "chime.aws");
    }

    private static bool HostIs(string host, string domain) =>
        host == domain || host.EndsWith("." + domain, StringComparison.Ordinal);
}
