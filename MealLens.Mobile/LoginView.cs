namespace MealLens.Mobile;

public class LoginView : ContentView
{
    public Action? Done;
    readonly Entry email = new() { Placeholder = "Email", Keyboard = Keyboard.Email }, password = new() { Placeholder = "Password (8+ characters)", IsPassword = true };
    readonly Label error = new() { TextColor = Colors.Firebrick };
    bool register;

    public LoginView()
    {
        BackgroundColor = Ui.Bg;
        var submit = Ui.Pill("Sign in", SubmitAsync, true);
        var toggle = new Button { Text = "New here? Create an account", BackgroundColor = Colors.Transparent, TextColor = Colors.Gray };
        toggle.Clicked += (_, _) => { register = !register; submit.Text = register ? "Create account" : "Sign in"; toggle.Text = register ? "Have an account? Sign in" : "New here? Create an account"; };
        Content = new VerticalStackLayout { Padding = 24, Spacing = 12, VerticalOptions = LayoutOptions.Center, Children = { Ui.Title("MealLens"), email, password, submit, toggle, error } };
    }

    async Task SubmitAsync()
    {
        try { error.Text = ""; await Api.SignInAsync(register, email.Text ?? "", password.Text ?? ""); password.Text = ""; Done?.Invoke(); }
        catch (Exception e) { error.Text = e.Message; }
    }
}
