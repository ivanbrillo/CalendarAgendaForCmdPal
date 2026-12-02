using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using CalendarAgenda.Calendar;

namespace CalendarAgenda;

/// <summary>A configured calendar and how its last download went.</summary>
internal sealed record CalendarInfo(string Id, string Label, Uri Url, bool HasData, string? LastError, DateTimeOffset? LastSuccess);

/// <summary>
/// Downloads every configured ICS calendar every few minutes (in parallel), keeps a copy of
/// each on disk for offline use, and exposes the merged upcoming occurrences.
/// </summary>
internal sealed partial class CalendarService : IDisposable
{
    private static readonly TimeSpan RefreshInterval = TimeSpan.FromMinutes(5);
    private static readonly HttpClient Http = CreateHttpClient();

    private readonly SettingsManager _settings;
    private readonly Timer _timer;
    private readonly Lock _lock = new();
    private readonly string _cacheDirectory;

    private List<Source> _sources = [];
    private List<string> _linkProblems = [];
    private Task? _refreshTask;
    private bool _refreshPending;
    private string _lastLinksText;

    public CalendarService(SettingsManager settings)
    {
        _settings = settings;
        _cacheDirectory = SettingsManager.SettingsDirectory();
        _lastLinksText = settings.CalendarLinksText;

        SyncSourcesWithSettings();
        Rebuild();
        _settings.Settings.SettingsChanged += (_, _) => OnSettingsChanged();

        // First download right away, then every few minutes.
        _timer = new Timer(_ => _ = RefreshAsync(), null, TimeSpan.Zero, RefreshInterval);
    }

    public event EventHandler? Updated;

    /// <summary>All upcoming occurrences from all calendars, merged and sorted.</summary>
    public IReadOnlyList<AgendaEvent> Events { get; private set; } = [];

    public IReadOnlyList<CalendarInfo> Calendars { get; private set; } = [];

    /// <summary>Things to tell the user: bad lines in the settings, calendars that failed to load.</summary>
    public IReadOnlyList<string> Problems { get; private set; } = [];

    public bool IsConfigured => _sources.Count > 0;

    /// <summary>True once at least one calendar has data (downloaded now or saved earlier).</summary>
    public bool HasData => _sources.Any(s => s.RawIcs is not null);

    /// <summary>True when every calendar has been tried at least once and none loaded.</summary>
    public bool AllFailed => _sources.Count > 0 && _sources.All(s => s.RawIcs is null && s.LastError is not null);

    public bool IsRefreshing
    {
        get
        {
            lock (_lock)
            {
                return _refreshTask is { IsCompleted: false };
            }
        }
    }

    public Task RefreshAsync()
    {
        lock (_lock)
        {
            if (_refreshTask is { IsCompleted: false })
            {
                _refreshPending = true;
                return _refreshTask;
            }

            _refreshTask = Task.Run(RefreshLoopAsync);
            return _refreshTask;
        }
    }

    /// <summary>Ongoing or next timed meeting (ignores all-day and canceled events).</summary>
    public AgendaEvent? NextMeeting(DateTimeOffset now) =>
        Events
            .Where(e => !e.IsAllDay && !e.IsCanceled && e.End > now)
            .OrderBy(e => e.Start)
            .FirstOrDefault();

    /// <summary>
    /// The online meeting to join right now: ongoing or starting within the look-ahead,
    /// picking the one whose start is closest to now.
    /// </summary>
    public AgendaEvent? MeetingToJoin(DateTimeOffset now, TimeSpan lookAhead) =>
        Events
            .Where(e => e.JoinUrl is not null && !e.IsCanceled && e.End > now && e.Start <= now + lookAhead)
            .OrderBy(e => (e.Start - now).Duration())
            .FirstOrDefault();

    public void Dispose() => _timer.Dispose();

    private static HttpClient CreateHttpClient()
    {
        var handler = new HttpClientHandler { AutomaticDecompression = DecompressionMethods.All };
        var client = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(30) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("CalendarAgendaForCmdPal/1.0");
        client.DefaultRequestHeaders.Accept.ParseAdd("text/calendar, */*");
        return client;
    }

    private static string DescribeHttpFailure(HttpStatusCode status) => status switch
    {
        HttpStatusCode.NotFound or HttpStatusCode.Gone =>
            "this link no longer exists (the calendar may have been unpublished or its link reset). Publish it again and paste the new ICS link.",
        HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden =>
            "access was refused. Make sure you copied the ICS link of a published calendar.",
        _ => $"the server returned an error ({(int)status} {status}). Will retry in a few minutes.",
    };

    private async Task RefreshLoopAsync()
    {
        do
        {
            lock (_lock)
            {
                _refreshPending = false;
            }

            var sources = _sources;
            RaiseUpdated(); // lets pages show the loading indicator
            await Task.WhenAll(sources.Select(FetchAsync)).ConfigureAwait(false);
            Rebuild();
            CleanUpCache();
            RaiseUpdated();
        }
        while (_refreshPending);
    }

