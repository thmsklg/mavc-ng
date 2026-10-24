using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json.Serialization;

namespace MavcNg.App.Services;

/// <summary>
/// Looks for a newer MAVC-NG release on GitHub. It only reports the result and links to the release page:
/// nothing is downloaded or run. The old MAVC updater installed whatever it downloaded, without a check.
/// Not shown in the app yet: it needs a public release address (ReleasesApi) first.
/// </summary>
public static class UpdateChecker
{
    // Set these once the project has a public release location. Empty means "not set up yet".
    public const string ReleasesApi = "";
    public const string ReleasesPage = "";

    public sealed record Result(bool Available, string LatestVersion, string Message);

    public static async Task<Result> CheckAsync(Version current, CancellationToken cancel = default)
    {
        if (string.IsNullOrEmpty(ReleasesApi))
            return new Result(false, "", "Update checks are not set up yet.");

        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(8) };
            http.DefaultRequestHeaders.UserAgent.ParseAdd("MAVC-NG");
            var release = await http.GetFromJsonAsync<ReleaseInfo>(ReleasesApi, cancel);
            string tag = (release?.TagName ?? "").TrimStart('v', 'V');
            if (!Version.TryParse(tag, out var latest))
                return new Result(false, tag, "No readable version on GitHub.");

            return latest > current
                ? new Result(true, tag, $"Version {tag} is available.")
                : new Result(false, tag, "You have the latest version.");
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException)
        {
            return new Result(false, "", "Could not reach GitHub to check for updates.");
        }
    }

    private sealed class ReleaseInfo
    {
        [JsonPropertyName("tag_name")]
        public string? TagName { get; set; }
    }
}
