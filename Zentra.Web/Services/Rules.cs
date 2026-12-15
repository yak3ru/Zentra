
using System.Globalization;
using Zentra.Web.Models;

namespace Zentra.Web.Services;

public class RuleException(string message) : Exception(message)
{
}

public class AccessException() : Exception("You do not have access to this record.")
{
}

public static class Rules
{
    public static TimeZoneInfo ManilaZone { get; } = ResolveManilaZone();

    private static TimeZoneInfo ResolveManilaZone()
    {
        foreach (var id in new[] { "Asia/Manila", "Singapore Standard Time" })
        {
            try
            {
                return TimeZoneInfo.FindSystemTimeZoneById(id);
            }
            catch (TimeZoneNotFoundException)
            {
            }
            catch (InvalidTimeZoneException)
            {
            }
        }

        return TimeZoneInfo.CreateCustomTimeZone(
            "Asia/Manila",
            TimeSpan.FromHours(8),
            "Philippine Standard Time",
            "Philippine Standard Time"
        );
    }

    public static DateTime LocalNow =>
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, ManilaZone);

    public static string Local(DateTime utc) =>
        TimeZoneInfo.ConvertTimeFromUtc(
            DateTime.SpecifyKind(utc, DateTimeKind.Utc),
            ManilaZone
        ).ToString("dd MMM yyyy, HH:mm");

    public static DateTime ParseDate(string? raw) =>
        DateTime.TryParseExact(
            raw,
            "yyyy-MM-dd",
            CultureInfo.InvariantCulture,
            DateTimeStyles.None,
            out var d
        ) && d.Year is >= 1900 and <= 2100
            ? d.Date
            : throw new RuleException("Enter a valid date (1900–2100).");

    public static TimeSpan ParseTime(string? raw) =>
        TimeSpan.TryParseExact(
            raw,
            @"hh\:mm",
            CultureInfo.InvariantCulture,
            out var t
        ) && t >= TimeSpan.Zero &&
             t < TimeSpan.FromDays(1)
            ? t
            : throw new RuleException("Enter a valid time.");

    public static int Workdays(DateTime start, DateTime end)
    {
        if (end.Date < start.Date)
        {
            throw new RuleException(
                "End date cannot precede start date."
            );
        }

        if (start.Year != end.Year)
        {
            throw new RuleException(
                "Split leave across calendar years."
            );
        }

        int days = 0;

        for (var d = start.Date; d <= end.Date; d = d.AddDays(1))
        {
            if (d.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday))
            {
                days++;
            }
        }

        if (days == 0)
        {
            throw new RuleException(
                "Choose at least one Monday–Friday workday."
            );
        }

        return days;
    }

    public static int Minutes(TimeSpan start, TimeSpan end)
    {
        if (start < TimeSpan.Zero ||
            end >= TimeSpan.FromDays(1) ||
            end <= start ||
            start.Ticks % TimeSpan.TicksPerMinute != 0 ||
            end.Ticks % TimeSpan.TicksPerMinute != 0)
        {
            throw new RuleException(
                "End time must be later than start time on the same day."
            );
        }

        return (int)(end - start).TotalMinutes;
    }

    public static bool Overlap(
        DateTime a,
        DateTime b,
        DateTime c,
        DateTime d) =>
        a.Date <= d.Date && c.Date <= b.Date;

    public static bool Overlap(
        TimeSpan a,
        TimeSpan b,
        TimeSpan c,
        TimeSpan d) =>
        a < d && c < b;

    public static void Pending(WorkforceRequest r, int version)
    {
        if (r.Status != States.Pending || r.Version != version)
        {
            throw new RuleException(
                "This request has changed or has already been processed. Reload its details."
            );
        }
    }

    public static void Balance(
        decimal entitlement,
        decimal adjustment,
        decimal used)
    {
        if (entitlement < 0 ||
            used < 0 ||
            entitlement > 9999.99m ||
            used > 9999.99m ||
            Math.Abs(adjustment) > 9999.99m ||
            entitlement + adjustment - used < 0 ||
            entitlement + adjustment - used > 9999.99m ||
            decimal.Round(entitlement, 2) != entitlement ||
            decimal.Round(adjustment, 2) != adjustment)
        {
            throw new RuleException(
                "Balance must remain nonnegative and within the permitted range (two decimal places)."
            );
        }
    }

    public static string Clean(string? value, int max, string label)
    {
        var s = value?.Trim() ?? "";

        if (s.Length == 0 || s.Length > max)
        {
            throw new RuleException(
                $"{label} is required and must be at most {max} characters."
            );
        }

        return s;
    }

    public static string PersonnelId(string? value)
    {
        var s = Clean(value, 30, "Personnel ID").ToUpperInvariant();

        if (!System.Text.RegularExpressions.Regex.IsMatch(
                s,
                @"^[A-Z0-9][A-Z0-9-]{0,29}$"))
        {
            throw new RuleException(
                "Personnel IDs may contain letters, digits and hyphens."
            );
        }

        return s;
    }

    // Generate sequential personnel IDs independently for each role.
    public static string PersonnelPrefix(string role) => role switch
    {
        Roles.Employee => "EMP",
        Roles.Manager => "MGR",
        Roles.Admin => "ADM",
        _ => throw new RuleException("Select a valid role.")
    };

    public static string NextPersonnelId(
        string role,
        IEnumerable<string> existingIds)
    {
        string prefix = PersonnelPrefix(role);
        int highest = 0;

        foreach (string id in existingIds)
        {
            if (id.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) &&
                int.TryParse(
                    id.AsSpan(prefix.Length),
                    NumberStyles.None,
                    CultureInfo.InvariantCulture,
                    out int number
                ) && number > highest)
            {
                highest = number;
            }
        }

        if (highest == int.MaxValue)
        {
            throw new RuleException(
                "No more personnel IDs are available for this role."
            );
        }

        return prefix + (highest + 1).ToString(
            "D3",
            CultureInfo.InvariantCulture
        );
    }

    // Predictable temporary credentials are for the local academic demo only.
    public static string TemporaryPassword(string personnelId) =>
        "#Zentra" + personnelId;

    public static void Password(string? value, string? confirm)
    {
        if (value is null ||
            value.Length < 8 ||
            value.Length > 128 ||
            !value.Any(char.IsDigit) ||
            !value.Any(c => char.IsPunctuation(c) || char.IsSymbol(c)))
        {
            throw new RuleException(
                "Use 8–128 characters with at least one number and one special character."
            );
        }

        if (value != confirm)
        {
            throw new RuleException("Passwords do not match.");
        }
    }
}
