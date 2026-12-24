using System.Text.Json;
using System.Text.Json.Serialization;

namespace ZfRecipe;

internal sealed record BenchPack([property: JsonRequired] string Format, [property: JsonRequired] string Name,
    [property: JsonRequired] Recipe[] Slots)
{
    public string Author { get; init; }="";
    public string Notes { get; init; }="";
    public static BenchPack Default() => new("zf-pack/1", "Nikon Zf", NikonLook.All.Select(p => p.Recipe()).ToArray());
    public static BenchPack Parse(string json)
    {
        var pack = JsonSerializer.Deserialize<BenchPack>(json);
        if (pack?.Format != "zf-pack/1" || string.IsNullOrWhiteSpace(pack.Name) || pack.Slots?.Length != 9)
            throw new InvalidDataException("A Nikon Zf collection must contain nine slots.");
        foreach (var entry in pack.Slots)
            (entry ?? throw new InvalidDataException("The collection contains an empty slot.")).Validate();
        return pack;
    }
    public string Encode() => JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true });
}
