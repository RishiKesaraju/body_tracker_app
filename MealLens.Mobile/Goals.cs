using System.Text.Json;
using Microsoft.Maui.Controls.Shapes;

namespace MealLens.Mobile;

public record Profile(double Weight, string WUnit, double Height, string HUnit, int Age, int Sex, double Activity, int Aim);
public record Targets(int Calories, int Protein, int Carbs, int Fat, int Water);

public static class Goals
{
    public static Profile? Load() => Preferences.Get("profile", "") is { Length: > 0 } s ? JsonSerializer.Deserialize<Profile>(s) : null;
    public static void Save(Profile p) => Preferences.Set("profile", JsonSerializer.Serialize(p));

    public static Targets For(Profile? p)
    {
        if (p is null) return new(2000, 120, 250, 65, 80);
        var lb = p.WUnit == "lb" ? p.Weight : p.Weight * 2.20462;
        var cm = p.HUnit == "in" ? p.Height * 2.54 : p.Height;
        var cal = Math.Max(1500, (int)(Math.Round(((10 * lb / 2.20462 + 6.25 * cm - 5 * p.Age + p.Sex) * p.Activity + p.Aim) / 10) * 10));
        var protein = (int)Math.Round(lb * 0.8);
        var fat = (int)Math.Round(cal * 0.25 / 9);
        return new(cal, protein, Math.Max(0, (int)Math.Round((cal - protein * 4 - fat * 9) / 4.0)), fat, (int)Math.Round(lb / 2));
    }
}

public interface IShown { Task Shown(); }

public static class Ui
{
    public static Action<string>? Navigate;
    public static Task<bool> Alert(string title, string message, string accept, string cancel) => Application.Current!.Windows[0].Page!.DisplayAlert(title, message, accept, cancel);
    public static readonly Color Bg = Color.FromArgb("#F7F7F5"), Ink = Color.FromArgb("#141414"), Green = Color.FromArgb("#2e8b57");
    public static Border Card(View content, double radius = 24) => new() { StrokeShape = new RoundRectangle { CornerRadius = radius }, Stroke = Colors.Transparent, BackgroundColor = Colors.White, Padding = 16, Content = content, Shadow = new Shadow { Brush = Brush.Black, Opacity = .07f, Radius = 14, Offset = new Point(0, 5) } };
    public static Label Title(string text) => new() { Text = text, FontSize = 30, FontFamily = "BricolageDisplay" };
    public static Label Heading(string text) => new() { Text = text, FontSize = 18, FontFamily = "BricolageBold" };
    public static Button Pill(string text, Func<Task> click, bool dark = false)
    {
        var b = new Button { Text = text, CornerRadius = 20, BorderWidth = 1, BorderColor = Color.FromArgb("#E8E8E4"), BackgroundColor = dark ? Ink : Colors.White, TextColor = dark ? Colors.White : Ink };
        b.Clicked += async (_, _) => await click();
        return b;
    }
}
