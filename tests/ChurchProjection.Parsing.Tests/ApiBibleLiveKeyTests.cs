using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using ChurchProjection.Core.Models.Tenancy;
using ChurchProjection.Core.Services;
using Xunit;

namespace ChurchProjection.Parsing.Tests;

/// <summary>
/// Live check that the production Worker still has an API.Bible key and that the key is accepted
/// by rest.api.bible. Skips unless LUMEN_MASTER_PASSWORD is set so CI does not mint a seat.
/// </summary>
public class ApiBibleLiveKeyTests
{
    private const string ApiRoot = "https://api.lumencueapp.com";
    private const string ProbeHardwareId = "lumencue-bible-key-probe";
    private const string NivBibleId = "78a9f6124f344018-01";
    private const string John3Path =
        $"bible/bibles/{NivBibleId}/chapters/JHN.3?content-type=text&include-verse-numbers=true";

    [Fact]
    public async Task Worker_reports_the_bible_key_is_bound()
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
        using var resp = await http.GetAsync($"{ApiRoot}/worker-env");
        resp.EnsureSuccessStatusCode();

        using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync());
        Assert.True(doc.RootElement.GetProperty("apiBibleBound").GetBoolean());
    }

    [Fact]
    public async Task Production_bible_proxy_returns_niv_john_3()
    {
        var password = Environment.GetEnvironmentVariable("LUMEN_MASTER_PASSWORD");
        if (string.IsNullOrWhiteSpace(password))
            return;

        using var http = new HttpClient { BaseAddress = new Uri(ApiRoot + "/"), Timeout = TimeSpan.FromSeconds(30) };
        http.DefaultRequestHeaders.Add("X-Hardware-Id", ProbeHardwareId);

        var signIn = await http.PostAsJsonAsync("auth/signin", new SignInRequest(
            "lumen", "master", password, "bible-key-probe", ProbeHardwareId));
        Assert.True(signIn.IsSuccessStatusCode, $"sign-in failed: {(int)signIn.StatusCode}");

        var session = await signIn.Content.ReadFromJsonAsync<AuthSession>();
        Assert.False(string.IsNullOrWhiteSpace(session?.Token));
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", session!.Token);

        try
        {
            using var chapter = await http.GetAsync(John3Path);
            var body = await chapter.Content.ReadAsStringAsync();
            Assert.True(chapter.IsSuccessStatusCode,
                $"bible proxy {(int)chapter.StatusCode}: {TrimBody(body)}");
            Assert.Contains("God so loved", body, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            await http.PostAsync("auth/signout", content: null);
        }
    }

    private static string TrimBody(string body) =>
        body.Length <= 180 ? body : body[..180];
}
