using System.Collections.Generic;
using System.Linq;
using Microsoft.CommandPalette.Extensions;
using Microsoft.CommandPalette.Extensions.Toolkit;

namespace CalendarAgenda;

/// <summary>The "All calendars / Work / Personal ..." dropdown on the agenda page.</summary>
internal sealed partial class CalendarFilters : Filters
{
    public const string AllId = "all";

    private readonly IFilterItem[] _items;

    public CalendarFilters(IReadOnlyList<CalendarInfo> calendars, string currentId)
    {
        _items =
        [
            new Filter { Id = AllId, Name = "All calendars", Icon = Icons.Calendar },
            .. calendars.Select(c => new Filter { Id = c.Id, Name = c.Label, Icon = Icons.CalendarDay }),
        ];

        CurrentFilterId = calendars.Any(c => c.Id == currentId) ? currentId : AllId;
    }

    public override IFilterItem[] GetFilters() => _items;
}
