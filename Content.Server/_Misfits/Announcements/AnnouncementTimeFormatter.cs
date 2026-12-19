using System.Collections.Generic;

namespace Content.Server._Misfits.Announcements;

// #Misfits Change /Add/: Spell out countdown durations so wasteland announcements avoid numeric countdowns.
public static class AnnouncementTimeFormatter
{
    private static readonly string[] Ones =
    {
        "zero", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine",
        "ten", "eleven", "twelve", "thirteen", "fourteen", "fifteen", "sixteen", "seventeen", "eighteen", "nineteen"
    };

    // #Sirius Add: женский род числительных (только 1 и 2 отличаются; 3+ совпадают с мужским).
    private static readonly string[] FeminineOnes =
    {
        "zero", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine",
        "ten", "eleven", "twelve", "thirteen", "fourteen", "fifteen", "sixteen", "seventeen", "eighteen", "nineteen"
    };

    private static readonly string[] Tens =
    {
        string.Empty, string.Empty, "twenty", "thirty", "forty", "fifty", "sixty", "seventy", "eighty", "ninety"
    };

    // #Sirius Add: accusative — винительный падеж для конструкций после «через» ("через одну минуту").
    public static string FormatDurationWords(TimeSpan duration, bool accusative = false)
    {
        var totalSeconds = Math.Max(0, (int) Math.Ceiling(duration.TotalSeconds));
        var hours = totalSeconds / 3600;
        var minutes = totalSeconds % 3600 / 60;
        var seconds = totalSeconds % 60;

        var parts = new List<string>(3);

        if (hours > 0)
            parts.Add(Loc.GetString("announcement-time-hours", ("count", hours), ("number", FormatNumber(hours, feminine: false, accusative)))); // Sirius-Edit

        if (minutes > 0)
            parts.Add(Loc.GetString("announcement-time-minutes", ("count", minutes), ("number", FormatNumber(minutes, feminine: true, accusative)))); // Sirius-Edit

        if (seconds > 0 || parts.Count == 0)
            parts.Add(Loc.GetString("announcement-time-seconds", ("count", seconds), ("number", FormatNumber(seconds, feminine: true, accusative)))); // Sirius-Edit

        return parts.Count switch
        {
            1 => parts[0],
            // Sirius-Edit-Start
            2 => Loc.GetString("announcement-time-two-parts", ("first", parts[0]), ("second", parts[1])),
            _ => Loc.GetString("announcement-time-three-parts", ("first", parts[0]), ("second", parts[1]), ("third", parts[2]))
            // Sirius-Edit-End
        };
    }
    // Sirius-Edit-Start
    private static string FormatNumber(int value, bool feminine = false, bool accusative = false)
    {
        var ones = feminine ? FeminineOnes : Ones;

        string NumberKey(int n)
        {
            if (feminine && n == 1)
                return accusative
                    ? "announcement-time-number-feminine-one-accusative"
                    : "announcement-time-number-feminine-one";

            if (feminine && n == 2)
                return "announcement-time-number-feminine-two";

            return $"announcement-time-number-{ones[n]}";
        }
    // Sirius-Edit-End
        return value switch
        {
            // Sirius-Edit-Start
            < 20 => Loc.GetString(NumberKey(value)),
            < 100 => value % 10 == 0
                ? Loc.GetString($"announcement-time-tens-{Tens[value / 10]}")
                : Loc.GetString("announcement-time-tens-ones",
                    ("tens", Loc.GetString($"announcement-time-tens-{Tens[value / 10]}")),
                    ("ones", Loc.GetString(NumberKey(value % 10)))),
            < 1000 => value % 100 == 0
                ? Loc.GetString("announcement-time-hundreds",
                    ("hundreds", Loc.GetString($"announcement-time-hundreds-{value / 100}")),
                    ("rest", string.Empty))
                : Loc.GetString("announcement-time-hundreds",
                    ("hundreds", Loc.GetString($"announcement-time-hundreds-{value / 100}")),
                    ("rest", " " + FormatNumber(value % 100, feminine, accusative))),
            < 1_000_000 => value % 1000 == 0
                ? Loc.GetString("announcement-time-thousands",
                    ("count", value / 1000),
                    ("thousands", FormatNumber(value / 1000, feminine: true, accusative)),
                    ("rest", string.Empty))
                : Loc.GetString("announcement-time-thousands",
                    ("count", value / 1000),
                    ("thousands", FormatNumber(value / 1000, feminine: true, accusative)),
                    ("rest", " " + FormatNumber(value % 1000, feminine, accusative))),
            // Sirius-Edit-End
            _ => value.ToString()
        };
    }
}
