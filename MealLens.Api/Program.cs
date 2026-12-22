using Microsoft.Extensions.Caching.Memory;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.HttpOverrides;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
var postgres = builder.Configuration["Postgres"];
var sqlServer = builder.Configuration["Db"] is null && postgres is null ? builder.Configuration["SqlServer"] : null;
builder.Services.AddDbContext<Db>(o =>
{
    if (postgres is not null) o.UseNpgsql(postgres);
    else if (sqlServer is not null) o.UseSqlServer(sqlServer);
    else o.UseSqlite(builder.Configuration["Db"] ?? "Data Source=meallens.db");
});
builder.Services.AddHttpClient();
builder.Services.AddScoped<CurrentUser>();
builder.Services.AddMemoryCache();
builder.Services.Configure<ForwardedHeadersOptions>(o =>
{
    o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    o.KnownNetworks.Clear();
    o.KnownProxies.Clear();
});
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = 429;
    o.AddPolicy("auth", ctx => RateLimitPartition.GetFixedWindowLimiter(ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown", _ => new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(1) }));
    o.AddPolicy("ai", ctx => RateLimitPartition.GetFixedWindowLimiter(ctx.RequestServices.GetRequiredService<CurrentUser>().Id, _ => new FixedWindowRateLimiterOptions { PermitLimit = 30, Window = TimeSpan.FromHours(1) }));
});
var app = builder.Build();
app.UseForwardedHeaders();
using (var scope = app.Services.CreateScope())
{
    var database = scope.ServiceProvider.GetRequiredService<Db>().Database;
    if (!database.IsSqlServer()) database.EnsureCreated();
    if (database.IsSqlite())
    {
    database.ExecuteSqlRaw("CREATE TABLE IF NOT EXISTS Lifts (Id INTEGER PRIMARY KEY AUTOINCREMENT, Date TEXT NOT NULL, Split TEXT NOT NULL, Exercise TEXT NOT NULL, Weight REAL NOT NULL, Sets INTEGER NOT NULL, Reps INTEGER NOT NULL)");
    if (database.SqlQueryRaw<int>("SELECT COUNT(*) AS Value FROM pragma_table_info('Meals') WHERE name = 'Potassium'").AsEnumerable().First() == 0)
        database.ExecuteSqlRaw("ALTER TABLE Meals ADD COLUMN Potassium REAL NOT NULL DEFAULT 0");
    database.ExecuteSqlRaw("CREATE TABLE IF NOT EXISTS SavedFoods (Id INTEGER PRIMARY KEY AUTOINCREMENT, UserId INTEGER NOT NULL, Name TEXT NOT NULL, Calories REAL NOT NULL, Protein REAL NOT NULL, Carbs REAL NOT NULL, Fat REAL NOT NULL, Fiber REAL NOT NULL, Sodium REAL NOT NULL, Iron REAL NOT NULL, Calcium REAL NOT NULL, VitaminC REAL NOT NULL, Potassium REAL NOT NULL)");
    database.ExecuteSqlRaw("CREATE TABLE IF NOT EXISTS Routines (Id INTEGER PRIMARY KEY AUTOINCREMENT, UserId INTEGER NOT NULL, Split TEXT NOT NULL, Exercise TEXT NOT NULL, Weight REAL NOT NULL, Sets INTEGER NOT NULL, Reps INTEGER NOT NULL)");
    database.ExecuteSqlRaw("CREATE TABLE IF NOT EXISTS Users (Id INTEGER PRIMARY KEY AUTOINCREMENT, Email TEXT NOT NULL, PasswordHash TEXT NOT NULL, Salt TEXT NOT NULL)");
    database.ExecuteSqlRaw("CREATE TABLE IF NOT EXISTS Sessions (Id INTEGER PRIMARY KEY AUTOINCREMENT, UserId INTEGER NOT NULL, TokenHash TEXT NOT NULL, Expires TEXT NOT NULL)");
    foreach (var table in new[] { "Meals", "Logs", "Lifts", "Supplements" })
        if (database.SqlQueryRaw<int>($"SELECT COUNT(*) AS Value FROM pragma_table_info('{table}') WHERE name = 'UserId'").AsEnumerable().First() == 0)
            database.ExecuteSqlRaw($"ALTER TABLE {table} ADD COLUMN UserId INTEGER NOT NULL DEFAULT 0");
    }
    if (database.IsSqlite()) database.ExecuteSqlRaw("CREATE TABLE IF NOT EXISTS Logs (Id INTEGER PRIMARY KEY AUTOINCREMENT, Date TEXT NOT NULL, Kind TEXT NOT NULL, Value REAL NOT NULL)");
}

