using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.CommandPalette.Extensions;
using Microsoft.CommandPalette.Extensions.Toolkit;
using CalendarAgenda.Calendar;

namespace CalendarAgenda;

/// <summary>The agenda: upcoming events from all calendars, grouped by day.</summary>
internal sealed partial class CalendarPage : ListPage
{
    private const string OutlookPublishUrl = "https://outlook.office.com/mail/options/calendar/SharedCalendars";
    private const string GoogleSettingsUrl = "https://calendar.google.com/calendar/r/settings";

    private static readonly OptionalColor Green = ColorHelpers.FromRgb(0x10, 0x7C, 0x10);
    private static readonly OptionalColor White = ColorHelpers.FromRgb(0xFF, 0xFF, 0xFF);
    private static readonly OptionalColor Red = ColorHelpers.FromRgb(0xC4, 0x2B, 0x1C);

    // One color per calendar, in the order the links are listed in the settings.
    private static readonly OptionalColor[] CalendarColors =
    [
        ColorHelpers.FromRgb(0x00, 0x78, 0xD4), // blue
        ColorHelpers.FromRgb(0x88, 0x17, 0x98), // purple
        ColorHelpers.FromRgb(0xCA, 0x50, 0x10), // orange
        ColorHelpers.FromRgb(0x03, 0x83, 0x87), // teal
        ColorHelpers.FromRgb(0xC2, 0x39, 0xB3), // magenta
        ColorHelpers.FromRgb(0x49, 0x82, 0x05), // green
    ];

    private readonly CalendarService _service;
    private readonly SettingsManager _settings;
    private readonly RefreshCalendarCommand _refresh;
    private readonly CommandItem _emptyContent;

    private CalendarFilters? _filters;
    private string _filterSignature = string.Empty;

    public CalendarPage(CalendarService service, SettingsManager settings, RefreshCalendarCommand refresh)
    {
        _service = service;
        _settings = settings;
        _refresh = refresh;

        Id = "calendaragenda.agenda";
        Name = "Open agenda";
        Title = "Calendar Agenda";
        Icon = Icons.App;
        PlaceholderText = "Search upcoming events";
        ShowDetails = true;

        _emptyContent = new CommandItem(_refresh)
        {
            Title = "No upcoming events",
            Icon = Icons.Calendar,
        };
        EmptyContent = _emptyContent;

        UpdateFilters();
        _service.Updated += (_, _) =>
        {
            IsLoading = _service.IsRefreshing;
            UpdateFilters();
            RaiseItemsChanged();
        };
    }

    /// <summary>Asks Command Palette to re-read the items (e.g. so "in 5 min" stays current).</summary>
    public void NotifyChanged() => RaiseItemsChanged();

    public override IListItem[] GetItems()
    {
        if (!_service.IsConfigured)
        {
            IsLoading = false;
            return [.. _service.Problems.Select(p => ErrorItem("Check your calendar links", p)), .. SetupItems()];
        }

        if (!_service.HasData)
        {
            IsLoading = _service.IsRefreshing;
            if (_service.AllFailed)
            {
                return [.. _service.Problems.Select(p => ErrorItem("Couldn't load a calendar", p))];
            }

            if (!_service.IsRefreshing)
            {
                IsLoading = true;
                _ = _service.RefreshAsync();
            }

            return [];
        }

        IsLoading = _service.IsRefreshing;

        var now = DateTimeOffset.Now;
        var today = DateOnly.FromDateTime(now.LocalDateTime);
        var horizon = today.AddDays(_settings.DaysAhead);
        var calendars = _service.Calendars;
        var showCalendar = calendars.Count > 1;
        var selected = _filters?.CurrentFilterId is { } id && id != CalendarFilters.AllId ? id : null;
        var items = new List<IListItem>();
        DateOnly? lastDay = null;

        foreach (var problem in _service.Problems)
        {
            items.Add(ErrorItem("Calendar problem", problem));
        }

        foreach (var ev in _service.Events)
        {
            if (ev.End <= now
                || (ev.IsAllDay && !_settings.ShowAllDay)
                || (ev.IsCanceled && !_settings.ShowCanceled)
                || (selected is not null && !ev.CalendarIds.Contains(selected)))
            {
                continue;
            }

            var day = DateOnly.FromDateTime(ev.Start.LocalDateTime);
            if (day < today)
            {
                day = today; // still going on (e.g. a multi-day event)
            }

            if (day >= horizon)
            {
                continue;
            }

            // Command Palette draws a separator item as a section heading.
            var header = EventText.DayHeader(day, today);
            if (day != lastDay)
            {
                items.Add(new Separator(header));
                lastDay = day;
            }

            items.Add(BuildItem(ev, now, header, calendars, showCalendar));
        }

        var where = selected is not null && calendars.FirstOrDefault(c => c.Id == selected) is { } cal
            ? $"on {cal.Label}"
            : "on your calendars";
        _emptyContent.Subtitle = _settings.DaysAhead == 1
            ? $"Nothing else {where} today"
            : $"Nothing {where} in the next {_settings.DaysAhead} days";

        return [.. items];
    }

    /// <summary>The web calendar the event can be opened in (the first of its calendars that has one).</summary>
    private static (string Name, string Url)? WebView(AgendaEvent ev, IReadOnlyList<CalendarInfo> calendars)
    {
        var day = DateOnly.FromDateTime(ev.Start.LocalDateTime);
        foreach (var id in ev.CalendarIds)
        {
            var index = IndexOf(calendars, id);
            if (index >= 0 && CalendarLinks.WebDayView(calendars[index].Url, day) is { } view)
            {
                return view;
            }
        }

        return null;
    }

