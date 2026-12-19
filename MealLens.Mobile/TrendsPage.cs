namespace MealLens.Mobile;

public class TrendsPage : ContentView, IShown
{
    readonly Grid week = new() { ColumnSpacing = 8, HeightRequest = 190 };
    readonly VerticalStackLayout nutrients = new() { Spacing = 12 };

    public TrendsPage()
    {
        BackgroundColor = Ui.Bg;
        Content = new ScrollView
        {
            Content = new VerticalStackLayout
            {
                Padding = new Thickness(20, 20, 20, 110), Spacing = 14,
                Children = { Ui.Title("Trends"), Ui.Card(new VerticalStackLayout { Spacing = 10, Children = { Ui.Heading("Last 7 days"), week } }), Ui.Card(nutrients), Ui.Card(Supplement()) }
            }
        };
    }

    VerticalStackLayout Supplement()
    {
        string[] names = { "Fiber (g)", "Potassium (mg)", "Calcium (mg)", "Iron (mg)", "Vitamin C (mg)", "Sodium (mg)" };
        var name = new Entry { Text = "Supplement" };
        var fields = names.Select(n => new Entry { Placeholder = n, Keyboard = Keyboard.Numeric }).ToArray();
        double N(int i) => double.TryParse(fields[i].Text, out var v) ? v : 0;
        var box = new VerticalStackLayout { Spacing = 8, Children = { Ui.Heading("Add nutrients manually"), name } };
        foreach (var f in fields) box.Add(f);
        box.Add(Ui.Pill("Add to today", async () =>
        {
            await Api.AddMealAsync(new { date = Api.Day, name = name.Text, calories = 0, protein = 0, carbs = 0, fat = 0, fiber = N(0), potassium = N(1), calcium = N(2), iron = N(3), vitaminC = N(4), sodium = N(5) });
            foreach (var f in fields) f.Text = "";
            await Shown();
        }, true));
        return box;
    }

    public async Task Shown()
    {
        try
        {
            var calories = Goals.For(Goals.Load()).Calories;
            BuildWeek(await Api.StatsAsync(), calories);
            BuildNutrients(await Api.MealsAsync(), calories);
        }
        catch { nutrients.Children.Clear(); nutrients.Add(new Label { Text = "Can't reach the server. Is the API running?", TextColor = Colors.Gray }); }
    }

    void BuildWeek(List<Stat> stats, int goal)
    {
        week.Children.Clear();
        week.ColumnDefinitions.Clear();
        var max = Math.Max(goal, stats.Select(s => s.Calories).DefaultIfEmpty(0).Max());
        for (var i = 0; i < 7; i++)
        {
            week.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
            var day = DateTime.Today.AddDays(i - 6);
            var cal = stats.FirstOrDefault(s => s.Date == day.ToString("yyyy-MM-dd"))?.Calories ?? 0;
            var bar = new BoxView { Color = Ui.Ink, CornerRadius = 8, HeightRequest = 4, VerticalOptions = LayoutOptions.End };
            var col = new Grid { RowDefinitions = { new RowDefinition(GridLength.Star), new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Auto) } };
            col.Add(bar, 0, 0);
            col.Add(new Label { Text = $"{cal:N0}", FontSize = 10, HorizontalOptions = LayoutOptions.Center }, 0, 1);
            col.Add(new Label { Text = day.ToString("ddd")[..1], FontSize = 12, TextColor = Colors.Gray, HorizontalOptions = LayoutOptions.Center }, 0, 2);
            week.Add(col, i);
            var height = Math.Max(4, cal / max * 120);
            new Animation(v => bar.HeightRequest = v, 4, height).Commit(bar, "grow" + i, 16, 700, Easing.SpringOut);
        }
    }

    void BuildNutrients(List<Meal> meals, int goal)
    {
        var female = Goals.Load()?.Sex == -161;
        var rows = new (string Name, double Total, double Target, string Unit, string Foods, bool Limit)[]
        {
            ("Fiber", meals.Sum(m => m.Fiber), Math.Round(goal * .014), "g", "beans, oats, berries", false),
            ("Potassium", meals.Sum(m => m.Potassium), 4700, "mg", "potatoes, bananas, coconut water", false),
            ("Calcium", meals.Sum(m => m.Calcium), 1000, "mg", "dairy, tofu, fortified milk", false),
            ("Iron", meals.Sum(m => m.Iron), female ? 18 : 8, "mg", "lentils, spinach, red meat", false),
            ("Vitamin C", meals.Sum(m => m.VitaminC), 90, "mg", "citrus, peppers, strawberries", false),
            ("Sodium (limit)", meals.Sum(m => m.Sodium), 2300, "mg", "", true)
        };
        nutrients.Children.Clear();
        nutrients.Add(Ui.Heading("Nutrients today"));
        foreach (var (name, total, target, unit, foods, limit) in rows)
        {
            var ratio = total / target;
            var color = (limit ? ratio > 1 : ratio < .5) ? "#d9534f" : !limit && ratio < .9 ? "#d99a2b" : "#2e8b57";
            var fill = new BoxView { Color = Color.FromArgb(color), CornerRadius = 5, HeightRequest = 10, AnchorX = 0, ScaleX = 0 };
            var bar = new Grid { Children = { new BoxView { Color = Color.FromArgb("#EFEFEC"), CornerRadius = 5, HeightRequest = 10 }, fill } };
            var head = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) } };
            head.Add(new Label { Text = name }, 0);
            head.Add(new Label { Text = $"{total:N0} / {target:N0} {unit}", FontFamily = "BricolageBold" }, 1);
            var box = new VerticalStackLayout { Spacing = 4, Children = { head, bar } };
            if (!limit && ratio < .9) box.Add(new Label { Text = "Try " + foods, FontSize = 12, TextColor = Colors.Gray });
            nutrients.Add(box);
            _ = fill.ScaleXTo(Math.Min(1, ratio), 700, Easing.CubicOut);
        }
        nutrients.Add(new Label { Text = "Estimates from your logged food. Food first: one low day doesn't mean you need a supplement.", FontSize = 12, TextColor = Colors.Gray });
    }
}
