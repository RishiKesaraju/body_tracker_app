using Microsoft.Maui.Controls.Shapes;

namespace MealLens.Mobile;

public class RingDrawable : IDrawable
{
    public double Progress;
    public Color Color = Ui.Ink;
    public float Stroke = 14;

    public void Draw(ICanvas canvas, RectF r)
    {
        var pad = Stroke / 2 + 2;
        var (x, y, w, h) = (r.X + pad, r.Y + pad, r.Width - pad * 2, r.Height - pad * 2);
        canvas.StrokeSize = Stroke;
        canvas.StrokeLineCap = LineCap.Round;
        canvas.StrokeColor = Color.FromArgb("#E6E6E1");
        canvas.DrawEllipse(x, y, w, h);
        if (Progress <= 0.001) return;
        canvas.StrokeColor = Color;
        canvas.DrawArc(x, y, w, h, 90, 90 - (float)(359 * Math.Min(1, Progress)), true, false);
    }
}

public class TodayPage : ContentView, IShown
{
    static readonly (string Label, string Color)[] Macro = { ("Protein", "#d9534f"), ("Carbs", "#d99a2b"), ("Fat", "#4a7dbd") };
    static readonly string[] CheckNames = { "Water", "Protein", "Calories on track", "Gym" };
    readonly RingDrawable ring = new();
    readonly GraphicsView ringView = new() { HeightRequest = 130, WidthRequest = 130 };
    readonly Label left = new() { FontSize = 48, FontFamily = "BricolageDisplay" };
    readonly Label sub = new() { TextColor = Colors.Gray };
    readonly Label streak = new() { TextColor = Colors.Gray, VerticalOptions = LayoutOptions.End };
    readonly Label goalText = new() { TextColor = Colors.Gray, FontSize = 13 };
    readonly Grid strip = new() { ColumnSpacing = 2 };
    readonly RingDrawable[] tileRings = new RingDrawable[3];
    readonly GraphicsView[] tileViews = new GraphicsView[3];
    readonly Label[] tileAmount = new Label[3], tileLabel = new Label[3], checkDetail = new Label[4], checkMark = new Label[4];
    readonly Border[] checkDot = new Border[4];
    readonly VerticalStackLayout list = new() { Spacing = 8 };
    readonly VerticalStackLayout myFoods = new() { Spacing = 8 };

