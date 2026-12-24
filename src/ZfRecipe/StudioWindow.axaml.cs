using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using SkiaSharp;

namespace ZfRecipe;

public partial class StudioWindow : Window
{
    private readonly Library library;
    private readonly DispatcherTimer redraw = new() { Interval = TimeSpan.FromMilliseconds(90) };
    private Recipe baseline = new();
    private BenchPack bank = BenchPack.Default();
    private int slot;
    private int photo;
    private bool switching;
    private bool nativeChanged;
    private readonly List<string> photos = ["asset:coffee.png","asset:chicago-twilight.jpg","asset:chart"];
    private SKBitmap source = LoadPhoto("asset:coffee.png");
    private Bitmap? before;
    private Bitmap? after;
    private bool loading;
    private bool allowClose;
    private bool confirmingClose;

    public StudioWindow() : this(new Library(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ZfRecipeStudio", "recipes"))) { }

    internal StudioWindow(Library library)
    {
        this.library = library;
        InitializeComponent();
        Profile.ItemsSource = Recipe.Profiles;
        Balance.ItemsSource = Recipe.Balances;
        ADL.ItemsSource = Recipe.Lighting;
        BindDial(ContrastDial, ContrastMinus, ContrastPlus);
        BindDial(SaturationDial, SatMinus, SatPlus);
        Pad.Changed += () => Changed();
        ResetPad.Click += (_,_) => Pad.Set(0,0);
        PadUp.Click += (_,_)=>Pad.Set(Pad.Amber,Pad.Magenta+1);
        PadDown.Click += (_,_)=>Pad.Set(Pad.Amber,Pad.Magenta-1);
        PadLeft.Click += (_,_)=>Pad.Set(Pad.Amber-1,Pad.Magenta);
        PadRight.Click += (_,_)=>Pad.Set(Pad.Amber+1,Pad.Magenta);
        HueSlider.ValueChanged += (_,_) => Changed();
        BankDial.Requested += async n => await PickSlot(n - 1);
        PrevSlot.Click += async (_,_) => await PickSlot((slot+8)%9);
        NextSlot.Click += async (_,_) => await PickSlot((slot+1)%9);
        PrevPhoto.Click += async (_,_) => await Guard(() => SelectPhoto((photo+photos.Count-1)%photos.Count));
        NextPhoto.Click += async (_,_) => await Guard(() => SelectPhoto((photo+1)%photos.Count));
        HudToggle.IsCheckedChanged += (_,_) => HudHead.IsVisible = HudFoot.IsVisible = HudToggle.IsChecked == true;
        HudButton.Click += (_,_) => HudToggle.IsChecked = HudToggle.IsChecked != true;
        CompareToggle.IsCheckedChanged += (_,_) => { CompareBar.IsVisible = CompareToggle.IsChecked == true; ClipComparison(); };
        Profile.SelectionChanged += (_, _) => Changed();
        Balance.SelectionChanged += (_, _) => { Temperature.IsVisible = Balance.SelectedIndex == 5; Changed(); };
        Temperature.ValueChanged += (_, _) => Changed();
        ADL.SelectionChanged += (_, _) => Changed(false);
        RecipeName.TextChanged += (_, _) => Changed(false);
        redraw.Tick += (_, _) => { redraw.Stop(); Render(); };
        Compare.ValueChanged += (_, _) => ClipComparison();
        AdjustedImage.PropertyChanged += (_, e) => { if (e.Property == BoundsProperty) ClipComparison(); };
        ImageFrame.PointerPressed += (_, e) =>
        {
            if (CompareToggle.IsChecked != true || !e.GetCurrentPoint(ImageFrame).Properties.IsLeftButtonPressed ||
                !AdjustedImage.Bounds.Contains(e.GetPosition(ImageFrame))) return;
            e.Pointer.Capture(ImageFrame);
            MoveComparison(e);
        };
        ImageFrame.PointerMoved += (_, e) => { if (e.Pointer.Captured == ImageFrame) MoveComparison(e); };
        ImageFrame.PointerReleased += (_, e) =>
        {
            if (e.Pointer.Captured != ImageFrame) return;
            MoveComparison(e);
            e.Pointer.Capture(null);
        };
        NewButton.Click += async (_, _) =>
        {
            if (await MayReplace()) Edit(new Recipe(), "New recipe. Save to assign it to the current slot.");
        };
        LibraryButton.Click += async (_,_) => await Guard(ShowLibrary);
        PacksButton.Click += async (_,_) => await Guard(ShowCollections);
        AnalyzeButton.Click += async (_,_) => await Guard(AnalyzePhoto);
        DarkroomButton.Click += async (_,_) => await Guard(ShowDarkroom);
        OutputButton.Click += async (_,_) => await Guard(NikonExport);
        ScanButton.Click += async (_,_) => await Guard(ScanCard);
        AdvancedButton.Click += async (_,_)=>await Guard(AdvancedColor);
        RandomSlot.Click += async (_,_) => { if (await MayReplace()) Edit(NikonLook.Catalog[Random.Shared.Next(NikonLook.Catalog.Length)].Recipe() with {Id=Guid.NewGuid()}, "Random recipe selected. Save to assign it to this slot."); };
        RandomAll.Click += async (_,_) => await Guard(RandomBank);
        PhotoButton.Click += async (_, _) => await Guard(OpenPhoto);
        SaveButton.Click += async (_, _) => await Guard(() =>
        {
            var recipe = Current().Validate();
            library.Save(recipe);
            var slots = bank.Slots.ToArray();
            slots[slot] = recipe;
            var updated = bank with {Slots=slots};
            library.SaveBank(updated);
            bank = updated;
            Edit(recipe, "Saved “" + recipe.Name + "”.");
            return Task.CompletedTask;
        });
        CardButton.Click += async (_, _) => await Guard(ShowCard);
        Closing += async (_, e) =>
        {
            if (allowClose || (!nativeChanged && Current() == baseline)) return;
            e.Cancel = true;
            if (confirmingClose) return;
            confirmingClose = true;
            if (await MayReplace()) { allowClose = true; Close(); }
            confirmingClose = false;
        };
        Closed += (_, _) => { redraw.Stop(); source.Dispose(); before?.Dispose(); after?.Dispose(); };
        string startup = "Nikon Zf · 9 local slots";
        try { if (File.Exists(library.BankPath)) bank = BenchPack.Parse(File.ReadAllText(library.BankPath)); }
        catch (Exception e) when (e is IOException or InvalidDataException or System.Text.Json.JsonException)
        { startup = "Unable to read the saved bank. " + e.Message; }
        Edit(bank.Slots[0], startup);
        SetupDarkroom();
        UpdatesButton.Click+=async (_,_)=>await CheckUpdates(true);
        Opened+=async (_,_)=>await CheckUpdates(false);
        RefreshOriginal();
        Render();
        KeyDown += async (_, e) =>
        {
            if ((e.KeyModifiers & (KeyModifiers.Control | KeyModifiers.Meta)) == 0) return;
            if (e.Key == Key.E) { e.Handled = true; await Guard(ShowDarkroom); }
            if (e.Key == Key.I) { e.Handled = true; await Guard(AnalyzePhoto); }
        };
    }

    private void BindDial(Dial dial, Button minus, Button plus)
    {
        void Set(int n) { dial.Value = Math.Clamp(n, dial.Min, dial.Max); Changed(); }
        dial.Requested += Set;
        minus.Click += (_,_) => Set(dial.Value-1);
        plus.Click += (_,_) => Set(dial.Value+1);
    }

    private Recipe Current() => baseline with
    {
        Name = RecipeName.Text?.Trim() ?? "", Profile = (string?)Profile.SelectedItem ?? Recipe.Profiles[0],
        Contrast = ContrastDial.Value, Saturation = SaturationDial.Value,
        Hue = (int)HueSlider.Value, Amber = Pad.Amber, Magenta = Pad.Magenta,
        WhiteBalance = (string?)Balance.SelectedItem ?? Recipe.Balances[0], Kelvin = (int)(Temperature.Value ?? 5200),
        ActiveDLighting = (string?)ADL.SelectedItem ?? "Off"
    };

    private void Edit(Recipe recipe, string message)
    {
        loading = true;
        nativeChanged=false;
        baseline = recipe;
        RecipeName.Text = recipe.Name;
        Profile.ItemsSource = recipe.Look == null ? Recipe.Profiles : new[]{"Flexible Color"};
        Profile.SelectedItem = recipe.Profile;
        Balance.SelectedItem = recipe.WhiteBalance;
        Temperature.Value = recipe.Kelvin;
        Temperature.IsVisible = recipe.WhiteBalance == "Choose color temperature";
        ADL.SelectedItem = recipe.ActiveDLighting;
        var limit = recipe.Look == null ? 3 : 100;
        ContrastDial.Min = SaturationDial.Min = -limit;
        ContrastDial.Max = SaturationDial.Max = limit;
        ContrastDial.Value = recipe.Contrast;
        SaturationDial.Value = recipe.Saturation;
        ContrastDial.IsEnabled = ContrastMinus.IsEnabled = ContrastPlus.IsEnabled = recipe.Look?.UsesCurve != true;
        HueSlider.IsVisible = HueValue.IsVisible = recipe.Look == null;
        HueSlider.Value = recipe.Hue;
        LastParam.Text = recipe.Look == null ? "HUE" : "TONE CURVE";
        CurveNote.Text = recipe.Look == null ? "" : recipe.Look.UsesCurve ? "Original custom tone curve" : "Picture Control tone curve";
        Pad.Set(recipe.Amber,recipe.Magenta);
        BankDial.Value = slot+1;
        EditSlot.Text = SlotTag.Text = $"C{slot+1}";
        RandomSlot.Content = $"Random C{slot+1}";
        Creator.Text = recipe.OriginalLook?.Author ?? "My library";
        AdvancedButton.IsVisible=recipe.Look!=null;
        FormatLabel.Text = recipe.Look == null ? "NP3  ·  Picture Control" : "NP3  ·  Flexible Color";
        UpdateHud(recipe);
        RebuildRows();
        Title = recipe.Name + " · Zf Recipe Studio";
        Status.Text = message;
        loading = false;
        redraw.Start();
    }

    private void Changed(bool affectsColor = true)
    {
        if (loading) return;
        var recipe = Current();
        UpdateHud(recipe);
        bool dirty = nativeChanged || recipe != baseline;
        Title = (dirty ? "• " : "") + recipe.Name + " · Zf Recipe Studio";
        if (dirty) Status.Text = "Unsaved changes.";
        else if (Status.Text == "Unsaved changes.") Status.Text = "Nikon Zf · SDR";
        if (affectsColor) redraw.Start();
    }

    private void RebuildRows()
    {
        SlotRows.Children.Clear();
        for (int i = 0; i < 9; i++)
        {
            int index = i;
            var r = i == slot ? baseline : bank.Slots[i];
            var row = new Button { HorizontalAlignment=HorizontalAlignment.Stretch, HorizontalContentAlignment=HorizontalAlignment.Stretch,
                BorderThickness=new Thickness(i==slot?3:1,1,0,0),CornerRadius=new CornerRadius(0),
                BorderBrush=Brush.Parse(i==slot?"#DC9651":"#303136"),Background=Brush.Parse(i==slot?"#242629":"#131416"),
                Padding=new Thickness(10,6), Content=new StackPanel {Spacing=2,Children={
                    new TextBlock {Text=$"C{i+1}   {r.Name}",FontWeight=FontWeight.SemiBold,TextTrimming=TextTrimming.CharacterEllipsis},
                    new TextBlock {Text=r.Look?.Author ?? r.Profile,FontSize=10,Foreground=Brush.Parse("#A6A6AC")}
                }}};
            row.Click += async (_,_) => await PickSlot(index);
            SlotRows.Children.Add(row);
        }
    }
    private void UpdateHud(Recipe r)
    {
        HudProfile.Text = r.Profile.ToUpperInvariant();
        ShiftValue.Text = Recipe.Shift(r.Amber,"B","A")+"  "+Recipe.Shift(r.Magenta,"G","M");
        CameraValues.Text = $"{r.BalanceLabel}   {ShiftValue.Text}   CT {(r.Look?.UsesCurve==true?"ƒ":Recipe.Signed(r.Contrast))}   SAT {Recipe.Signed(r.Saturation)}";
        HueValue.Text=Recipe.Signed(r.Hue);
    }
    private async Task PickSlot(int index)
    {
        if(switching || index==slot) return;
        switching=true;
        try { if(await MayReplace()){ slot=index; Edit(bank.Slots[index],$"Selected C{index+1} · {bank.Name}"); } }
        finally { switching=false; }
    }

    private void RefreshOriginal()
    {
        var prev = before;
        before = Preview.Render(source, baseline, true);
        OriginalImage.Source = before;
        prev?.Dispose();
    }

    private void Render()
    {
        var prev = after;
        after = Preview.Render(source, Current());
        AdjustedImage.Source = after;
        prev?.Dispose();
    }

    private void ClipComparison()
    {
        var photoBounds = AdjustedImage.Bounds;
        var split = photoBounds.Width * Compare.Value / 100;
        bool comparing = CompareToggle.IsChecked == true;
        OriginalImage.IsVisible = comparing;
        Divider.IsVisible = comparing && Compare.Value is > 0 and < 100;
        if (!comparing) return;
        OriginalImage.Clip = new RectangleGeometry(new Rect(0, 0, split, photoBounds.Height));
        Divider.Margin = new Thickness(photoBounds.X + split, photoBounds.Y, 0, 0);
        Divider.Height = photoBounds.Height;
    }

    private void MoveComparison(PointerEventArgs e)
    {
        var bounds = AdjustedImage.Bounds;
        if (CompareToggle.IsChecked == true && bounds.Width > 0)
            Compare.Value = Math.Clamp((e.GetPosition(ImageFrame).X - bounds.X) / bounds.Width * 100, 0, 100);
    }

    private async Task<string?> Pick(string title, FilePickerFileType fileType)
    {
        var selected = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        { Title = title, FileTypeFilter = [fileType] });
        return selected.FirstOrDefault()?.TryGetLocalPath();
    }

    private async Task OpenPhoto()
    {
        var path = await Pick("Open photo", PhotoType);
        if (path == null) return;
        if (!photos.Contains(path)) photos.Add(path);
        await SelectPhoto(photos.IndexOf(path));
    }
    private static readonly FilePickerFileType PhotoType = new("JPEG / PNG / Nikon NEF")
    { Patterns=["*.jpg","*.jpeg","*.png","*.nef"],AppleUniformTypeIdentifiers=["public.jpeg","public.png","com.nikon.raw-image"] };
    internal static SKBitmap LoadPhoto(string path, bool full=false)
    {
        if (!path.StartsWith("asset:",StringComparison.Ordinal)) return Preview.Load(path,full);
        if (path=="asset:chart") return Preview.Chart();
        using var stream=NikonLook.Asset(path[6..]);
        return SKBitmap.Decode(stream) ?? throw new InvalidDataException("Invalid sample image.");
    }
    private int imageRequest;
    private async Task SelectPhoto(int index)
    {
        var request=++imageRequest;
        string path=photos[index];
        var next = await Task.Run(() => LoadPhoto(path));
        if(request!=imageRequest){next.Dispose();return;}
        SetPhoto(index,next);
    }
    private void SetPhoto(int index,SKBitmap next)
    {
        var path=photos[index];
        source.Dispose();
        source = next;
        photo=index;
        RefreshOriginal();
        Render();
        ClipComparison();
        ImageName.Text = PhotoName(path);
        PhotoNumber.Text=$"{photo+1} / {photos.Count}";
        if(darkroom)DrawStrip();
    }
    internal static string PhotoName(string path) => path switch {"asset:coffee.png"=>"Pikolo Espresso Bar","asset:chicago-twilight.jpg"=>"Chicago · Jack Delano","asset:chart"=>"Color reference chart",_=>Path.GetFileName(path)};

    private async Task ImportRecipe()
    {
        var path = await Pick("Import Nikon Zf recipe", new FilePickerFileType("JSON")
        { Patterns = ["*.json"], AppleUniformTypeIdentifiers = ["public.json"] });
        if (path == null) return;
        if (new FileInfo(path).Length > 256_000) throw new InvalidDataException("The recipe file is too large.");
        var recipe = Recipe.Parse(await File.ReadAllTextAsync(path)) with { Id = Guid.NewGuid() };
        if (await MayReplace()) Edit(recipe, "Imported a copy. Select Save recipe to keep it.");
    }

    private async Task Export(string content, string extension, string name)
    {
        var safe = string.Concat(name.Select(c => Path.GetInvalidFileNameChars().Contains(c) || "/\\:".Contains(c) ? '-' : c));
        var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Export " + extension.ToUpperInvariant(), SuggestedFileName = safe + "." + extension,
            DefaultExtension = extension, FileTypeChoices = [new FilePickerFileType(extension)
            { Patterns = ["*." + extension], AppleUniformTypeIdentifiers = [extension == "json" ? "public.json" : "public.plain-text"] }]
        });
        if (file?.TryGetLocalPath() is not string path) return;
        var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try { await File.WriteAllTextAsync(temp, content); File.Move(temp, path, true); }
        finally { File.Delete(temp); }
        Status.Text = "Exported " + Path.GetFileName(path);
    }

    private async Task Guard(Func<Task> action)
    {
        try { await action(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException or System.ComponentModel.Win32Exception
            or System.Text.Json.JsonException or ArgumentException)
        { Status.Text = e.Message; }
    }

    private async Task<bool> MayReplace()
    {
        if (!nativeChanged && Current() == baseline) return true;
        return await Dialog("Unsaved changes", "Discard changes to the current recipe?", "Discard changes", "Keep editing", false);
    }

    private async Task ShowCard()
    {
        var recipe = Current().Validate();
        if (await Dialog("Zf settings card", recipe.Card(), "Export TXT…", "Close", true))
            await Export(recipe.Card(), "txt", recipe.Name);
    }

    private async Task<bool> Dialog(string title, string text, string accept, string cancel, bool large)
    {
        var window = new Window { Title = title, Width = large ? 565 : 400, Height = large ? 580 : 190,
            MinWidth = 340, MinHeight = 180, WindowStartupLocation = WindowStartupLocation.CenterOwner };
        var yes = new Button { Content = accept };
        var no = new Button { Content = cancel };
        yes.Click += (_, _) => window.Close(true);
        no.Click += (_, _) => window.Close(false);
        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8,
            HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0), Children = { no, yes } };
        var grid = new DockPanel { Margin = new Thickness(20) };
        DockPanel.SetDock(actions, Dock.Bottom);
        grid.Children.Add(actions);
        grid.Children.Add(new ScrollViewer { Content = new SelectableTextBlock { Text = text, TextWrapping = TextWrapping.Wrap } });
        window.Content = grid;
        return await window.ShowDialog<bool>(this);
    }
}
