using System;
using System.Threading;
using Microsoft.CommandPalette.Extensions;
using Microsoft.CommandPalette.Extensions.Toolkit;
using CalendarAgenda.Calendar;

namespace CalendarAgenda;

public sealed partial class CalendarAgendaCommandsProvider : CommandProvider
{
    private readonly SettingsManager _settings = new();
    private readonly CalendarService _service;
    private readonly CalendarPage _page;
    private readonly CommandItem _agendaItem;
    private readonly CommandItem _joinItem;
    private readonly ListItem _dockItem;
    private readonly ICommandItem[] _commands;
    private readonly ICommandItem[] _dockBands;
    private readonly Timer _tick;
    private bool _disposed;

    public CalendarAgendaCommandsProvider()
    {
        Id = "CalendarAgendaForCmdPal";
        DisplayName = "Calendar Agenda";
        Icon = Icons.App;
        Settings = _settings.Settings;

        _service = new CalendarService(_settings);
        var refresh = new RefreshCalendarCommand(_service);
        _page = new CalendarPage(_service, _settings, refresh);

        IContextItem[] more =
        [
            new CommandContextItem(refresh),
            new CommandContextItem(_settings.Settings.SettingsPage),
        ];

        _agendaItem = new CommandItem(_page)
        {
            Title = "Calendar Agenda",
            Subtitle = "Loading…",
            Icon = Icons.App,
            MoreCommands = more,
        };

        _joinItem = new CommandItem(new JoinNextMeetingCommand(_service))
        {
            Title = "Join next meeting",
            Icon = Icons.Video,
            MoreCommands = more,
        };

        _dockItem = new ListItem(_page)
        {
            Title = "Calendar",
            Icon = Icons.Calendar,
        };

        _commands = [_agendaItem, _joinItem];
        _dockBands = [new WrappedDockItem([_dockItem], "calendaragenda.dock.next", "Next meeting")];

        _service.Updated += (_, _) => UpdateLiveText();
        UpdateLiveText();

        // Keep "in 5 min" / "Now" current.
        _tick = new Timer(
            _ =>
            {
                UpdateLiveText();
                _page.NotifyChanged();
            },
            null,
            TimeSpan.FromSeconds(30),
            TimeSpan.FromSeconds(30));
    }

    public override ICommandItem[] TopLevelCommands() => _commands;

    public override ICommandItem[] GetDockBands() => _dockBands;

    public override void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _tick.Dispose();
        _service.Dispose();
        base.Dispose();
    }

    private static string Shorten(string text, int max = 28) =>
        text.Length <= max ? text : text[..(max - 1)].TrimEnd() + "…";

    private static void Set(CommandItem item, string title, string subtitle)
    {
        if (item.Title != title)
        {
            item.Title = title;
        }

        if (item.Subtitle != subtitle)
        {
            item.Subtitle = subtitle;
        }
    }

    private void UpdateLiveText()
    {
        var now = DateTimeOffset.Now;

        if (!_service.IsConfigured)
        {
            Set(_agendaItem, "Calendar Agenda", "Set up: add your calendar links in settings");
            Set(_joinItem, "Join next meeting", "Opens the Teams, Zoom or Meet link of your current or next meeting");
            Set(_dockItem, "Calendar", "Not set up");
            return;
        }

        if (!_service.HasData)
        {
            var status = _service.AllFailed
                ? (_service.Problems.Count > 0 ? _service.Problems[0] : "Couldn't load your calendars")
                : "Loading your calendars…";
            Set(_agendaItem, "Calendar Agenda", status);
            Set(_joinItem, "Join next meeting", status);
            Set(_dockItem, "Calendar", string.Empty);
            return;
        }

        var multi = _service.Calendars.Count > 1;
        string From(AgendaEvent ev) => multi && ev.Calendar is { } calendar ? " · " + calendar : string.Empty;

        var next = _service.NextMeeting(now);
        Set(_agendaItem, "Calendar Agenda", EventText.NextSummary(next, now) + (next is null ? string.Empty : From(next)));

        var join = _service.MeetingToJoin(now, JoinNextMeetingCommand.LookAhead);
        var joinText = join is null
            ? "No online meeting in the next hour"
            : join.IsOngoing(now)
                ? $"{join.Title} · started at {EventText.Time(join.Start)}{From(join)}"
                : $"{join.Title} · {EventText.Relative(join.Start, now)}{From(join)}";
        Set(_joinItem, "Join next meeting", joinText);

        if (next is null)
        {
            Set(_dockItem, "No meetings", string.Empty);
        }
        else if (next.IsOngoing(now))
        {
            Set(_dockItem, "Now: " + Shorten(next.Title), "until " + EventText.Time(next.End));
        }
        else
        {
            Set(_dockItem, EventText.Time(next.Start) + " " + Shorten(next.Title), EventText.Relative(next.Start, now));
        }
    }
}