app.Use(async (ctx, next) =>
{
    var path = ctx.Request.Path;
    if (path.StartsWithSegments("/api") && !path.StartsWithSegments("/api/auth"))
    {
        var token = ctx.Request.Headers.Authorization.ToString().Replace("Bearer ", "");
        var hash = Auth.Hash(token);
        var db = ctx.RequestServices.GetRequiredService<Db>();
        var session = token.Length == 0 ? null : await db.Sessions.FirstOrDefaultAsync(s => s.TokenHash == hash && s.Expires > DateTime.UtcNow);
        if (session is null) { ctx.Response.StatusCode = 401; return; }
        ctx.RequestServices.GetRequiredService<CurrentUser>().Id = session.UserId;
    }
    await next();
});

app.UseRateLimiter();

app.MapGet("/healthz", () => "ok");
app.MapPost("/api/auth/register", async (Creds c, Db db) =>
{
    var email = c.Email.Trim().ToLowerInvariant();
    if (!email.Contains('@') || c.Password.Length < 8) return Results.Problem("Use a valid email and a password of at least 8 characters.", statusCode: 400);
    if (await db.Users.AnyAsync(u => u.Email == email)) return Results.Problem("That email is already registered.", statusCode: 409);
    var first = !await db.Users.AnyAsync();
    var salt = RandomNumberGenerator.GetBytes(16);
    var user = new User { Email = email, Salt = Convert.ToBase64String(salt), PasswordHash = Auth.Password(c.Password, salt) };
    db.Users.Add(user);
    await db.SaveChangesAsync();
    if (first) foreach (var table in new[] { "Meals", "Logs", "Lifts", "Supplements" }) await db.Database.ExecuteSqlRawAsync($"UPDATE {table} SET UserId = {user.Id} WHERE UserId = 0");
    return Results.Ok(await Auth.Start(db, user));
}).RequireRateLimiting("auth");
app.MapPost("/api/auth/login", async (Creds c, Db db) =>
{
    var email = c.Email.Trim().ToLowerInvariant();
    var user = await db.Users.FirstOrDefaultAsync(u => u.Email == email);
    var ok = user is not null && CryptographicOperations.FixedTimeEquals(Convert.FromBase64String(user.PasswordHash), Convert.FromBase64String(Auth.Password(c.Password, Convert.FromBase64String(user.Salt))));
    return ok ? Results.Ok(await Auth.Start(db, user!)) : Results.Problem("Wrong email or password.", statusCode: 401);
}).RequireRateLimiting("auth");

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
    var prompt = task + " Every value must be a number, using 0 for anything not shown. Use grams for macros and fiber, mg for sodium, iron, calcium, potassium and vitaminC. Reply as JSON: {\"name\":string,\"serving\":string,\"calories\":number,\"protein\":number,\"carbs\":number,\"fat\":number,\"fiber\":number,\"sodium\":number,\"iron\":number,\"calcium\":number,\"vitaminC\":number,\"potassium\":number,\"confidence\":\"high|medium|low\"}";
    var url = model.StartsWith("gemini")
        ? "https://generativelanguage.googleapis.com/v1beta/openai/chat/completions"
        : (cfg["OpenAI:Url"] ?? "https://api.openai.com/v1/chat/completions");
    try
    {
        var client = http.CreateClient();
        client.Timeout = TimeSpan.FromSeconds(45);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", key);
        var payload = new
        {
            model,
            reasoning_effort = "low",
            response_format = new { type = "json_object" },
            messages = new[] { new { role = "user", content = new object[] {
                new { type = "text", text = prompt },
                new { type = "image_url", image_url = new { url = $"data:{image.ContentType};base64,{Convert.ToBase64String(ms.ToArray())}" } } } } }
        };
        var res = await client.PostAsJsonAsync(url, payload);
        for (var attempt = 0; attempt < 2 && (int)res.StatusCode is 429 or 500 or 503; attempt++)
        {
            await Task.Delay(2000 * (attempt + 1));
            res = await client.PostAsJsonAsync(url, payload);
        }
        if (!res.IsSuccessStatusCode)
        {
            var why = await res.Content.ReadAsStringAsync();
            Console.WriteLine(why);
            return Results.Problem($"AI error {(int)res.StatusCode} from {model}: {why[..Math.Min(why.Length, 300)]}", statusCode: 502);
        }
        var body = await res.Content.ReadFromJsonAsync<JsonElement>();
        var json = body.GetProperty("choices")[0].GetProperty("message").GetProperty("content").GetString()!;
        json = json[json.IndexOf('{')..(json.LastIndexOf('}') + 1)];
        using var doc = JsonDocument.Parse(json);
        var r = doc.RootElement;
        double Num(string k) => r.TryGetProperty(k, out var v)
            ? v.ValueKind == JsonValueKind.Number ? v.GetDouble()
              : v.ValueKind == JsonValueKind.String && double.TryParse(v.GetString(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var d) ? d : 0
            : 0;
        string Str(string k, string fallback) => r.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? fallback : fallback;
        return Results.Ok(new Estimate(Str("name", "Scanned food"), Str("serving", "1 serving"), Num("calories"), Num("protein"), Num("carbs"), Num("fat"), Str("confidence", "medium"),
            Num("fiber"), Num("sodium"), Num("iron"), Num("calcium"), Num("vitaminC"), Num("potassium")));
    }
    catch (Exception e)
    {
        Console.WriteLine(e);
        return Results.Problem($"Scan failed: {e.Message}", statusCode: 502);
    }
}).DisableAntiforgery().RequireRateLimiting("ai");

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
    var own = await db.Meals.FirstOrDefaultAsync(m => m.Id == id);
    if (own is null) return Results.NotFound();
    meal.Id = id;
    meal.UserId = own.UserId;
    db.Entry(own).CurrentValues.SetValues(meal);
    await db.SaveChangesAsync();
    return Results.Ok(meal);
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
app.MapGet("/api/foods", async (string q, IHttpClientFactory http, IConfiguration cfg, Microsoft.Extensions.Caching.Memory.IMemoryCache cache) =>
{
    q = q.Trim();
    if (q.Length < 2) return Results.Ok(new List<Estimate>());
    var cacheKey = "foods:" + q.ToLowerInvariant();
    if (cache.TryGetValue(cacheKey, out List<Estimate>? cached)) return Results.Ok(cached);
    var client = http.CreateClient();
    client.Timeout = TimeSpan.FromSeconds(12);
    client.DefaultRequestHeaders.UserAgent.ParseAdd("MealLens/1.0");
    var found = new List<Estimate>();
    try
    {
        var key = cfg["Usda:Key"] ?? "DEMO_KEY";
        var res = await client.GetAsync($"https://api.nal.usda.gov/fdc/v1/foods/search?query={Uri.EscapeDataString(q)}&pageSize=12&dataType=Foundation,SR%20Legacy,Branded&api_key={key}");
        if (res.IsSuccessStatusCode)
        {
            var body = await res.Content.ReadFromJsonAsync<JsonElement>();
            foreach (var f in body.GetProperty("foods").EnumerateArray())
            {
                double N(int id)
                {
                    foreach (var n in f.GetProperty("foodNutrients").EnumerateArray())
                        if (n.TryGetProperty("nutrientId", out var i) && i.GetInt32() == id && n.TryGetProperty("value", out var v) && v.ValueKind == JsonValueKind.Number) return v.GetDouble();
                    return 0;
                }
                double grams = 100;
                if (f.TryGetProperty("servingSize", out var ss) && ss.ValueKind == JsonValueKind.Number && ss.GetDouble() > 0
                    && f.TryGetProperty("servingSizeUnit", out var su) && su.GetString()?.ToLowerInvariant() is "g" or "ml") grams = ss.GetDouble();
                var k = grams / 100;
                var kcal = N(1008) > 0 ? N(1008) : N(2047) > 0 ? N(2047) : N(2048);
                var brand = f.TryGetProperty("brandOwner", out var b) ? b.GetString() : null;
                var name = f.GetProperty("description").GetString() ?? q;
                found.Add(new Estimate(brand is null ? name : $"{name} ({brand})", $"{grams:0} g", kcal * k, N(1003) * k, N(1005) * k, N(1004) * k, "USDA database",
                    N(1079) * k, N(1093) * k, N(1089) * k, N(1087) * k, N(1162) * k, N(1092) * k));
            }
        }
    }
    catch { }
    if (found.Count == 0)
    {
        try
        {
            var res = await client.GetAsync($"https://world.openfoodfacts.org/cgi/search.pl?search_terms={Uri.EscapeDataString(q)}&search_simple=1&action=process&json=1&page_size=10&fields=product_name,serving_size,nutriments");
            if (res.IsSuccessStatusCode)
            {
                var body = await res.Content.ReadFromJsonAsync<JsonElement>();
                foreach (var p in body.GetProperty("products").EnumerateArray())
                {
                    if (!p.TryGetProperty("nutriments", out var n) || !p.TryGetProperty("product_name", out var pn) || string.IsNullOrWhiteSpace(pn.GetString())) continue;
                    var per = n.TryGetProperty("energy-kcal_serving", out _) ? "_serving" : "_100g";
                    double G(string key, double scale = 1) => n.TryGetProperty(key + per, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDouble() * scale : 0;
                    found.Add(new Estimate(pn.GetString()!, per == "_100g" ? "100 g" : p.TryGetProperty("serving_size", out var s) ? s.ToString() : "1 serving", G("energy-kcal"), G("proteins"), G("carbohydrates"), G("fat"),
                        "Open Food Facts", G("fiber"), G("sodium", 1000), G("iron", 1000), G("calcium", 1000), G("vitamin-c", 1000), G("potassium", 1000)));
                }
            }
        }
        catch { }
    }
    var list = found.Where(e => e.Calories > 0).Take(10).ToList();
    if (list.Count > 0) cache.Set(cacheKey, list, TimeSpan.FromMinutes(10));
    return Results.Ok(list);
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
app.MapGet("/api/routines", (Db db) => db.Routines.OrderBy(r => r.Split).ThenBy(r => r.Id).ToListAsync());
app.MapPost("/api/routines", async (RoutineExercise r, Db db) => { r.Id = 0; db.Routines.Add(r); await db.SaveChangesAsync(); return r; });
app.MapPut("/api/routines/{id:int}", async (int id, RoutineExercise r, Db db) =>
{
    var own = await db.Routines.FirstOrDefaultAsync(x => x.Id == id);
    if (own is null) return Results.NotFound();
    own.Weight = r.Weight; own.Sets = r.Sets; own.Reps = r.Reps;
    await db.SaveChangesAsync();
    return Results.Ok(own);
});
app.MapDelete("/api/routines/{id:int}", async (int id, Db db) => { await db.Routines.Where(x => x.Id == id).ExecuteDeleteAsync(); return Results.NoContent(); });
app.MapPost("/api/routines/{split}/complete", async (string split, DateOnly date, Db db) =>
{
    var items = await db.Routines.Where(r => r.Split == split).ToListAsync();
    if (items.Count == 0) return Results.Problem("Save at least one exercise for this split first.", statusCode: 400);
    await db.Lifts.Where(l => l.Date == date && l.Split == split).ExecuteDeleteAsync();
    foreach (var r in items) db.Lifts.Add(new Lift { Date = date, Split = split, Exercise = r.Exercise, Weight = r.Weight, Sets = r.Sets, Reps = r.Reps });
    await db.SaveChangesAsync();
    return Results.Ok(items.Count);
});
app.MapDelete("/api/routines/{split}/complete", async (string split, DateOnly date, Db db) => { await db.Lifts.Where(l => l.Date == date && l.Split == split).ExecuteDeleteAsync(); return Results.NoContent(); });
app.MapDelete("/api/account", async (Db db, CurrentUser me) =>
{
    await db.Meals.ExecuteDeleteAsync();
    await db.Logs.ExecuteDeleteAsync();
    await db.Lifts.ExecuteDeleteAsync();
    await db.Supplements.ExecuteDeleteAsync();
    await db.Routines.ExecuteDeleteAsync();
    await db.SavedFoods.ExecuteDeleteAsync();
    await db.Sessions.Where(s => s.UserId == me.Id).ExecuteDeleteAsync();
    await db.Users.Where(u => u.Id == me.Id).ExecuteDeleteAsync();
    return Results.NoContent();
});
app.MapGet("/api/myfoods", (Db db) => db.SavedFoods.OrderBy(f => f.Name).ToListAsync());
app.MapPost("/api/myfoods", async (SavedFood f, Db db) =>
{
    if (string.IsNullOrWhiteSpace(f.Name)) return Results.Problem("Give the food a name.", statusCode: 400);
    f.Id = 0;
    db.SavedFoods.Add(f);
    await db.SaveChangesAsync();
    return Results.Ok(f);
});
app.MapDelete("/api/myfoods/{id:int}", async (int id, Db db) => { await db.SavedFoods.Where(f => f.Id == id).ExecuteDeleteAsync(); return Results.NoContent(); });
app.MapPost("/api/myfoods/{id:int}/add", async (int id, DateOnly date, Db db) =>
{
    var f = await db.SavedFoods.FirstOrDefaultAsync(x => x.Id == id);
    if (f is null) return Results.NotFound();
    db.Meals.Add(new Meal { Date = date, Name = f.Name, Calories = f.Calories, Protein = f.Protein, Carbs = f.Carbs, Fat = f.Fat, Fiber = f.Fiber, Sodium = f.Sodium, Iron = f.Iron, Calcium = f.Calcium, VitaminC = f.VitaminC, Potassium = f.Potassium });
    await db.SaveChangesAsync();
    return Results.NoContent();
});
app.MapGet("/api/gymdays", (Db db) => db.Lifts.Select(l => l.Date).Distinct().OrderBy(d => d).ToListAsync());
app.MapGet("/api/lifts", (Db db) => db.Lifts.OrderBy(l => l.Date).ThenBy(l => l.Id).ToListAsync());
app.MapPost("/api/lifts", async (Lift lift, Db db) => { lift.Id = 0; db.Lifts.Add(lift); await db.SaveChangesAsync(); return lift; });
app.MapDelete("/api/lifts/{id:int}", async (int id, Db db) => { await db.Lifts.Where(l => l.Id == id).ExecuteDeleteAsync(); return Results.NoContent(); });
app.Run();

public partial class Program { }

record Estimate(string Name, string Serving, double Calories, double Protein, double Carbs, double Fat, string Confidence, double Fiber, double Sodium, double Iron, double Calcium, double VitaminC, double Potassium);
class Meal : IOwned
{
    public int UserId { get; set; }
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
interface IOwned { int UserId { get; set; } }
record Creds(string Email, string Password);
class CurrentUser { public int Id; }
class User { public int Id { get; set; } public string Email { get; set; } = ""; public string PasswordHash { get; set; } = ""; public string Salt { get; set; } = ""; }
class Session { public int Id { get; set; } public int UserId { get; set; } public string TokenHash { get; set; } = ""; public DateTime Expires { get; set; } }
static class Auth
{
    public static string Hash(string s) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(s)));
    public static string Password(string p, byte[] salt) => Convert.ToBase64String(Rfc2898DeriveBytes.Pbkdf2(p, salt, 100_000, HashAlgorithmName.SHA256, 32));
    public static async Task<object> Start(Db db, User user)
    {
        var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        db.Sessions.Add(new Session { UserId = user.Id, TokenHash = Hash(token), Expires = DateTime.UtcNow.AddDays(30) });
        await db.SaveChangesAsync();
        return new { token, email = user.Email };
    }
}
class Db(DbContextOptions<Db> o, CurrentUser me) : DbContext(o) {
    int UserId => me.Id;
    public DbSet<User> Users => Set<User>();
    public DbSet<Session> Sessions => Set<Session>();
    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<Meal>().HasQueryFilter(x => x.UserId == UserId);
        b.Entity<Log>().HasQueryFilter(x => x.UserId == UserId);
        b.Entity<Lift>().HasQueryFilter(x => x.UserId == UserId);
        b.Entity<Supplement>().HasQueryFilter(x => x.UserId == UserId);
        b.Entity<RoutineExercise>().HasQueryFilter(x => x.UserId == UserId);
        b.Entity<SavedFood>().HasQueryFilter(x => x.UserId == UserId);
    }
    public override Task<int> SaveChangesAsync(CancellationToken ct = default)
    {
        foreach (var e in ChangeTracker.Entries<IOwned>().Where(e => e.State == EntityState.Added)) e.Entity.UserId = UserId;
        return base.SaveChangesAsync(ct);
    } public DbSet<Meal> Meals => Set<Meal>(); public DbSet<Supplement> Supplements => Set<Supplement>(); public DbSet<Log> Logs => Set<Log>(); public DbSet<Lift> Lifts => Set<Lift>(); public DbSet<RoutineExercise> Routines => Set<RoutineExercise>(); public DbSet<SavedFood> SavedFoods => Set<SavedFood>(); }
class SavedFood : IOwned { public int Id { get; set; } public int UserId { get; set; } public string Name { get; set; } = ""; public double Calories { get; set; } public double Protein { get; set; } public double Carbs { get; set; } public double Fat { get; set; } public double Fiber { get; set; } public double Sodium { get; set; } public double Iron { get; set; } public double Calcium { get; set; } public double VitaminC { get; set; } public double Potassium { get; set; } }
class RoutineExercise : IOwned { public int Id { get; set; } public int UserId { get; set; } public string Split { get; set; } = ""; public string Exercise { get; set; } = ""; public double Weight { get; set; } public int Sets { get; set; } public int Reps { get; set; } }
class Lift : IOwned { public int UserId { get; set; } public int Id { get; set; } public DateOnly Date { get; set; } public string Split { get; set; } = ""; public string Exercise { get; set; } = ""; public double Weight { get; set; } public int Sets { get; set; } public int Reps { get; set; } }
class Log : IOwned { public int UserId { get; set; } public int Id { get; set; } public DateOnly Date { get; set; } public string Kind { get; set; } = ""; public double Value { get; set; } }
class Supplement : IOwned { public int UserId { get; set; } public int Id { get; set; } public DateOnly Date { get; set; } public string Name { get; set; } = ""; }
