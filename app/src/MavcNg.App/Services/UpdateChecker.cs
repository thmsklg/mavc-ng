using System.Net.Http;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MavcNg.App.Services;

/// <summary>A release on GitHub: its version, its page, and the two files the updater needs.</summary>
public sealed record ReleaseInfo(string Version, string PageUrl, string Notes, string? ZipUrl, string? HashUrl);

/// <summary>The answer of an update check.</summary>
public sealed record UpdateResult(bool Available, string LatestVersion, string Message, ReleaseInfo? Release = null);

/// <summary>
/// Looks for a newer MAVC-NG release on GitHub: the stable one, or also the previews (GitHub calls them pre-releases)
/// that every push to main makes. It sends nothing about the user or the PC: one plain request for the public releases.
/// </summary>
public static class UpdateChecker
{
    public const string Repository = "thmsklg/mavc-ng";
    private const string ReleasesApi = "https://api.github.com/repos/" + Repository + "/releases";
    public const string ReleasesPage = "https://github.com/" + Repository + "/releases";
    public const string ZipName = "MAVC-NG-win-x64.zip";
    public const string HashName = ZipName + ".sha256";

    /// <summary>Downloads are only taken from this repository's release files.</summary>
    private const string DownloadPrefix = "https://github.com/" + Repository + "/releases/download/";

    public static async Task<UpdateResult> CheckAsync(Version current, bool previews, CancellationToken cancel = default)
    {
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
            http.DefaultRequestHeaders.UserAgent.ParseAdd("MAVC-NG-updater");
            http.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
            // The newest stable release has its own address: many previews can lie between it and the top of the list.
            string json = await http.GetStringAsync(previews ? ReleasesApi : ReleasesApi + "/latest", cancel).ConfigureAwait(false);
            return Evaluate(current, json, previews);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            return new UpdateResult(false, "", "Could not reach GitHub to check for updates.");
        }
    }

    /// <summary>Compares the newest release in GitHub's answer with the running version.</summary>
    public static UpdateResult Evaluate(Version current, string json, bool previews)
    {
        ReleaseDto? release = Releases(json).Where(r => (previews || !r.Prerelease) && r.Version is not null).MaxBy(r => r.Version);
        if (release?.Version is not { } latest) return new UpdateResult(false, "", "No version to install was found on GitHub.");
        string tag = release.Name;

        string? zip = Asset(release, ZipName);
        string? hash = Asset(release, HashName);
        var info = new ReleaseInfo(tag, release.PageUrl is { } page && page.StartsWith("https://github.com/", StringComparison.Ordinal) ? page : ReleasesPage,
            release.Body ?? "", zip, hash);

        if (Newer(latest, current)) return new UpdateResult(true, tag, $"{(release.Prerelease ? "Preview" : "Version")} {tag} is available.", info);
        // Back from previews to stable: nothing older is ever installed, so it waits for the next stable release.
        return new UpdateResult(false, tag, Newer(current, latest) ? $"Your version is newer than the latest release, {tag}." : "You have the latest version.", info);
    }

    /// <summary>The releases in GitHub's answer, which is one release or a list of them. Empty when it cannot be read.</summary>
    private static List<ReleaseDto> Releases(string json)
    {
        try
        {
            return json.AsSpan().TrimStart().StartsWith("[")
                ? JsonSerializer.Deserialize<List<ReleaseDto>>(json) ?? []
                : JsonSerializer.Deserialize<ReleaseDto>(json) is { } one ? [one] : [];
        }
        catch (JsonException) { return []; }
    }

    /// <summary>True when <paramref name="candidate"/> is newer than <paramref name="current"/>, comparing major, minor and patch.</summary>
    public static bool Newer(Version candidate, Version current) => Normal(candidate) > Normal(current);

    /// <summary>The version without the fourth number, which the build leaves at zero.</summary>
    public static Version Normal(Version v) => new(v.Major, Math.Max(v.Minor, 0), Math.Max(v.Build, 0));

    /// <summary>The download address of a named release file, or null when it is missing or not from this repository.</summary>
    private static string? Asset(ReleaseDto release, string name)
    {
        string? url = release.Assets?.FirstOrDefault(a => a.Name == name)?.Url;
        return url is not null && IsTrusted(url) ? url : null;
    }

    /// <summary>Only https addresses of this repository's release files are downloaded.</summary>
    public static bool IsTrusted(string url) => url.StartsWith(DownloadPrefix, StringComparison.Ordinal);

    private sealed class ReleaseDto
    {
        [JsonPropertyName("tag_name")] public string? TagName { get; set; }
        [JsonPropertyName("html_url")] public string? PageUrl { get; set; }
        [JsonPropertyName("body")] public string? Body { get; set; }
        [JsonPropertyName("prerelease")] public bool Prerelease { get; set; }
        [JsonPropertyName("assets")] public List<AssetDto>? Assets { get; set; }

        /// <summary>The version in the tag, or null for a tag that is not one.</summary>
        [JsonIgnore] public Version? Version => System.Version.TryParse(Name, out Version? version) ? version : null;

        /// <summary>The version as it is written, with the zero of a month such as 0105.</summary>
        [JsonIgnore] public string Name => (TagName ?? "").Trim().TrimStart('v', 'V');
    }

    private sealed class AssetDto
    {
        [JsonPropertyName("name")] public string? Name { get; set; }
        [JsonPropertyName("browser_download_url")] public string? Url { get; set; }
    }
}
