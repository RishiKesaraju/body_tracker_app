using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddDbContext<Db>(o => o.UseSqlite(builder.Configuration["Db"] ?? "Data Source=meallens.db"));
builder.Services.AddHttpClient();
var app = builder.Build();
using (var scope = app.Services.CreateScope())
{
    var database = scope.ServiceProvider.GetRequiredService<Db>().Database;
    database.EnsureCreated();
    database.ExecuteSqlRaw("CREATE TABLE IF NOT EXISTS Lifts (Id INTEGER PRIMARY KEY AUTOINCREMENT, Date TEXT NOT NULL, Split TEXT NOT NULL, Exercise TEXT NOT NULL, Weight REAL NOT NULL, Sets INTEGER NOT NULL, Reps INTEGER NOT NULL)");
    if (database.SqlQueryRaw<int>("SELECT COUNT(*) AS Value FROM pragma_table_info('Meals') WHERE name = 'Potassium'").AsEnumerable().First() == 0)
        database.ExecuteSqlRaw("ALTER TABLE Meals ADD COLUMN Potassium REAL NOT NULL DEFAULT 0");
    database.ExecuteSqlRaw("CREATE TABLE IF NOT EXISTS Logs (Id INTEGER PRIMARY KEY AUTOINCREMENT, Date TEXT NOT NULL, Kind TEXT NOT NULL, Value REAL NOT NULL)");
}

app.MapPost("/api/analyze", async (IFormFile image, string mode, IHttpClientFactory http, IConfiguration cfg) =>
{
    if (image.Length > 8_000_000 || !image.ContentType.StartsWith("image/"))
        return Results.BadRequest("Send an image under 8 MB.");
    var key = cfg["OpenAI:Key"];
    var model = cfg["OpenAI:Model"];
    if (string.IsNullOrEmpty(key) || string.IsNullOrEmpty(model))
        return Results.Ok(new Estimate("Demo: chicken rice bowl", "1 bowl", 620, 42, 68, 18, "demo", 7, 880, 3, 80, 24, 400));

    using var ms = new MemoryStream();
    await image.CopyToAsync(ms);
    var task = mode == "label" ? "Read this nutrition label; report one serving." : "Estimate the nutrition of the food shown.";
    var prompt = task + " Use grams for macros and fiber, mg for sodium, iron, calcium, potassium and vitaminC. Reply as JSON: {\"name\":string,\"serving\":string,\"calories\":number,\"protein\":number,\"carbs\":number,\"fat\":number,\"fiber\":number,\"sodium\":number,\"iron\":number,\"calcium\":number,\"vitaminC\":number,\"potassium\":number,\"confidence\":\"high|medium|low\"}";
    var url = model.StartsWith("gemini")
        ? "https://generativelanguage.googleapis.com/v1beta/openai/chat/completions"
        : "https://api.openai.com/v1/chat/completions";
    try
    {
        var client = http.CreateClient();
        client.Timeout = TimeSpan.FromSeconds(45);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", key);
        var res = await client.PostAsJsonAsync(url, new
        {
            model,
            reasoning_effort = "low",
            response_format = new { type = "json_object" },
            messages = new[] { new { role = "user", content = new object[] {
                new { type = "text", text = prompt },
                new { type = "image_url", image_url = new { url = $"data:{image.ContentType};base64,{Convert.ToBase64String(ms.ToArray())}" } } } } }
        });
        if (!res.IsSuccessStatusCode)
        {
            var why = await res.Content.ReadAsStringAsync();
            Console.WriteLine(why);
            return Results.Problem($"AI error {(int)res.StatusCode} from {model}: {why[..Math.Min(why.Length, 300)]}", statusCode: 502);
        }
        var body = await res.Content.ReadFromJsonAsync<JsonElement>();
        var json = body.GetProperty("choices")[0].GetProperty("message").GetProperty("content").GetString()!;
        json = json[json.IndexOf('{')..(json.LastIndexOf('}') + 1)];
        return Results.Ok(JsonSerializer.Deserialize<Estimate>(json, JsonSerializerOptions.Web));
    }
    catch (Exception e)
    {
        Console.WriteLine(e);
        return Results.Problem($"Scan failed: {e.Message}", statusCode: 502);
    }
}).DisableAntiforgery();

