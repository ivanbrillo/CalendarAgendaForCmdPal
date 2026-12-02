using System;

namespace CalendarAgenda.Calendar;

/// <summary>One concrete occurrence of a calendar event, in local time.</summary>
public sealed record AgendaEvent
{
    public required string Uid { get; init; }

    public required string Title { get; init; }

    public required DateTimeOffset Start { get; init; }

    public required DateTimeOffset End { get; init; }

    public bool IsAllDay { get; init; }

    public bool IsCanceled { get; init; }

    public bool IsFree { get; init; }

    public string? Location { get; init; }

    public string? Description { get; init; }

    public string? JoinUrl { get; init; }

    public string? Organizer { get; init; }

    /// <summary>Name of the calendar(s) this event comes from, e.g. "Work" or "Work + Personal".</summary>
    public string? Calendar { get; init; }

    /// <summary>Ids of the calendars this event comes from (see <see cref="CalendarLink.Id"/>).</summary>
    public string[] CalendarIds { get; init; } = [];

    public bool IsOngoing(DateTimeOffset now) => Start <= now && End > now;
}
