using Microsoft.Maui.Controls.Shapes;

namespace MealLens.Mobile;

public class MainPage : ContentPage
{
    readonly Dictionary<string, View> pages = new() { ["Home"] = new TodayPage(), ["Gym"] = new GymPage(), ["Add"] = new AddPage(), ["Calendar"] = new CalendarPage(), ["Trends"] = new TrendsPage(), ["Me"] = new MePage() };
    readonly Dictionary<string, Button> tabs = new();
    readonly ContentView host = new();
    readonly LoginView login = new();

    public MainPage()
    {
        BackgroundColor = Ui.Bg;
        Microsoft.Maui.Controls.PlatformConfiguration.iOSSpecific.Page.SetUseSafeArea(this, true);
        var plus = new Button { Text = "+", FontSize = 30, TextColor = Colors.White, BackgroundColor = Ui.Ink, CornerRadius = 28, WidthRequest = 56, HeightRequest = 56, Padding = 0 };
        plus.Clicked += async (_, _) => await Go("Add");
        var pill = new Border
        {
            StrokeShape = new RoundRectangle { CornerRadius = 36 }, Stroke = Colors.Transparent, BackgroundColor = Colors.White,
            Padding = new Thickness(10, 6), Margin = new Thickness(0, 0, 0, 10), HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.End,
            Shadow = new Shadow { Brush = Brush.Black, Opacity = .16f, Radius = 22, Offset = new Point(0, 8) },
            Content = new HorizontalStackLayout { Spacing = 4, Children = { Tab("Home"), Tab("Gym"), Tab("Calendar"), plus, Tab("Trends"), Tab("Me") } }
        };
        var root = new Grid();
        root.Add(host);
        root.Add(pill);
        login.IsVisible = Preferences.Get("token", "") == "";
        login.Done = async () => { login.IsVisible = false; await Go("Home"); };
        Api.SignedOut = () => MainThread.BeginInvokeOnMainThread(() => login.IsVisible = true);
        root.Add(login);
        Ui.Navigate = n => _ = Go(n);
        Content = root;
        Loaded += async (_, _) => await Go("Home");
    }

    Button Tab(string name)
    {
        var b = new Button { Text = name, BackgroundColor = Colors.Transparent, Padding = new Thickness(8, 10), FontSize = 13 };
        b.Clicked += async (_, _) => await Go(name);
        tabs[name] = b;
        return b;
    }

    async Task Go(string name)
    {
        host.Content = pages[name];
        foreach (var (n, b) in tabs) { b.TextColor = n == name ? Ui.Ink : Colors.Gray; b.FontFamily = n == name ? "BricolageBold" : "Bricolage"; }
        host.Opacity = 0;
        host.TranslationY = 24;
        _ = Task.WhenAll(host.FadeTo(1, 300), host.TranslateTo(0, 0, 420, Easing.CubicOut));
        if (pages[name] is IShown s) await s.Shown();
    }
}
