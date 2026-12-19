namespace MealLens.Mobile;

public class GymPage : ContentView, IShown
{
    static readonly string[] Splits = { "Push", "Pull", "Legs", "Upper", "Lower" };
    readonly Picker split = new() { ItemsSource = Splits, SelectedIndex = 0 };
    readonly Entry exercise = new() { Placeholder = "Exercise, e.g. Bench press" }, weight = new() { Keyboard = Keyboard.Numeric, Placeholder = "Weight" },
        sets = new() { Keyboard = Keyboard.Numeric, Text = "3" }, reps = new() { Keyboard = Keyboard.Numeric, Text = "8" };
    readonly VerticalStackLayout routineBox = new() { Spacing = 8 };
    readonly Label note = new() { TextColor = Colors.Gray };
    readonly VerticalStackLayout today = new() { Spacing = 8 }, progress = new() { Spacing = 8 };
    static string Unit => Goals.Load()?.WUnit ?? "lb";
    static double Max(Lift l) => l.Weight * (1 + l.Reps / 30.0);
    static string Show(double lb) => (Unit == "kg" ? lb / 2.20462 : lb).ToString("N0");

    public GymPage()
    {
        BackgroundColor = Ui.Bg;
        weight.Placeholder = $"Weight ({Unit})";
        split.SelectedIndexChanged += async (_, _) => await RefreshAsync();
        Content = new ScrollView
        {
            Content = new VerticalStackLayout
            {
                Padding = new Thickness(20, 20, 20, 110), Spacing = 12,
                Children = { Ui.Title("Gym"), split, routineBox, exercise, weight, sets, reps, Ui.Pill("Log exercise", AddAsync, true), Ui.Pill("Save to routine", SaveRoutineAsync), note,
                    Ui.Heading("Today"), today, Ui.Heading("Strength progress"), progress }
            }
        };
    }

    public Task Shown() => RefreshAsync();

    async Task AddAsync()
    {
        if (string.IsNullOrWhiteSpace(exercise.Text) || !double.TryParse(weight.Text, out var w) || !int.TryParse(sets.Text, out var s) || !int.TryParse(reps.Text, out var r))
        { note.Text = "Fill in every field."; return; }
        var lb = Unit == "kg" ? w * 2.20462 : w;
        var name = exercise.Text.Trim();
        try
        {
            var before = (await Api.LiftsAsync()).Where(l => l.Exercise == name).Select(Max).DefaultIfEmpty(0).Max();
            await Api.AddLiftAsync(new { date = Api.Day, split = Splits[split.SelectedIndex], exercise = name, weight = lb, sets = s, reps = r });
            note.Text = before > 0 && lb * (1 + r / 30.0) > before ? $"New best on {name}!" : "Logged.";
            HapticFeedback.Default.Perform(HapticFeedbackType.Click);
            await RefreshAsync();
        }
        catch { note.Text = "Can't reach the server."; }
    }

    async Task RefreshAsync()
    {
        try
        {
            var all = await Api.LiftsAsync();
            var splitName = Splits[split.SelectedIndex];
            var mine = (await Api.RoutinesAsync()).Where(r => r.Split == splitName).ToList();
            routineBox.Children.Clear();
            routineBox.Add(Ui.Heading($"{splitName} routine"));
            foreach (var r in mine) routineBox.Add(RoutineRow(r));
            if (mine.Count == 0) routineBox.Add(new Label { Text = "No exercises saved yet. Fill the form below and tap Save to routine.", TextColor = Colors.Gray });
            else
            {
                var done = all.Any(l => l.Date == Api.Day && l.Split == splitName);
                routineBox.Add(Ui.Pill(done ? $"Undo {splitName} for today" : $"I did {splitName} today", async () => { await Api.CompleteRoutineAsync(splitName, done); await RefreshAsync(); }, !done));
                routineBox.Add(new Label { Text = "+5, +2.5 and +1.5 raise the weight for your next session.", TextColor = Colors.Gray, FontSize = 12 });
            }
            today.Children.Clear();
            foreach (var l in all.Where(l => l.Date == Api.Day)) today.Add(Row(l));
            progress.Children.Clear();
            foreach (var g in all.GroupBy(l => l.Exercise))
            {
                var best = g.GroupBy(l => l.Date).OrderBy(d => d.Key).Select(d => d.Max(Max)).ToList();
                progress.Add(Ui.Card(new Label { Text = $"{g.Key}: est. max {Show(best[^1])} {Unit} ({(best[^1] / best[0] - 1) * 100:+0;-0;0}% since first log)" }, 16));
            }
        }
        catch { note.Text = "Can't reach the server."; }
    }

    async Task SaveRoutineAsync()
    {
        if (string.IsNullOrWhiteSpace(exercise.Text) || !double.TryParse(weight.Text, out var w)) { note.Text = "Add an exercise and weight first."; return; }
        int.TryParse(sets.Text, out var s);
        int.TryParse(reps.Text, out var r);
        try
        {
            await Api.AddRoutineAsync(new { split = Splits[split.SelectedIndex], exercise = exercise.Text.Trim(), weight = Unit == "kg" ? w * 2.20462 : w, sets = s > 0 ? s : 3, reps = r > 0 ? r : 8 });
            note.Text = "Saved to routine.";
            await RefreshAsync();
        }
        catch { note.Text = "Can't reach the server."; }
    }

    View RoutineRow(Routine r)
    {
        var unit = Unit;
        var buttons = new HorizontalStackLayout { Spacing = 4 };
        foreach (var step in new[] { 5.0, 2.5, 1.5 })
            buttons.Add(Ui.Pill($"+{step}", async () => { await Api.BumpRoutineAsync(r, unit == "kg" ? step * 2.20462 : step); note.Text = $"{r.Exercise}: +{step} {unit} next time."; await RefreshAsync(); }));
        buttons.Add(Ui.Pill("✕", async () => { await Api.DeleteRoutineAsync(r.Id); await RefreshAsync(); }));
        return Ui.Card(new VerticalStackLayout { Spacing = 6, Children = { new Label { Text = $"{r.Exercise} · {r.Sets} × {r.Reps} at {Show(r.Weight)} {unit}" }, buttons } }, 16);
    }

    View Row(Lift l)
    {
        var del = Ui.Pill("✕", async () => { await Api.DeleteLiftAsync(l.Id); await RefreshAsync(); });
        var grid = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) } };
        grid.Add(new Label { Text = $"{l.Exercise}\n{l.Sets} × {l.Reps} at {Show(l.Weight)} {Unit}" }, 0);
        grid.Add(del, 1);
        return Ui.Card(grid, 16);
    }
}
