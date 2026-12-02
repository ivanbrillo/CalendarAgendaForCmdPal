using System;
using System.Collections.Generic;

namespace CalendarAgenda.Calendar;

/// <summary>Combines the events of several calendars into one agenda.</summary>
public static class CalendarMerger
{
    /// <summary>
    /// Merges calendars in the given order. A meeting that appears in more than one calendar
    /// (same UID and start time, e.g. you're invited on two accounts) is listed once,
    /// tagged with every calendar it belongs to.
    /// </summary>
    public static List<AgendaEvent> Merge(IEnumerable<(string Id, string Label, IReadOnlyList<AgendaEvent> Events)> calendars)
    {
        var merged = new List<AgendaEvent>();
        var index = new Dictionary<(string Uid, DateTimeOffset Start), int>();

        foreach (var (id, label, events) in calendars)
        {
            foreach (var ev in events)
            {
                var key = (ev.Uid, ev.Start);
                if (index.TryGetValue(key, out var position))
                {
                    var existing = merged[position];
                    if (existing.CalendarIds.Contains(id))
                    {
                        continue;
                    }

                    merged[position] = existing with
                    {
                        CalendarIds = [.. existing.CalendarIds, id],
                        Calendar = existing.Calendar + " + " + label,
                        JoinUrl = existing.JoinUrl ?? ev.JoinUrl,
                        Location = existing.Location ?? ev.Location,
                        Description = (ev.Description?.Length ?? 0) > (existing.Description?.Length ?? 0) ? ev.Description : existing.Description,
                        IsCanceled = existing.IsCanceled && ev.IsCanceled,
                        IsFree = existing.IsFree && ev.IsFree,
                    };
                }
                else
                {
                    index[key] = merged.Count;
                    merged.Add(ev with { Calendar = label, CalendarIds = [id] });
                }
            }
        }

        merged.Sort(Compare);
        return merged;
    }

    /// <summary>Agenda order: by start; all-day events first; then shorter events first.</summary>
    public static int Compare(AgendaEvent a, AgendaEvent b)
    {
        var byStart = a.Start.CompareTo(b.Start);
        if (byStart != 0)
        {
            return byStart;
        }

        var byAllDay = b.IsAllDay.CompareTo(a.IsAllDay);
        return byAllDay != 0 ? byAllDay : a.End.CompareTo(b.End);
    }
}