    public TodayPage()
    {
        BackgroundColor = Ui.Bg;
        for (var i = 0; i < 7; i++) strip.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
        ringView.Drawable = ring;
        var top = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) } };
        top.Add(new VerticalStackLayout { Spacing = 2, Children = { left, sub, goalText } }, 0);
        top.Add(ringView, 1);

        var tiles = new Grid { ColumnSpacing = 10, ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Star) } };
        for (var i = 0; i < 3; i++)
        {
            tileRings[i] = new RingDrawable { Color = Color.FromArgb(Macro[i].Color), Stroke = 9 };
            tileViews[i] = new GraphicsView { Drawable = tileRings[i], HeightRequest = 56, WidthRequest = 56 };
            tileAmount[i] = new Label { FontSize = 22, FontFamily = "BricolageBold" };
            tileLabel[i] = new Label { FontSize = 12, TextColor = Colors.Gray };
            tiles.Add(Ui.Card(new VerticalStackLayout { Spacing = 2, Children = { tileAmount[i], tileLabel[i], tileViews[i] } }, 20), i);
        }

        var checks = new VerticalStackLayout { Spacing = 10, Children = { Ui.Heading("Today's checklist") } };
        for (var i = 0; i < 4; i++)
        {
            checkMark[i] = new Label { HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center, TextColor = Colors.White };
            checkDot[i] = new Border { WidthRequest = 26, HeightRequest = 26, StrokeShape = new RoundRectangle { CornerRadius = 13 }, Stroke = Color.FromArgb("#D5D5CF"), Content = checkMark[i] };
            checkDetail[i] = new Label { TextColor = Colors.Gray, HorizontalOptions = LayoutOptions.End };
            var row = new Grid { ColumnSpacing = 10, ColumnDefinitions = { new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) } };
            row.Add(checkDot[i], 0);
            row.Add(new Label { Text = CheckNames[i], VerticalOptions = LayoutOptions.Center }, 1);
            row.Add(checkDetail[i], 2);
            checks.Add(row);
        }
        checks.Add(new FlexLayout { Wrap = Microsoft.Maui.Layouts.FlexWrap.Wrap, Children =
        {
            Margin(Ui.Pill("+8 oz", () => Drink(8))), Margin(Ui.Pill("Coconut water", Coconut)), Margin(Ui.Pill("-8 oz", () => Drink(-8))), Margin(Ui.Pill("Rest day", Rest))
        } });

        Content = new ScrollView
        {
            Content = new VerticalStackLayout
            {
                Padding = new Thickness(20, 20, 20, 110), Spacing = 14,
                Children = { new HorizontalStackLayout { Spacing = 12, Children = { Ui.Title("MealLens"), streak } }, strip, Ui.Card(top), tiles, Ui.Card(checks), myFoods, Ui.Heading("Logged meals (tap to delete)"), list }
            }
        };
    }

    static View Margin(Button b) { b.Margin = new Thickness(0, 4, 6, 4); return b; }

    public Task Shown() => RefreshAsync();

    void BuildStrip()
    {
        strip.Children.Clear();
        for (var i = 0; i < 7; i++)
        {
            var d = DateTime.Today.AddDays(i - 6);
            var key = d.ToString("yyyy-MM-dd");
            var b = new Button { Text = d.ToString("ddd")[..1] + "\n" + d.Day.ToString("00"), CornerRadius = 18, Padding = 4, FontSize = 14, TextColor = Ui.Ink, BackgroundColor = key == Api.Day ? Colors.White : Colors.Transparent };
            b.Clicked += async (_, _) => { Api.Day = key; await RefreshAsync(); };
            strip.Add(b, i);
        }
    }

    void Animate(RingDrawable d, GraphicsView v, double to, string name) =>
        new Animation(x => { d.Progress = x; v.Invalidate(); }, d.Progress, Math.Min(1, to)).Commit(this, name, 16, 900, Easing.CubicOut);

    async Task RefreshAsync()
    {
        try
        {
            BuildStrip();
            var meals = await Api.MealsAsync();
            var saved = await Api.MyFoodsAsync();
            myFoods.Children.Clear();
            if (saved.Count > 0)
            {
                myFoods.Add(Ui.Heading("My foods (tap to add)"));
                var wrap = new FlexLayout { Wrap = Microsoft.Maui.Layouts.FlexWrap.Wrap };
                foreach (var item in saved)
                {
                    var food = item;
                    wrap.Add(Margin(Ui.Pill($"+ {food.Name} · {food.Calories:N0}", async () => { await Api.AddMyFoodAsync(food.Id); HapticFeedback.Default.Perform(HapticFeedbackType.Click); await RefreshAsync(); })));
                }
                myFoods.Add(wrap);
            }
            var t = Goals.For(Goals.Load());
            var oz = await Api.LogAsync("oz");
            var rested = await Api.LogAsync("rest") > 0;
            var lifted = (await Api.LiftsAsync()).Any(l => l.Date == Api.Day);
            var eaten = meals.Sum(m => m.Calories);
            var days = await Api.StreakAsync();
            streak.Text = days > 0 ? $"🔥 {days} day streak" : "";
            left.Text = $"{Math.Abs(t.Calories - eaten):N0}";
            sub.Text = eaten > t.Calories ? "calories over" : "calories left";
            goalText.Text = $"Goal {t.Calories:N0} kcal" + (Goals.Load() is null ? " · set up Me tab" : "");
            Animate(ring, ringView, eaten / t.Calories, "ring");
            double[] have = { meals.Sum(m => m.Protein), meals.Sum(m => m.Carbs), meals.Sum(m => m.Fat) };
            int[] want = { t.Protein, t.Carbs, t.Fat };
            for (var i = 0; i < 3; i++)
            {
                tileAmount[i].Text = $"{Math.Abs(want[i] - have[i]):N0}g";
                tileLabel[i].Text = $"{Macro[i].Label} {(have[i] > want[i] ? "over" : "left")}";
                Animate(tileRings[i], tileViews[i], have[i] / want[i], "tile" + i);
            }
            bool[] done = { oz >= t.Water, have[0] >= t.Protein, Math.Abs(eaten - t.Calories) <= t.Calories * .1, lifted || rested };
            string[] detail = { $"{oz:N0} / {t.Water} oz", $"{have[0]:N0} / {t.Protein} g", $"{eaten:N0} / {t.Calories:N0}", rested ? "rest day" : lifted ? "logged" : "not yet" };
            for (var i = 0; i < 4; i++)
            {
                checkMark[i].Text = done[i] ? "✓" : "";
                checkDot[i].BackgroundColor = done[i] ? Ui.Green : Colors.White;
                checkDetail[i].Text = detail[i];
            }
            list.Children.Clear();
            foreach (var m in meals) list.Add(Row(m));
            if (meals.Count == 0) list.Add(new Label { Text = "Nothing logged yet. Use the Add tab.", TextColor = Colors.Gray });
        }
        catch { sub.Text = "Can't reach the server. Is the API running?"; }
    }

    async Task Drink(double n) { await Api.SetLogAsync("oz", Math.Max(0, await Api.LogAsync("oz") + n)); await RefreshAsync(); }

    async Task Coconut()
    {
        await Api.AddMealAsync(new { date = Api.Day, name = "Coconut water (11 oz)", calories = 60, protein = 2, carbs = 12, fat = 0, sodium = 100, potassium = 650, calcium = 60, vitaminC = 5 });
        await Drink(11);
    }

    async Task Rest() { await Api.SetLogAsync("rest", await Api.LogAsync("rest") > 0 ? 0 : 1); await RefreshAsync(); }

    View Row(Meal m)
    {
        var grid = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) } };
        grid.Add(new Label { Text = m.Name }, 0);
        grid.Add(new Label { Text = $"{m.Calories:N0}", FontFamily = "BricolageBold" }, 1);
        var row = Ui.Card(grid, 16);
        var tap = new TapGestureRecognizer();
        tap.Tapped += async (_, _) =>
        {
            if (!await Ui.Alert("Delete meal?", m.Name, "Delete", "Cancel")) return;
            await Api.DeleteAsync(m.Id);
            await RefreshAsync();
        };
        row.GestureRecognizers.Add(tap);
        return row;
    }
}
