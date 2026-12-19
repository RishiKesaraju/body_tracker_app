namespace MealLens.Mobile;

public class MePage : ContentView
{
    static readonly double[] Levels = { 1.2, 1.375, 1.55, 1.725 };
    static readonly int[] Aims = { -250, 0, 250 };
    readonly Entry weight = new() { Keyboard = Keyboard.Numeric, Placeholder = "Weight" }, height = new() { Keyboard = Keyboard.Numeric, Placeholder = "Total height" }, age = new() { Keyboard = Keyboard.Numeric, Placeholder = "Age (18+)" };
    readonly Picker wUnit = new() { ItemsSource = new[] { "lb", "kg" }, SelectedIndex = 0 }, hUnit = new() { ItemsSource = new[] { "in", "cm" }, SelectedIndex = 0 }, sex = new() { ItemsSource = new[] { "Male", "Female" }, SelectedIndex = 0 };
    readonly Picker activity = new() { ItemsSource = new[] { "Sedentary", "Light (1-3 workouts/week)", "Moderate (3-5 workouts/week)", "Very active (6-7 workouts/week)" }, SelectedIndex = 2 };
    readonly Picker aim = new() { ItemsSource = new[] { "Lose slowly (~0.5 lb/week)", "Maintain", "Build muscle (~0.5 lb/week)" }, SelectedIndex = 1 };
    readonly Label result = new() { FontFamily = "BricolageBold" };

    public MePage()
    {
        BackgroundColor = Ui.Bg;
        if (Goals.Load() is { } p)
        {
            weight.Text = p.Weight.ToString(); height.Text = p.Height.ToString(); age.Text = p.Age.ToString();
            wUnit.SelectedIndex = p.WUnit == "kg" ? 1 : 0; hUnit.SelectedIndex = p.HUnit == "cm" ? 1 : 0; sex.SelectedIndex = p.Sex == 5 ? 0 : 1;
            activity.SelectedIndex = Math.Max(0, Array.IndexOf(Levels, p.Activity)); aim.SelectedIndex = Math.Max(0, Array.IndexOf(Aims, p.Aim));
            Show(p);
        }
        Content = new ScrollView
        {
            Content = new VerticalStackLayout
            {
                Padding = new Thickness(20, 20, 20, 110), Spacing = 12,
                Children = { Ui.Title("My body"), weight, wUnit, height, hUnit, age, sex, activity, aim, Ui.Pill("Save and calculate", SaveAsync, true), result, Ui.Pill("Sign out", () => { Preferences.Remove("token"); Api.SignedOut?.Invoke(); return Task.CompletedTask; }), Ui.Pill("Delete account", DeleteAccountAsync),
                    new Label { Text = "General estimates, not medical advice.", TextColor = Colors.Gray, FontSize = 12 } }
            }
        };
    }

    async Task DeleteAccountAsync()
    {
        if (!await Ui.Alert("Delete account?", "This permanently deletes your account and all your data.", "Delete", "Cancel")) return;
        await Api.DeleteAccountAsync();
        Preferences.Remove("token");
        Preferences.Remove("profile");
        Api.SignedOut?.Invoke();
    }

    void Show(Profile p) { var t = Goals.For(p); result.Text = $"{t.Calories} kcal · protein {t.Protein} g · carbs {t.Carbs} g · fat {t.Fat} g · water {t.Water} oz"; }

    async Task SaveAsync()
    {
        if (!double.TryParse(weight.Text, out var w) || !double.TryParse(height.Text, out var h) || !int.TryParse(age.Text, out var a) || w <= 0 || h <= 0 || a < 18)
        { result.Text = "Enter weight, height and an age of 18 or older."; return; }
        var p = new Profile(w, (string)wUnit.SelectedItem, h, (string)hUnit.SelectedItem, a, sex.SelectedIndex == 0 ? 5 : -161, Levels[activity.SelectedIndex], Aims[aim.SelectedIndex]);
        Goals.Save(p);
        Show(p);
        try { await Api.SetLogAsync("weight", p.WUnit == "kg" ? w : w / 2.20462); } catch { }
    }
}
