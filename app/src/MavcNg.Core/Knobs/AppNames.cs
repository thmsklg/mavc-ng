namespace MavcNg.Core.Knobs;

/// <summary>
/// The names people know for apps whose program is called something else, such as "Deep Rock Galactic" for
/// "FSD-Win64-Shipping". Only for showing and searching: everything else, the config too, uses the program's name.
/// </summary>
public static class AppNames
{
    private static volatile Dictionary<string, string> _names = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Program name to shown name, for the config.</summary>
    public static IReadOnlyDictionary<string, string> All => _names;

    /// <summary>Adds names to the ones known. None is ever forgotten, so undoing a change does not bring a program name back.</summary>
    public static void Learn(IEnumerable<KeyValuePair<string, string>> names) =>
        _names = names.Concat(_names).DistinctBy(n => n.Key, StringComparer.OrdinalIgnoreCase).ToDictionary(StringComparer.OrdinalIgnoreCase);

    /// <summary>What to show for a program. Two programs of one game also show what the program is called, to tell them apart.</summary>
    public static string Of(string program)
    {
        Dictionary<string, string> names = _names;
        if (!names.TryGetValue(program, out string? name)) return program;
        return names.Values.Count(n => n == name) > 1 ? $"{name} ({program})" : name;
    }
}
