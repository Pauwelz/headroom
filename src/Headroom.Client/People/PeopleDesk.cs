using System.Globalization;
using Headroom.Client.Api;

namespace Headroom.Client.People;

// What the boxes of the People page show. The page only draws it.
public static class PeopleDesk
{
    // A Person is new while the first Contract started at most this many days ago, or starts later.
    public const int NewForDays = 30;

    private static readonly string[] Days = ["Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun"];

    // People who have not left and whose first Contract starts from NewForDays ago. The first to start comes first.
    public static IReadOnlyList<PersonResponse> New(IEnumerable<PersonResponse> people, DateOnly today) =>
        people.Where(p => p.Status != PersonStatus.Left && p.Contracts.Count > 0 && p.Contracts[0].StartDate >= today.AddDays(-NewForDays))
              .OrderBy(p => p.Contracts[0].StartDate).ThenBy(p => p.Name, StringComparer.OrdinalIgnoreCase)
              .ToList();

    // People with an end date today or later. The first to leave comes first.
    public static IReadOnlyList<PersonResponse> Leaving(IEnumerable<PersonResponse> people) =>
        people.Where(p => p.Status == PersonStatus.Leaving)
              .OrderBy(p => p.EndDate).ThenBy(p => p.Name, StringComparer.OrdinalIgnoreCase)
              .ToList();

    // The Contract that applies today. Before the first Contract starts, the first one.
    public static ContractResponse? Current(PersonResponse p, DateOnly today) =>
        p.Contracts.LastOrDefault(c => c.StartDate <= today) ?? p.Contracts.FirstOrDefault();

    // "40 h, Mon–Fri" when the working days are a run of equal days. Else each working day: "24 h: Mon 8, Tue 4".
    public static string HoursText(WeekHours? week)
    {
        if (week is null) return "No Contract";
        var hours = week.ToArray();
        var on = Enumerable.Range(0, 7).Where(i => hours[i] > 0).ToList();
        if (on.Count == 0) return "0 h";
        var total = $"{Number(week.Total)} h";
        var run = on.All(i => hours[i] == hours[on[0]]) && on[^1] - on[0] == on.Count - 1;
        if (run) return on.Count == 1 ? $"{total}, {Days[on[0]]}" : $"{total}, {Days[on[0]]}–{Days[on[^1]]}";
        return $"{total}: " + string.Join(", ", on.Select(i => $"{Days[i]} {Number(hours[i])}"));
    }

    // The first letter of the first and the last word: "Ava Janssens" is "AJ".
    public static string Initials(string name)
    {
        var words = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return words.Length switch
        {
            0 => "?",
            1 => words[0][..1].ToUpperInvariant(),
            _ => $"{words[0][0]}{words[^1][0]}".ToUpperInvariant(),
        };
    }

    private static string Number(decimal value) => value.ToString("0.##", CultureInfo.InvariantCulture);
}
