namespace MealLens.Mobile;

public class AddPage : ContentView, IShown
{
    readonly Picker mode = new() { ItemsSource = new[] { "Food photo", "Nutrition label" }, SelectedIndex = 0 };
    readonly Image photo = new() { HeightRequest = 260, Aspect = Aspect.AspectFill, IsVisible = false };
    readonly ActivityIndicator busy = new();
    readonly Label status = new() { TextColor = Colors.Gray };
    readonly VerticalStackLayout card = new() { Spacing = 10, IsVisible = false };
    readonly VerticalStackLayout myFoodsBox = new() { Spacing = 6 };

    public AddPage()
    {
        BackgroundColor = Ui.Bg;
        manualForm = BuildManual();
        search.Completed += async (_, _) => await SearchAsync(search.Text ?? "");
        search.TextChanged += (_, a) => OnTyping(a.NewTextValue);
        var take = new Button { Text = "Take photo", BackgroundColor = Color.FromArgb("#141414"), TextColor = Colors.White };
        var pick = new Button { Text = "Choose photo" };
        take.Clicked += async (_, _) => await ScanAsync(true);
        pick.Clicked += async (_, _) => await ScanAsync(false);
        Content = new ScrollView
        {
            Content = new VerticalStackLayout
            {
                Padding = new Thickness(20, 20, 20, 110), Spacing = 14,
                Children = { new Label { Text = "Add a meal", FontSize = 30, FontFamily = "BricolageDisplay" }, myFoodsBox, mode, take, pick, search, results, Ui.Pill("Enter manually", ToggleManual), manualForm, photo, busy, status, card }
            }
        };
    }

    readonly Entry search = new() { Placeholder = "Search any food, e.g. banana or Big Mac" };
    readonly VerticalStackLayout results = new() { Spacing = 6 };
    readonly VerticalStackLayout manualForm;

    Task ToggleManual() { manualForm.IsVisible = !manualForm.IsVisible; return Task.CompletedTask; }

    CancellationTokenSource? typing;

    async void OnTyping(string? text)
    {
        typing?.Cancel();
        var cts = typing = new CancellationTokenSource();
        try { await Task.Delay(400, cts.Token); await SearchAsync(text ?? ""); }
        catch (OperationCanceledException) { }
    }

    public Task Shown() => LoadMyFoodsAsync();

