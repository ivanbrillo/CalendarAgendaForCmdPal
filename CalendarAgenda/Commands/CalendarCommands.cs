using System;
using System.ComponentModel;
using System.Diagnostics;
using Microsoft.CommandPalette.Extensions;
using Microsoft.CommandPalette.Extensions.Toolkit;

namespace CalendarAgenda;

internal sealed partial class RefreshCalendarCommand : InvokableCommand
{
    private readonly CalendarService _service;

    public RefreshCalendarCommand(CalendarService service)
    {
        _service = service;
        Id = "calendaragenda.refresh";
        Name = "Refresh calendar";
        Icon = Icons.Refresh;
    }

    public override ICommandResult Invoke()
    {
        _ = _service.RefreshAsync();
        return CommandResult.KeepOpen();
    }
}

/// <summary>Opens the Teams/Zoom/Meet link of the meeting that is on now or about to start.</summary>
internal sealed partial class JoinNextMeetingCommand : InvokableCommand
{
    public static readonly TimeSpan LookAhead = TimeSpan.FromMinutes(60);

    private readonly CalendarService _service;

    public JoinNextMeetingCommand(CalendarService service)
    {
        _service = service;
        Id = "calendaragenda.joinnext";
        Name = "Join";
        Icon = Icons.Video;
    }

    public override ICommandResult Invoke()
    {
        if (!_service.IsConfigured)
        {
            return CommandResult.ShowToast("Add your calendar links in the Calendar Agenda settings first.");
        }

        var meeting = _service.MeetingToJoin(DateTimeOffset.Now, LookAhead);
        if (meeting?.JoinUrl is not { } url)
        {
            return CommandResult.ShowToast("No online meeting in the next hour.");
        }

        return UrlLauncher.Open(url)
            ? CommandResult.Dismiss()
            : CommandResult.ShowToast("Couldn't open the meeting link.");
    }
}

internal static class UrlLauncher
{
    public static bool Open(string url)
    {
        try
        {
            using var process = Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
            return true;
        }
        catch (Win32Exception)
        {
            return false;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }
}
