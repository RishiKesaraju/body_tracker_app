namespace MealLens.Mobile;

public class App : Application
{
    public App()
    {
        UserAppTheme = AppTheme.Light;
        void Font(Type type, BindableProperty property) => Resources.Add(new Style(type) { Setters = { new Setter { Property = property, Value = "Bricolage" } } });
        Font(typeof(Label), Label.FontFamilyProperty);
        Font(typeof(Button), Button.FontFamilyProperty);
        Font(typeof(Entry), Entry.FontFamilyProperty);
        Font(typeof(Picker), Picker.FontFamilyProperty);
    }

    protected override Window CreateWindow(IActivationState? state) => new(new MainPage());
}

public static class MauiProgram
{
    public static MauiApp CreateMauiApp() => MauiApp.CreateBuilder().UseMauiApp<App>().ConfigureFonts(f =>
    {
        f.AddFont("BricolageGrotesque-Regular.ttf", "Bricolage");
        f.AddFont("BricolageGrotesque-ExtraBold.ttf", "BricolageBold");
        f.AddFont("BricolageGrotesque-Display.ttf", "BricolageDisplay");
    }).Build();
}
