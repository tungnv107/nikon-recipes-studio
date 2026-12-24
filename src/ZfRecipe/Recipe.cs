using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ZfRecipe;

internal sealed record Recipe
{
    public const string Untitled = "New recipe";
    public static readonly string[] Profiles = ["Standard", "Neutral", "Vivid", "Portrait", "Landscape", "Flat"];
    public static readonly string[] Balances = ["Auto 1", "Direct sunlight", "Cloudy", "Shade", "Incandescent", "Choose color temperature"];
    public static readonly string[] Lighting = ["Off", "Low", "Normal", "High", "Extra high", "Auto"];
    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    [JsonRequired] public string Format { get; init; } = "zf-recipe/1";
    [JsonRequired] public string Camera { get; init; } = "Nikon Zf";
    public Guid Id { get; init; } = Guid.NewGuid();
    [JsonRequired] public string Name { get; init; } = Untitled;
    [JsonRequired] public string Profile { get; init; } = Profiles[0];
    public int Contrast { get; init; }
    public int Saturation { get; init; }
    public int Hue { get; init; }
    public string? Preset { get; init; }
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public string? NativeData { get; init; }
    [JsonIgnore] public NikonLook? Look => NativeData != null ? NikonLook.FromPayload(NativeData) : Preset == null ? null : NikonLook.Catalog.FirstOrDefault(p => p.Key == Preset);
    [JsonIgnore] public NikonLook? OriginalLook => Preset==null ? Look : NikonLook.Catalog.FirstOrDefault(p=>p.Key==Preset);
    public string WhiteBalance { get; init; } = Balances[0];
    public int Kelvin { get; init; } = 5200;
    public int Amber { get; init; }
    public int Magenta { get; init; }
    public string ActiveDLighting { get; init; } = Lighting[0];

    public Recipe Validate()
    {
        if (Format != "zf-recipe/1" || Camera != "Nikon Zf" || Id == Guid.Empty ||
            string.IsNullOrWhiteSpace(Name) || Name.Length > 64 || Name.Any(char.IsControl) ||
            !(Preset == null && NativeData==null ? Profiles.Contains(Profile) : Look != null && Profile == "Flexible Color") ||
            (Preset!=null && OriginalLook==null) ||
            !Balances.Contains(WhiteBalance) || !Lighting.Contains(ActiveDLighting) ||
            !InRange(Contrast, Look is null ? 3 : Look.UsesCurve ? 0 : 100) ||
            !InRange(Saturation, Look is null ? 3 : 100) || !InRange(Hue, Look is null ? 3 : 0) ||
            Amber is < -6 or > 6 || Magenta is < -6 or > 6 || Kelvin is < 2500 or > 10000)
            throw new InvalidDataException("Check the recipe name, file format, and Nikon Zf parameter ranges.");
        return this;
    }
    private static bool InRange(int value, int limit) => value >= -limit && value <= limit;

    public string ToJson() => JsonSerializer.Serialize(Validate(), Json);
    public static Recipe Parse(string json) =>
        (JsonSerializer.Deserialize<Recipe>(json, Json) ?? throw new InvalidDataException("The recipe file is empty.")).Validate();
    public static string Signed(int n) => n.ToString("+0;-0;0");
    public static string Shift(int value, string negative, string positive) =>
        value == 0 ? "0" : (value < 0 ? negative : positive) + Math.Abs(value);
    [JsonIgnore] public string BalanceLabel => WhiteBalance == "Choose color temperature" ? $"{Kelvin} K" : WhiteBalance;

    public string Card() => $"""
        {Name} · Nikon Zf

        PICTURE CONTROL · SDR
        Base profile: {Profile}
        Contrast: {(Look?.UsesCurve==true?"Tone curve":Signed(Contrast))}
        Saturation: {Signed(Saturation)}
        {(Look == null ? $"Hue: {Signed(Hue)} · Sharpening 2 · Mid-range sharpening 1 · Clarity 0 · Brightness 0" : $"Source: {OriginalLook?.Label} · {OriginalLook?.Author}.")}

        SHOOTING SETTINGS
        White balance: {BalanceLabel}
        WB fine-tuning: {Shift(Amber, "B", "A")} (A–B), {Shift(Magenta, "G", "M")} (G–M)
        Active D-Lighting: {ActiveDLighting}

        Export the NP3 to NIKON/CUSTOMPC on the memory card. Insert the card into the Zf primary slot. Choose Manage Picture Control → Load/save → Copy to camera. Select a slot from C-1 through C-9, then select it under Set Picture Control.
        {(Look == null ? "" : "Flexible Color requires Zf firmware C 2.00 or later.")}
        Set White balance and Active D-Lighting separately in the photo shooting menu.
        """;
}

internal sealed class Library(string directory)
{
    public string BankPath => Path.Combine(directory, "workbench", "current.zfpack");
    public void SaveBank(BenchPack bank)
    {
        var folder = Directory.CreateDirectory(Path.GetDirectoryName(BankPath)!).FullName;
        var temp = Path.Combine(folder, Guid.NewGuid().ToString("N") + ".tmp");
        try
        {
            File.WriteAllText(temp, bank.Encode());
            if (File.Exists(BankPath))
                File.Replace(temp, BankPath, Path.Combine(folder, "previous.zfpack"));
            else File.Move(temp, BankPath);
        }
        finally { File.Delete(temp); }
    }
    public IEnumerable<(string Path, Recipe? Entry)> Read()
    {
        if (!Directory.Exists(directory)) yield break;
        foreach (var file in Directory.EnumerateFiles(directory, "*.json"))
        {
            Recipe? entry;
            try { entry = Recipe.Parse(File.ReadAllText(file)); }
            catch (Exception e) when (e is JsonException or InvalidDataException or IOException or UnauthorizedAccessException)
            { entry = null; }
            yield return (file, entry);
        }
    }

    public void Save(Recipe recipe)
    {
        var json = recipe.ToJson();
        Directory.CreateDirectory(directory);
        var target = Path.Combine(directory, recipe.Id.ToString("N") + ".json");
        var temp = target + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temp, json);
            File.Move(temp, target, true);
        }
        finally { File.Delete(temp); }
    }
}
