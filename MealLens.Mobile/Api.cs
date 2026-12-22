using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Net.Http.Json;
using System.Text.Json.Serialization;

namespace MealLens.Mobile;

public record Log(string Date, string Kind, double Value);
public record Lift(int Id, string Date, string Split, string Exercise, double Weight, int Sets, int Reps);
public record Stat(string Date, double Calories);
public record Found(string Code, [property: JsonPropertyName("product_name")] string? Name);
public record SavedFood(int Id, string Name, double Calories, double Protein, double Carbs, double Fat);
public record Routine(int Id, string Split, string Exercise, double Weight, int Sets, int Reps);
public record Meal(int Id, string Name, double Calories, double Protein, double Carbs, double Fat, double Fiber, double Sodium, double Iron, double Calcium, double VitaminC, double Potassium);

public record Estimate(string Name, string Serving, double Calories, double Protein, double Carbs, double Fat, string Confidence,
    double Fiber, double Sodium, double Iron, double Calcium, double VitaminC, double Potassium)
{
    public object ToMeal(string date, double p) => new
    {
        date, name = Name, calories = Calories * p, protein = Protein * p, carbs = Carbs * p, fat = Fat * p,
        fiber = Fiber * p, sodium = Sodium * p, iron = Iron * p, calcium = Calcium * p, vitaminC = VitaminC * p, potassium = Potassium * p
    };
}

public static class Api
{
    // The iOS simulator shares your Mac's network. A real phone needs the hosted address instead.
#if DEBUG
    const string BaseUrl = "http://localhost:5080";   // simulator talking to your Mac
#else
    const string BaseUrl = "https://YOUR-API.azurewebsites.net";   // replace with your hosted API
#endif
    public static Action? SignedOut;
    static readonly HttpClient Http = new(new AuthHandler(new HttpClientHandler())) { BaseAddress = new Uri(BaseUrl), Timeout = TimeSpan.FromSeconds(90) };
    public static string Day = DateTime.Now.ToString("yyyy-MM-dd");

    public static async Task<List<Meal>> MealsAsync() => await Http.GetFromJsonAsync<List<Meal>>($"/api/meals?date={Day}") ?? new();
    public static async Task DeleteAsync(int id) => (await Http.DeleteAsync($"/api/meals/{id}")).EnsureSuccessStatusCode();
    public static async Task SaveAsync(Estimate e, double portion) => (await Http.PostAsJsonAsync("/api/meals", e.ToMeal(Day, portion))).EnsureSuccessStatusCode();

    public static async Task<double> LogAsync(string kind) => (await Http.GetFromJsonAsync<List<Log>>($"/api/logs?kind={kind}"))?.FirstOrDefault(l => l.Date == Day)?.Value ?? 0;
    public static Task SetLogAsync(string kind, double v) => Http.PostAsync($"/api/logs?date={Day}&kind={kind}&value={v.ToString(CultureInfo.InvariantCulture)}", null);
    public static async Task<List<Lift>> LiftsAsync() => await Http.GetFromJsonAsync<List<Lift>>("/api/lifts") ?? new();
    public static Task AddLiftAsync(object lift) => Http.PostAsJsonAsync("/api/lifts", lift);
    public static Task DeleteLiftAsync(int id) => Http.DeleteAsync($"/api/lifts/{id}");
    public static Task AddMealAsync(object meal) => Http.PostAsJsonAsync("/api/meals", meal);

    public static async Task SignInAsync(bool register, string email, string password)
    {
        var res = await Http.PostAsJsonAsync("/api/auth/" + (register ? "register" : "login"), new { email, password });
        var body = await res.Content.ReadAsStringAsync();
        if (!res.IsSuccessStatusCode)
        {
            string? why = null;
            try { why = JsonDocument.Parse(body).RootElement.GetProperty("detail").GetString(); } catch { }
            throw new Exception(why ?? "Could not sign in.");
        }
        Preferences.Set("token", JsonDocument.Parse(body).RootElement.GetProperty("token").GetString()!);
    }

