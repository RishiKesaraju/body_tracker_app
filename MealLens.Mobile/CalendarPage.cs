using Microsoft.Maui.Controls.Shapes;

namespace MealLens.Mobile;

public class CalendarPage : ContentView, IShown
{
    readonly Grid grid = new() { ColumnSpacing = 4, RowSpacing = 4 };
    readonly Label title = new() { FontFamily = "BricolageDisplay", FontSize = 22, HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center };
    readonly Label summary = new() { TextColor = Colors.Gray };
    DateTime cursor = new(DateTime.Today.Year, DateTime.Today.Month, 1);
    HashSet<string> days = new();

    public CalendarPage()
    {
        BackgroundColor = Ui.Bg;
        for (var i = 0; i < 7; i++) grid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
        var head = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) } };
        head.Add(Ui.Pill("‹", () => Move(-1)), 0);
        head.Add(title, 1);
        head.Add(Ui.Pill("›", () => Move(1)), 2);
        Content = new ScrollView
        {
            Content = new VerticalStackLayout
            {
                Padding = new Thickness(20, 20, 20, 110), Spacing = 14,
                Children = { Ui.Title("Calendar"), Ui.Card(new VerticalStackLayout { Spacing = 10, Children = { head, summary, grid } }) }
            }
        };
    }

    public async Task Shown()
    {
        try { days = (await Api.GymDaysAsync()).ToHashSet(); }
        catch { summary.Text = "Can't reach the server."; }
        Render();
    }

    Task Move(int n) { cursor = cursor.AddMonths(n); Render(); return Task.CompletedTask; }

    void Render()
    {
        grid.Children.Clear();
        grid.RowDefinitions.Clear();
        for (var r = 0; r < 7; r++) grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        title.Text = cursor.ToString("MMMM yyyy");
        for (var i = 0; i < 7; i++) grid.Add(new Label { Text = "SMTWTFS"[i].ToString(), TextColor = Colors.Gray, FontSize = 12, HorizontalOptions = LayoutOptions.Center }, i, 0);
        var count = 0;
        for (var d = 1; d <= DateTime.DaysInMonth(cursor.Year, cursor.Month); d++)
        {
            var date = new DateTime(cursor.Year, cursor.Month, d);
            var key = date.ToString("yyyy-MM-dd");
            var gym = days.Contains(key);
            if (gym) count++;
            var cell = new Border
            {
                StrokeShape = new RoundRectangle { CornerRadius = 12 }, HeightRequest = 46,
                Stroke = key == DateTime.Today.ToString("yyyy-MM-dd") ? Ui.Ink : Colors.Transparent, BackgroundColor = gym ? Ui.Ink : Colors.Transparent,
                Content = new Label { Text = gym ? $"{d}\n✓" : d.ToString(), TextColor = gym ? Colors.White : Ui.Ink, FontSize = 13, HorizontalTextAlignment = TextAlignment.Center, VerticalTextAlignment = TextAlignment.Center }
            };
            var tap = new TapGestureRecognizer();
            tap.Tapped += (_, _) => { Api.Day = key; Ui.Navigate?.Invoke("Gym"); };
            cell.GestureRecognizers.Add(tap);
            grid.Add(cell, (int)date.DayOfWeek, 1 + (d + (int)cursor.DayOfWeek - 1) / 7);
        }
        summary.Text = $"{count} workouts this month · {days.Count(k => k.StartsWith(cursor.Year + "-"))} in {cursor.Year}";
    }
}