    private async Task FetchAsync(Source source)
    {
        try
        {
            using var response = await Http.GetAsync(source.Link.Url).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                source.LastError = DescribeHttpFailure(response.StatusCode);
                return;
            }

            var text = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
            if (!text.Contains("BEGIN:VCALENDAR", StringComparison.OrdinalIgnoreCase))
            {
                source.LastError = "the link didn't return a calendar file. Copy the ICS link (not the HTML one).";
                return;
            }

            source.RawIcs = text;
            source.Name = IcsParser.ReadCalendarName(text);
            source.LastSuccess = DateTimeOffset.Now;
            source.LastError = null;
            SaveCache(source);
        }
        catch (HttpRequestException ex)
        {
            source.LastError = $"couldn't reach the server ({ex.Message}).";
        }
        catch (TaskCanceledException)
        {
            source.LastError = "the server took too long to answer.";
        }
#pragma warning disable CA1031 // One bad calendar must not take the others (or the extension) down.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            source.LastError = ex.Message;
        }
    }

    /// <summary>Recomputes labels, occurrences and problems from what each calendar has.</summary>
    private void Rebuild()
    {
        var sources = _sources;
        var today = DateTime.Today;
        var from = new DateTimeOffset(today);
        var to = new DateTimeOffset(today.AddDays(_settings.DaysAhead));

        ResolveLabels(sources);

        foreach (var source in sources)
        {
            if (source.RawIcs is null)
            {
                source.Events = [];
                continue;
            }

            try
            {
                source.Events = IcsParser.Expand(source.RawIcs, from, to);
                source.ParseError = null;
            }
#pragma warning disable CA1031
            catch (Exception ex)
#pragma warning restore CA1031
            {
                source.Events = [];
                source.ParseError = $"couldn't read the calendar ({ex.Message}).";
            }
        }

        Events = CalendarMerger.Merge(sources.Select(s => (s.Link.Id, s.Label, s.Events)));
        Calendars = sources
            .Select(s => new CalendarInfo(s.Link.Id, s.Label, s.Link.Url, s.RawIcs is not null, s.ParseError ?? s.LastError, s.LastSuccess))
            .ToList();

        var problems = new List<string>(_linkProblems);
        foreach (var source in sources)
        {
            if ((source.ParseError ?? source.LastError) is { } error)
            {
                var suffix = source.RawIcs is not null && source.ParseError is null ? " Showing the last saved copy." : string.Empty;
                problems.Add($"{source.Label}: {error}{suffix}");
            }
        }

        Problems = problems;
    }

    private static void ResolveLabels(List<Source> sources)
    {
        var used = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var source in sources)
        {
            var label = source.Link.HasExplicitLabel || !CalendarLinks.IsMeaningfulName(source.Name)
                ? source.Link.Label
                : source.Name!;

            if (used.TryGetValue(label, out var count))
            {
                used[label] = count + 1;
                label = $"{label} {count + 1}";
            }
            else
            {
                used[label] = 1;
            }

            source.Label = label;
        }
    }

    /// <summary>Matches the calendar list to the settings, keeping data for links that didn't change.</summary>
    private void SyncSourcesWithSettings()
    {
        var (links, problems) = CalendarLinks.Parse(_settings.CalendarLinksText);
        var existing = _sources.ToDictionary(s => s.Link.Id);
        var updated = new List<Source>();
        foreach (var link in links)
        {
            if (existing.TryGetValue(link.Id, out var source))
            {
                source.Link = link;
            }
            else
            {
                source = new Source { Link = link, Label = link.Label };
                LoadCache(source);
            }

            updated.Add(source);
        }

        _linkProblems = problems;
        _sources = updated;
    }

    private void OnSettingsChanged()
    {
        var linksText = _settings.CalendarLinksText;
        var linksChanged = linksText != _lastLinksText;
        _lastLinksText = linksText;

        if (linksChanged)
        {
            SyncSourcesWithSettings();
        }

        Rebuild();
        RaiseUpdated();

        if (linksChanged)
        {
            _ = RefreshAsync();
        }
    }

    private string CachePath(string id) => Path.Combine(_cacheDirectory, $"cache-{id}.ics");

    private void LoadCache(Source source)
    {
        try
        {
            var path = CachePath(source.Link.Id);
            if (File.Exists(path))
            {
                source.RawIcs = File.ReadAllText(path);
                source.Name = IcsParser.ReadCalendarName(source.RawIcs);
                source.LastSuccess = new DateTimeOffset(File.GetLastWriteTime(path));
            }
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    private void SaveCache(Source source)
    {
        try
        {
            File.WriteAllText(CachePath(source.Link.Id), source.RawIcs);
        }
        catch (IOException)
        {
            // The cache is only a convenience.
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    /// <summary>Deletes saved copies of calendars that were removed from the settings.</summary>
    private void CleanUpCache()
    {
        try
        {
            var keep = _sources.Select(s => Path.GetFileName(CachePath(s.Link.Id))).ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (var file in Directory.EnumerateFiles(_cacheDirectory, "cache-*.ics"))
            {
                if (!keep.Contains(Path.GetFileName(file)))
                {
                    File.Delete(file);
                }
            }
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    private void RaiseUpdated() => Updated?.Invoke(this, EventArgs.Empty);

    private sealed class Source
    {
        public required CalendarLink Link { get; set; }

        public required string Label { get; set; }

        public string? Name { get; set; }

        public string? RawIcs { get; set; }

        public DateTimeOffset? LastSuccess { get; set; }

        public string? LastError { get; set; }

        public string? ParseError { get; set; }

        public IReadOnlyList<AgendaEvent> Events { get; set; } = [];
    }
}
