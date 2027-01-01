namespace MavcNg.Core.Config;

/// <summary>
/// The "hidden apps" list: process names that never appear in the target lists.
/// Use it for things like Windows system sounds or apps you never want on a knob.
/// Matching ignores case and a trailing ".exe".
/// </summary>
public sealed class HiddenApps
{
    private readonly List<string> _names = new();

    public HiddenApps(IEnumerable<string>? names = null)
    {
        if (names is not null)
            foreach (string n in names)
                Add(n);
    }

    public IReadOnlyList<string> Names => _names;

    /// <summary>
    /// NVIDIA's recorder. It plays nothing but listens to all sound, so Windows reports everything you hear as its level.
    /// </summary>
    public const string NvidiaRecorder = "nvcontainer";

    /// <summary>Audio sessions that are not apps you hear: the system sounds, the widgets and NVIDIA's recorder. Ignored by default.</summary>
    public static readonly string[] SystemDefaults = { "System sounds", "widgets", "widgetservice", NvidiaRecorder };

    public static string Normalize(string name)
    {
        string n = (name ?? "").Trim();
        if (n.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            n = n[..^4];
        return n;
    }

    /// <summary>Adds a name. Returns false when it is empty or already present.</summary>
    public bool Add(string name)
    {
        string n = Normalize(name);
        if (n.Length == 0 || Contains(n))
            return false;
        _names.Add(n);
        return true;
    }

    public bool Remove(string name)
    {
        string n = Normalize(name);
        int index = _names.FindIndex(x => string.Equals(x, n, StringComparison.OrdinalIgnoreCase));
        if (index < 0)
            return false;
        _names.RemoveAt(index);
        return true;
    }

    public bool Contains(string name)
    {
        string n = Normalize(name);
        return _names.Any(x => string.Equals(x, n, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Removes hidden names from a list of discovered names.</summary>
    public IEnumerable<string> Filter(IEnumerable<string> names) => names.Where(n => !Contains(n));
}
