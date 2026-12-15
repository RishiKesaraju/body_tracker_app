using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

public class MealTests
{
    private static WebApplicationFactory<Program> App() => new WebApplicationFactory<Program>()
        .WithWebHostBuilder(b => b.UseSetting("Db", $"Data Source={Path.GetTempFileName()}"));

    [Fact]
    public async Task SavedMealIsListedForItsDate()
    {
        await using var app = App();
        var client = app.CreateClient();
        await client.PostAsJsonAsync("/api/meals", new { date = "2026-01-02", name = "Oats", calories = 300 });
        var meals = await client.GetFromJsonAsync<JsonElement>("/api/meals?date=2026-01-02");
        Assert.Equal("Oats", meals[0].GetProperty("name").GetString());
    }

    [Fact]
    public async Task InvalidBarcodeIsRejected()
    {
        await using var app = App();
        var res = await app.CreateClient().GetAsync("/api/barcode/abc");
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }
}
