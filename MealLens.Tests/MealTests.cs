using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

public class MealTests
{
    static WebApplicationFactory<Program> Create() => new WebApplicationFactory<Program>()
        .WithWebHostBuilder(b => b.UseSetting("Db", $"Data Source={Path.GetTempFileName()}"));

    static async Task<HttpClient> SignUp(WebApplicationFactory<Program> app)
    {
        var client = app.CreateClient();
        var res = await client.PostAsJsonAsync("/api/auth/register", new { email = $"{Guid.NewGuid():N}@test.dev", password = "correct-horse-battery" });
        res.EnsureSuccessStatusCode();
        var token = (await res.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("token").GetString();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    [Fact]
    public async Task SavedMealIsListedForItsDate()
    {
        await using var app = Create();
        var client = await SignUp(app);
        await client.PostAsJsonAsync("/api/meals", new { date = "2026-01-02", name = "Oats", calories = 300 });
        var meals = await client.GetFromJsonAsync<JsonElement>("/api/meals?date=2026-01-02");
        Assert.Equal("Oats", meals[0].GetProperty("name").GetString());
    }

    [Fact]
    public async Task RequestsWithoutLoginAreRejected()
    {
        await using var app = Create();
        var res = await app.CreateClient().GetAsync("/api/meals?date=2026-01-02");
        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
    }

    [Fact]
    public async Task UsersOnlySeeTheirOwnMeals()
    {
        await using var app = Create();
        var first = await SignUp(app);
        var second = await SignUp(app);
        await first.PostAsJsonAsync("/api/meals", new { date = "2026-01-02", name = "Private meal", calories = 100 });
        var theirs = await second.GetFromJsonAsync<JsonElement>("/api/meals?date=2026-01-02");
        Assert.Equal(0, theirs.GetArrayLength());
    }

    [Fact]
    public async Task InvalidBarcodeIsRejected()
    {
        await using var app = Create();
        var client = await SignUp(app);
        var res = await client.GetAsync("/api/barcode/abc");
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    [Fact]
    public async Task ForgotPasswordDoesNotRevealWhetherAnEmailExists()
    {
        await using var app = Create();
        var res = await app.CreateClient().PostAsJsonAsync("/api/auth/forgot", new { email = "nobody@test.dev" });
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
    }

    [Fact]
    public async Task ResetWithAnInvalidTokenIsRejected()
    {
        await using var app = Create();
        var res = await app.CreateClient().PostAsJsonAsync("/api/auth/reset", new { token = "not-a-real-token", password = "correct-horse-battery" });
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }
}
