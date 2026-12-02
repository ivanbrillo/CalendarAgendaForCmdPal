using Microsoft.CommandPalette.Extensions.Toolkit;

namespace CalendarAgenda;

/// <summary>Segoe Fluent Icons glyphs used by the extension.</summary>
internal static class Icons
{
    /// <summary>The extension's own logo.</summary>
    public static IconInfo App { get; } = IconHelpers.FromRelativePath("Assets\\AppIcon.png");

    public static IconInfo Calendar { get; } = new("");

    public static IconInfo CalendarDay { get; } = new("");

    public static IconInfo Video { get; } = new("");

    public static IconInfo Refresh { get; } = new("");

    public static IconInfo Settings { get; } = new("");

    public static IconInfo Copy { get; } = new("");

    public static IconInfo Link { get; } = new("");

    public static IconInfo Globe { get; } = new("");

    public static IconInfo Warning { get; } = new("");

    public static IconInfo Canceled { get; } = new("");

    public static IconInfo Help { get; } = new("");
}