app.MapGet("/api/meals", (DateOnly date, Db db) => db.Meals.Where(m => m.Date == date).OrderByDescending(m => m.Id).ToListAsync());
app.MapPost("/api/meals", async (Meal meal, Db db) =>
{
    meal.Id = 0;
    db.Meals.Add(meal);
    await db.SaveChangesAsync();
    return meal;
});
app.MapDelete("/api/meals/{id:int}", async (int id, Db db) =>
{
    await db.Meals.Where(m => m.Id == id).ExecuteDeleteAsync();
    return Results.NoContent();
});
app.MapGet("/api/stats", (DateOnly end, Db db) =>
{
    var from = end.AddDays(-6);
    return db.Meals.Where(m => m.Date >= from && m.Date <= end).GroupBy(m => m.Date)
        .Select(g => new { Date = g.Key, Calories = g.Sum(m => m.Calories) }).ToListAsync();
});
app.MapGet("/api/supplements", (DateOnly date, Db db) => db.Supplements.Where(s => s.Date == date).Select(s => s.Name).ToListAsync());
app.MapPost("/api/supplements/toggle", async (DateOnly date, string name, Db db) =>
{
    if (await db.Supplements.Where(s => s.Date == date && s.Name == name).ExecuteDeleteAsync() == 0)
    {
        db.Supplements.Add(new Supplement { Date = date, Name = name });
        await db.SaveChangesAsync();
    }
    return Results.NoContent();
});
app.MapGet("/api/barcode/{code}", async (string code, IHttpClientFactory http) =>
{
    if (code.Length is < 8 or > 14 || !code.All(char.IsAsciiDigit)) return Results.BadRequest();
    var client = http.CreateClient();
    client.DefaultRequestHeaders.UserAgent.ParseAdd("MealLens/1.0");
    var res = await client.GetAsync($"https://world.openfoodfacts.org/api/v2/product/{code}.json");
    if (!res.IsSuccessStatusCode) return Results.NotFound();
    var body = await res.Content.ReadFromJsonAsync<JsonElement>();
    if (!body.TryGetProperty("product", out var p) || !p.TryGetProperty("nutriments", out var n)) return Results.NotFound();
    var per = n.TryGetProperty("energy-kcal_serving", out _) ? "_serving" : "_100g";
    double Get(string k, double scale = 1) => n.TryGetProperty(k + per, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDouble() * scale : 0;
    var name = p.TryGetProperty("product_name", out var pn) ? pn.ToString() : "Packaged food";
    var serving = per == "_100g" ? "100 g" : p.TryGetProperty("serving_size", out var s) ? s.ToString() : "1 serving";
    return Results.Ok(new Estimate(name, serving, Get("energy-kcal"), Get("proteins"), Get("carbohydrates"), Get("fat"), "package data",
        Get("fiber"), Get("sodium", 1000), Get("iron", 1000), Get("calcium", 1000), Get("vitamin-c", 1000), Get("potassium", 1000)));
});
app.MapPut("/api/meals/{id:int}", async (int id, Meal meal, Db db) =>
{
    meal.Id = id;
    db.Meals.Update(meal);
    await db.SaveChangesAsync();
    return meal;
});
app.MapGet("/api/recent", async (Db db) => (await db.Meals.OrderByDescending(m => m.Id).Take(100).ToListAsync()).DistinctBy(m => m.Name).Take(6));
app.MapGet("/api/streak", async (DateOnly today, Db db) =>
{
    var days = (await db.Meals.Select(m => m.Date).Distinct().ToListAsync()).ToHashSet();
    var day = days.Contains(today) ? today : today.AddDays(-1);
    var count = 0;
    while (days.Contains(day)) { count++; day = day.AddDays(-1); }
    return count;
});
app.MapGet("/api/logs", (string kind, Db db) => db.Logs.Where(l => l.Kind == kind).OrderByDescending(l => l.Date).Take(30).ToListAsync());
app.MapPost("/api/logs", async (DateOnly date, string kind, double value, Db db) =>
{
    await db.Logs.Where(l => l.Date == date && l.Kind == kind).ExecuteDeleteAsync();
    db.Logs.Add(new Log { Date = date, Kind = kind, Value = value });
    await db.SaveChangesAsync();
    return Results.NoContent();
});
app.MapGet("/api/search", async (string q, IHttpClientFactory http) =>
{
    var client = http.CreateClient();
    client.DefaultRequestHeaders.UserAgent.ParseAdd("MealLens/1.0");
    var res = await client.GetAsync($"https://world.openfoodfacts.org/cgi/search.pl?search_terms={Uri.EscapeDataString(q)}&search_simple=1&action=process&json=1&page_size=8&fields=code,product_name");
    if (!res.IsSuccessStatusCode) return Results.Problem("Food search is unavailable right now.", statusCode: 502);
    var body = await res.Content.ReadFromJsonAsync<JsonElement>();
    return Results.Ok(body.GetProperty("products"));
});
app.MapGet("/api/lifts", (Db db) => db.Lifts.OrderBy(l => l.Date).ThenBy(l => l.Id).ToListAsync());
app.MapPost("/api/lifts", async (Lift lift, Db db) => { lift.Id = 0; db.Lifts.Add(lift); await db.SaveChangesAsync(); return lift; });
app.MapDelete("/api/lifts/{id:int}", async (int id, Db db) => { await db.Lifts.Where(l => l.Id == id).ExecuteDeleteAsync(); return Results.NoContent(); });
app.Run();

public partial class Program { }

record Estimate(string Name, string Serving, double Calories, double Protein, double Carbs, double Fat, string Confidence, double Fiber, double Sodium, double Iron, double Calcium, double VitaminC, double Potassium);
class Meal
{
    public int Id { get; set; }
    public DateOnly Date { get; set; }
    public string Name { get; set; } = "";
    public double Calories { get; set; }
    public double Protein { get; set; }
    public double Carbs { get; set; }
    public double Fat { get; set; }
    public double Fiber { get; set; }
    public double Sodium { get; set; }
    public double Iron { get; set; }
    public double Calcium { get; set; }
    public double VitaminC { get; set; }
    public double Potassium { get; set; }
}
class Db(DbContextOptions<Db> o) : DbContext(o) { public DbSet<Meal> Meals => Set<Meal>(); public DbSet<Supplement> Supplements => Set<Supplement>(); public DbSet<Log> Logs => Set<Log>(); public DbSet<Lift> Lifts => Set<Lift>(); }
class Lift { public int Id { get; set; } public DateOnly Date { get; set; } public string Split { get; set; } = ""; public string Exercise { get; set; } = ""; public double Weight { get; set; } public int Sets { get; set; } public int Reps { get; set; } }
class Log { public int Id { get; set; } public DateOnly Date { get; set; } public string Kind { get; set; } = ""; public double Value { get; set; } }
class Supplement { public int Id { get; set; } public DateOnly Date { get; set; } public string Name { get; set; } = ""; }