    public static async Task<List<Estimate>> FoodsAsync(string q) => await Http.GetFromJsonAsync<List<Estimate>>($"/api/foods?q={Uri.EscapeDataString(q)}") ?? new();
    public static Task DeleteAccountAsync() => Http.DeleteAsync("/api/account");
    public static async Task<List<SavedFood>> MyFoodsAsync() => await Http.GetFromJsonAsync<List<SavedFood>>("/api/myfoods") ?? new();
    public static Task AddMyFoodAsync(int id) => Http.PostAsync($"/api/myfoods/{id}/add?date={Day}", null);
    public static Task DeleteMyFoodAsync(int id) => Http.DeleteAsync($"/api/myfoods/{id}");
    public static Task SaveMyFoodAsync(object food) => Http.PostAsJsonAsync("/api/myfoods", food);
    public static async Task<List<Routine>> RoutinesAsync() => await Http.GetFromJsonAsync<List<Routine>>("/api/routines") ?? new();
    public static Task AddRoutineAsync(object r) => Http.PostAsJsonAsync("/api/routines", r);
    public static Task BumpRoutineAsync(Routine r, double lb) => Http.PutAsJsonAsync($"/api/routines/{r.Id}", new { r.Id, r.Split, r.Exercise, weight = r.Weight + lb, r.Sets, r.Reps });
    public static Task DeleteRoutineAsync(int id) => Http.DeleteAsync($"/api/routines/{id}");
    public static Task CompleteRoutineAsync(string split, bool undo) => undo
        ? Http.DeleteAsync($"/api/routines/{Uri.EscapeDataString(split)}/complete?date={Day}")
        : Http.PostAsync($"/api/routines/{Uri.EscapeDataString(split)}/complete?date={Day}", null);
    public static async Task<List<string>> GymDaysAsync() => await Http.GetFromJsonAsync<List<string>>("/api/gymdays") ?? new();
    public static async Task<List<Stat>> StatsAsync() => await Http.GetFromJsonAsync<List<Stat>>($"/api/stats?end={Day}") ?? new();
    public static async Task<int> StreakAsync() => await Http.GetFromJsonAsync<int>($"/api/streak?today={DateTime.Now:yyyy-MM-dd}");
    public static async Task<List<Found>> SearchAsync(string q) => await Http.GetFromJsonAsync<List<Found>>($"/api/search?q={Uri.EscapeDataString(q)}") ?? new();

    public static async Task<Estimate> BarcodeAsync(string code)
    {
        var res = await Http.GetAsync($"/api/barcode/{code}");
        if (!res.IsSuccessStatusCode) throw new Exception("No product found for that code.");
        return (await res.Content.ReadFromJsonAsync<Estimate>())!;
    }

    public static async Task<Estimate> AnalyzeAsync(FileResult photo, string mode)
    {
        using var form = new MultipartFormDataContent();
        await using var stream = await photo.OpenReadAsync();
        var file = new StreamContent(stream);
        file.Headers.ContentType = new MediaTypeHeaderValue(photo.ContentType ?? "image/jpeg");
        form.Add(file, "image", photo.FileName);
        var res = await Http.PostAsync($"/api/analyze?mode={mode}", form);
        if (!res.IsSuccessStatusCode)
        {
            var text = await res.Content.ReadAsStringAsync();
            throw new Exception(text.Length > 220 ? text[..220] : text);
        }
        return (await res.Content.ReadFromJsonAsync<Estimate>())!;
    }
}

class AuthHandler(HttpMessageHandler inner) : DelegatingHandler(inner)
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage req, CancellationToken ct)
    {
        var token = Preferences.Get("token", "");
        if (token.Length > 0) req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var res = await base.SendAsync(req, ct);
        if (res.StatusCode == HttpStatusCode.Unauthorized && !req.RequestUri!.AbsolutePath.StartsWith("/api/auth")) { Preferences.Remove("token"); Api.SignedOut?.Invoke(); }
        return res;
    }
}