    async Task LoadMyFoodsAsync()
    {
        try
        {
            var saved = await Api.MyFoodsAsync();
            myFoodsBox.Children.Clear();
            myFoodsBox.Add(Ui.Heading("My foods (tap to add)"));
            if (saved.Count == 0) myFoodsBox.Add(new Label { Text = "Nothing saved yet. Save a food below, then add it with one tap.", TextColor = Colors.Gray });
            foreach (var item in saved)
            {
                var food = item;
                var row = new Grid { ColumnSpacing = 6, ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) } };
                row.Add(Ui.Pill($"+ {food.Name} · {food.Calories:N0} kcal", async () =>
                {
                    await Api.AddMyFoodAsync(food.Id);
                    HapticFeedback.Default.Perform(HapticFeedbackType.Click);
                    status.Text = $"Added {food.Name} (+{food.Calories:N0} kcal)";
                }, true), 0);
                row.Add(Ui.Pill("✕", async () => { await Api.DeleteMyFoodAsync(food.Id); await LoadMyFoodsAsync(); }), 1);
                myFoodsBox.Add(row);
            }
        }
        catch { status.Text = "Can't reach the server."; }
    }

    async Task SearchAsync(string q)
    {
        q = q.Trim();
        if (q.Length < 2) { results.Children.Clear(); return; }
        try
        {
            results.Children.Clear();
            status.Text = "";
            if (q.Length >= 8 && q.All(char.IsAsciiDigit)) { Show(await Api.BarcodeAsync(q)); return; }
            foreach (var item in await Api.FoodsAsync(q))
            {
                var food = item;
                results.Add(Ui.Pill($"{food.Name}\n{food.Serving} · {food.Calories:N0} kcal · P {food.Protein:N0} C {food.Carbs:N0} F {food.Fat:N0}", () => { results.Children.Clear(); Show(food); return Task.CompletedTask; }));
            }
            if (results.Children.Count == 0) status.Text = "No matches.";
        }
        catch (Exception e) { status.Text = e.Message; }
    }

    VerticalStackLayout BuildManual()
    {
        Entry E(string hint, bool number = true) => new() { Placeholder = hint, Keyboard = number ? Keyboard.Numeric : Keyboard.Default };
        Entry name = E("Name", false), kcal = E("Calories"), pro = E("Protein (g)"), carb = E("Carbs (g)"), fat = E("Fat (g)");
        double N(Entry e) => double.TryParse(e.Text, out var v) ? v : 0;
        return new VerticalStackLayout
        {
            IsVisible = false, Spacing = 8,
            Children = { name, kcal, pro, carb, fat, Ui.Pill("Save meal", async () =>
            {
                if (string.IsNullOrWhiteSpace(name.Text)) { status.Text = "Add a name."; return; }
                try
                {
                    await Api.AddMealAsync(new { date = Api.Day, name = name.Text.Trim(), calories = N(kcal), protein = N(pro), carbs = N(carb), fat = N(fat) });
                    status.Text = "Added. Check Home.";
                    manualForm.IsVisible = false;
                }
                catch { status.Text = "Can't reach the server."; }
            }, true), Ui.Pill("Save to My foods", async () =>
            {
                if (string.IsNullOrWhiteSpace(name.Text)) { status.Text = "Add a name."; return; }
                try
                {
                    await Api.SaveMyFoodAsync(new { name = name.Text.Trim(), calories = N(kcal), protein = N(pro), carbs = N(carb), fat = N(fat) });
                    status.Text = $"Saved {name.Text.Trim()} to My foods.";
                    await LoadMyFoodsAsync();
                }
                catch { status.Text = "Can't reach the server."; }
            }) }
        };
    }

    async Task ScanAsync(bool camera)
    {
        try
        {
            if (camera && !MediaPicker.Default.IsCaptureSupported) { status.Text = "No camera here (simulator). Use Choose photo."; return; }
            if (!Preferences.Get("aiConsent", false) && !await Ui.Alert("Send photo to AI?", "Your photo is sent to a third-party AI service to estimate nutrition.", "Allow", "Cancel")) return;
            Preferences.Set("aiConsent", true);
            var file = camera ? await MediaPicker.Default.CapturePhotoAsync() : await MediaPicker.Default.PickPhotoAsync();
            if (file is null) return;
            photo.Source = ImageSource.FromFile(file.FullPath);
            photo.IsVisible = true;
            card.IsVisible = false;
            busy.IsRunning = true;
            status.Text = "Analyzing...";
            _ = PulseAsync();
            Show(await Api.AnalyzeAsync(file, mode.SelectedIndex == 0 ? "food" : "label"));
            status.Text = "";
        }
        catch (Exception e) { status.Text = e.Message; }
        finally { busy.IsRunning = false; }
    }

    async Task PulseAsync()
    {
        while (busy.IsRunning) { await photo.FadeTo(.45, 500); await photo.FadeTo(1, 500); }
    }

    void Show(Estimate r)
    {
        var slider = new Slider(0.25, 3, 1);
        var kcal = new Label { FontSize = 34, FontFamily = "BricolageDisplay" };
        var detail = new Label { TextColor = Colors.Gray };
        var add = new Button { Text = "Add to today", BackgroundColor = Color.FromArgb("#141414"), TextColor = Colors.White };
        double portion = 1;
        void Update()
        {
            portion = Math.Round(slider.Value * 4) / 4;
            kcal.Text = $"{r.Calories * portion:N0} kcal · {portion}×";
            detail.Text = $"Protein {r.Protein * portion:N0} g · Carbs {r.Carbs * portion:N0} g · Fat {r.Fat * portion:N0} g";
        }
        slider.ValueChanged += (_, _) => Update();
        Update();
        add.Clicked += async (_, _) =>
        {
            try
            {
                await Api.SaveAsync(r, portion);
                HapticFeedback.Default.Perform(HapticFeedbackType.Click);
                card.IsVisible = photo.IsVisible = false;
                status.Text = "Added. Check the Today tab.";
            }
            catch (Exception e) { status.Text = e.Message; }
        };
        card.Children.Clear();
        card.Add(new Label { Text = r.Name, FontSize = 22, FontFamily = "BricolageBold" });
        card.Add(new Label { Text = $"{r.Serving} · confidence: {r.Confidence}", TextColor = Colors.Gray });
        card.Add(kcal);
        card.Add(slider);
        card.Add(detail);
        card.Add(add);
        card.Add(Ui.Pill("Save to My foods", async () =>
        {
            try
            {
                await Api.SaveMyFoodAsync(new { name = r.Name, calories = r.Calories * portion, protein = r.Protein * portion, carbs = r.Carbs * portion, fat = r.Fat * portion, fiber = r.Fiber * portion, sodium = r.Sodium * portion, iron = r.Iron * portion, calcium = r.Calcium * portion, vitaminC = r.VitaminC * portion, potassium = r.Potassium * portion });
                status.Text = $"Saved {r.Name} to My foods.";
                await LoadMyFoodsAsync();
            }
            catch { status.Text = "Can't reach the server."; }
        }));
        card.Opacity = 0;
        card.TranslationY = 40;
        card.IsVisible = true;
        _ = Task.WhenAll(card.FadeTo(1, 400), card.TranslateTo(0, 0, 500, Easing.SpringOut));
    }
}
