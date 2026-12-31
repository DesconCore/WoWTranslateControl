using System.Net.Http;
using System.Reflection;
using System.Text.Json;

namespace WoWTranslateControl.Core;

/// <summary>
/// Verificação de atualização nas Releases do repositório do Alan:
/// DesconCore/WoWTranslateControl. Ao abrir, roda em segundo plano;
/// sem internet ou sem Release publicada, fica em silêncio.
/// </summary>
public static class UpdateChecker
{
    public const string RepoUrl = "https://github.com/DesconCore/WoWTranslateControl";
    private const string LatestReleaseApi =
        "https://api.github.com/repos/DesconCore/WoWTranslateControl/releases/latest";

    public enum CheckStatus { UpdateAvailable, UpToDate, Failed }

    public sealed record Result(
        CheckStatus Status, bool HasUpdate, string LocalVersion,
        string LatestVersion, string? ReleaseUrl, string? DownloadUrl);

    public static string LocalVersion()
    {
        var asm = Assembly.GetEntryAssembly() ?? Assembly.GetExecutingAssembly();
        var info = asm.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        if (!string.IsNullOrWhiteSpace(info))
            return info.Split('+')[0].Trim().TrimStart('v', 'V');
        return asm.GetName().Version?.ToString(3) ?? "0.0.0";
    }

    public static async Task<Result> CheckAsync(CancellationToken ct = default)
    {
        string local = LocalVersion();
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
            http.DefaultRequestHeaders.UserAgent.ParseAdd("WoWTranslateControl-UpdateChecker");
            http.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
            using var resp = await http.GetAsync(LatestReleaseApi, ct).ConfigureAwait(false);
            if (!resp.IsSuccessStatusCode)
                return new Result(CheckStatus.Failed, false, local, "", null, null);
            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false));
            var rootEl = doc.RootElement;
            string tag = rootEl.TryGetProperty("tag_name", out var t) ? t.GetString() ?? "" : "";
            string latest = tag.Trim().TrimStart('v', 'V');
            string? page = rootEl.TryGetProperty("html_url", out var h) ? h.GetString() : null;
            string? download = null;
            if (rootEl.TryGetProperty("assets", out var assets) && assets.ValueKind == JsonValueKind.Array)
                foreach (var a in assets.EnumerateArray())
                {
                    string name = a.TryGetProperty("name", out var n) ? n.GetString() ?? "" : "";
                    if (name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) &&
                        a.TryGetProperty("browser_download_url", out var u))
                    { download = u.GetString(); break; }
                }
            bool has = Version.TryParse(latest, out var lv) &&
                       Version.TryParse(local, out var cv) && lv > cv;
            return new Result(has ? CheckStatus.UpdateAvailable : CheckStatus.UpToDate,
                has, local, latest, page, download ?? page);
        }
        catch
        {
            // Offline, sem Release ou GitHub fora: silêncio na abertura.
            return new Result(CheckStatus.Failed, false, local, "", null, null);
        }
    }
}