    private void UpdateFilters()
    {
        var calendars = _service.Calendars;
        var signature = string.Join('\n', calendars.Select(c => c.Id + "=" + c.Label));
        if (signature == _filterSignature)
        {
            return;
        }

        _filterSignature = signature;
        if (calendars.Count < 2)
        {
            _filters = null;
            Filters = null!;
            return;
        }

        var filters = new CalendarFilters(calendars, _filters?.CurrentFilterId ?? CalendarFilters.AllId);
        filters.PropChanged += (_, _) => RaiseItemsChanged();
        _filters = filters;
        Filters = filters;
    }

    private ListItem BuildItem(AgendaEvent ev, DateTimeOffset now, string section, IReadOnlyList<CalendarInfo> calendars, bool showCalendar)
    {
        ICommand? openOnWeb = WebView(ev, calendars) is { } web
            ? new OpenUrlCommand(web.Url) { Name = "Open in " + web.Name, Icon = Icons.Globe }
            : null;
        var copyDetails = new CopyTextCommand(EventText.PlainText(ev)) { Name = "Copy event details", Icon = Icons.Copy };

        ICommand primary = ev.JoinUrl is { } joinUrl && !ev.IsCanceled
            ? new OpenUrlCommand(joinUrl) { Name = "Join meeting", Icon = Icons.Video }
            : openOnWeb ?? copyDetails;

        var more = new List<IContextItem>();
        if (openOnWeb is not null && primary != openOnWeb)
        {
            more.Add(new CommandContextItem(openOnWeb));
        }

        if (ev.JoinUrl is { } link)
        {
            more.Add(new CommandContextItem(new CopyTextCommand(link) { Name = "Copy join link", Icon = Icons.Link }));
        }

        if (primary != copyDetails)
        {
            more.Add(new CommandContextItem(copyDetails));
        }

        more.Add(new CommandContextItem(_refresh));
        more.Add(new CommandContextItem(_settings.Settings.SettingsPage));

        var subtitle = EventText.Range(ev);
        if (ev.Location is { } location)
        {
            subtitle += " · " + location;
        }

        var tags = new List<ITag>();
        if (ev.IsCanceled)
        {
            tags.Add(new Tag("Canceled") { Foreground = Red });
        }
        else if (!ev.IsAllDay && ev.IsOngoing(now))
        {
            tags.Add(new Tag("Now") { Background = Green, Foreground = White });
        }
        else if (!ev.IsAllDay && ev.Start - now <= TimeSpan.FromHours(3))
        {
            tags.Add(new Tag(EventText.Relative(ev.Start, now)));
        }

        if (ev.IsFree && !ev.IsAllDay)
        {
            tags.Add(new Tag("Free"));
        }

        if (showCalendar && ev.Calendar is { } calendarName)
        {
            var index = ev.CalendarIds.Length > 0 ? IndexOf(calendars, ev.CalendarIds[0]) : -1;
            tags.Add(new Tag(calendarName)
            {
                Foreground = index >= 0 ? CalendarColors[index % CalendarColors.Length] : ColorHelpers.NoColor(),
                Icon = Icons.CalendarDay,
            });
        }

        return new ListItem(primary)
        {
            Title = ev.Title,
            Subtitle = subtitle,
            Section = section,
            Icon = ev.IsCanceled ? Icons.Canceled
                : ev.JoinUrl is not null ? Icons.Video
                : ev.IsAllDay ? Icons.CalendarDay
                : Icons.Calendar,
            Tags = [.. tags],
            Details = new Details
            {
                Title = ev.Title,
                Body = EventText.DetailsMarkdown(ev, showCalendar),
            },
            MoreCommands = [.. more],
        };
    }

    private static int IndexOf(IReadOnlyList<CalendarInfo> calendars, string id)
    {
        for (var i = 0; i < calendars.Count; i++)
        {
            if (calendars[i].Id == id)
            {
                return i;
            }
        }

        return -1;
    }

    private IListItem[] SetupItems() =>
    [
        new ListItem(_settings.Settings.SettingsPage)
        {
            Title = "Add your calendar links",
            Subtitle = "Opens this extension's settings: paste one ICS link per line, one for each calendar or account",
            Icon = Icons.Settings,
        },
        new ListItem(new OpenUrlCommand(OutlookPublishUrl) { Name = "Open Outlook on the web", Icon = Icons.Globe })
        {
            Title = "Get a link from Outlook",
            Subtitle = "Shared calendars > Publish a calendar > Can view all details > Publish > copy the ICS link",
            Icon = Icons.Help,
        },
        new ListItem(new OpenUrlCommand(GoogleSettingsUrl) { Name = "Open Google Calendar settings", Icon = Icons.Globe })
        {
            Title = "Get a link from Google Calendar",
            Subtitle = "Pick your calendar > Integrate calendar > copy the 'Secret address in iCal format'",
            Icon = Icons.Help,
        },
    ];

    private ListItem ErrorItem(string title, string message) =>
        new(_refresh)
        {
            Title = title,
            Subtitle = message,
            Icon = Icons.Warning,
            MoreCommands = [new CommandContextItem(_settings.Settings.SettingsPage)],
        };
}
