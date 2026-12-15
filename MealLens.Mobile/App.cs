namespace MealLens.Mobile;

public class App : Application
{
    protected override Window CreateWindow(IActivationState? state)
    {
        var page = new ContentPage { BackgroundColor = Color.FromArgb("#160a1c"), Content = new WebView { Source = "http://localhost:4300" } };
        Microsoft.Maui.Controls.PlatformConfiguration.iOSSpecific.Page.SetUseSafeArea(page, true);
        return new Window(page);
    }
}

public static class MauiProgram
{
    public static MauiApp CreateMauiApp() => MauiApp.CreateBuilder().UseMauiApp<App>().Build();
}
