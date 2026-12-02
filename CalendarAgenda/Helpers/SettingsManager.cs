using System.Collections.Generic;
using System.IO;
using Microsoft.CommandPalette.Extensions.Toolkit;

namespace CalendarAgenda;

internal sealed partial class SettingsManager : JsonSettingsManager
{
    private const string Namespace = "calendarAgenda";

    private static readonly List<ChoiceSetSetting.Choice> DayChoices =
    [
        new("7 days", "7"),
        new("Today only", "1"),
        new("3 days", "3"),
        new("14 days", "14"),
        new("30 days", "30"),
    ];

    private readonly TextSetting _links = new(
        Namespaced("Links"),
        "Calendar links (ICS), one per line",
        "One line per calendar or account. To name a calendar, write the name before its link: Work | https://... "
            + "Outlook: Settings > Calendar > Shared calendars > Publish a calendar > 'Can view all details' > copy the ICS link. "
            + "Google Calendar: Settings > your calendar > Integrate calendar > 'Secret address in iCal format'. "
            + "iCloud: share the calendar as a Public Calendar and copy its link. "
            + "Keep the links private: anyone with a link can read that calendar.",
        string.Empty)
    {
        Multiline = true,
        Placeholder = "Work | https://outlook.office365.com/owa/calendar/.../calendar.ics\nPersonal | https://calendar.google.com/calendar/ical/.../basic.ics",
    };

    private readonly ChoiceSetSetting _daysAhead = new(
        Namespaced(nameof(DaysAhead)),
        "How far ahead to show",
        "How many days the agenda lists",
        DayChoices);

    private readonly ToggleSetting _showAllDay = new(
        Namespaced(nameof(ShowAllDay)),
        "Show all-day events",
        "List all-day events (holidays, out of office...) on the agenda",
        true);

    private readonly ToggleSetting _showCanceled = new(
        Namespaced(nameof(ShowCanceled)),
        "Show canceled meetings",
        "Keep meetings that were canceled on the agenda, marked as Canceled",
        false);

    public SettingsManager()
    {
        FilePath = SettingsJsonPath();

        Settings.Add(_links);
        Settings.Add(_daysAhead);
        Settings.Add(_showAllDay);
        Settings.Add(_showCanceled);

        LoadSettings();

        Settings.SettingsChanged += (_, _) => SaveSettings();
    }

    /// <summary>The raw text of the links setting (one calendar per line).</summary>
    public string CalendarLinksText => _links.Value ?? string.Empty;

    public int DaysAhead => int.TryParse(_daysAhead.Value, out var days) && days > 0 ? days : 7;

    public bool ShowAllDay => _showAllDay.Value;

    public bool ShowCanceled => _showCanceled.Value;

    internal static string SettingsDirectory()
    {
        var directory = Utilities.BaseSettingsPath("CalendarAgendaForCmdPal");
        Directory.CreateDirectory(directory);
        return directory;
    }

    internal static string SettingsJsonPath() => Path.Combine(SettingsDirectory(), "settings.json");

    private static string Namespaced(string propertyName) => $"{Namespace}.{propertyName}";
}
