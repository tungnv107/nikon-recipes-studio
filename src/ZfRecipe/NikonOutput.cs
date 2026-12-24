using System.Buffers.Binary;
using System.Globalization;
using System.Text;
using System.Text.Json;

namespace ZfRecipe;

internal sealed class NikonLook
{
    public string Key { get; }
    public string Label { get; }
    public string Author { get; }
    public Guid SlotId { get; }
    public readonly byte[] File;
    public readonly Dictionary<int, int> Records = [];
    public bool UsesCurve => Records.ContainsKey(2);
    public int Value(int id) => File[Records[id]] - 128;
    public static Stream Asset(string name) => typeof(NikonLook).Assembly.GetManifestResourceStream("sample." + name)
        ?? throw new InvalidDataException("Missing resource " + name);

    private static byte[] ReadAsset(string key)
    {
        using var input=Asset(key+".NP3");
        using var buffer=new MemoryStream();input.CopyTo(buffer);return buffer.ToArray();
    }
    private NikonLook(int slot, string key, string label, string author) : this(ReadAsset(key),slot,key,label,author) { }
    private NikonLook(byte[] data,int slot, string key, string label, string author)
    {
        Key = key;
        Label = label;
        Author = author;
        SlotId = new Guid(slot, 0, 0, [0x9d, 0x5e, 0xf0, 0x31, 0x77, 0x11, 0x8a, 0xe1]);
        File=data;
        if(data.Length is < 16 or > 65536 || !data.AsSpan(0,4).SequenceEqual("NCP\0"u8))throw new InvalidDataException("Invalid NP3 file.");
        int pos=4;
        while(pos<=File.Length-8)
        {
            var tag = BinaryPrimitives.ReadInt32BigEndian(File.AsSpan(pos));
            var length = BinaryPrimitives.ReadInt32BigEndian(File.AsSpan(pos + 4));
            if(tag<=0 || length<0 || length>File.Length-pos-8 || !Records.TryAdd(tag,pos+8))
                throw new InvalidDataException("Invalid NP3 record.");
            pos += 8 + length;
        }
        int Length(int tag)=>Records.TryGetValue(tag,out int start)?BinaryPrimitives.ReadInt32BigEndian(data.AsSpan(start-4)):-1;
        if(pos!=data.Length-4 || BinaryPrimitives.ReadInt32BigEndian(data.AsSpan(pos))!=0 ||
            Length(0x100)!=4 || !data.AsSpan(Records[0x100],4).SequenceEqual("0310"u8) ||
            Length(0x300)!=2 || BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(Records[0x300]))!=32 ||
            Length(0x200)!=20 || Length(0x1f00)!=28 || Length(0x2000)!=20 ||
            Enumerable.Range(25,6).Any(tag=>Length(tag<<8)!=2) || new[]{0x600,0x700,0x1600}.Any(tag=>Length(tag)!=2) ||
            (UsesCurve && Length(2)!=578))
            throw new InvalidDataException("Select a Nikon Flexible Color NP3 file (version 0310).");
        if(label.Length==0) Label=Encoding.ASCII.GetString(data,Records[0x200],20).TrimEnd('\0',' ');
    }
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<string,NikonLook> Imported=new();
    public static NikonLook FromPayload(string payload)
    {
        if(payload.Length>90000)throw new InvalidDataException("The NP3 file is too large.");
        return Imported.GetValue(payload,s=>
        {
            try
            {
                var data = Convert.FromBase64String(s);
                return Catalog.FirstOrDefault(p => data.AsSpan().SequenceEqual(p.File))
                    ?? new NikonLook(data, 0, "", "", "NP3 file");
            }
            catch(FormatException){throw new InvalidDataException("The recipe contains invalid NP3 data.");}
        });
    }
    public static Recipe Import(byte[] data)
    {
        var existing=Catalog.FirstOrDefault(p=>data.AsSpan().SequenceEqual(p.File));
        if(existing!=null)return existing.Recipe() with {Id=Guid.NewGuid()};
        var payload=Convert.ToBase64String(data);
        var native=FromPayload(payload);
        return (native.Recipe() with {Id=Guid.NewGuid(),Preset=null,NativeData=payload}).Validate();
    }

    public Recipe Recipe() => new() { Id = SlotId, Name = Label, Preset = Key, Profile = "Flexible Color",
        Contrast = UsesCurve ? 0 : Value(0x1900), Saturation = Value(0x1e00) };
    public static readonly NikonLook[] All = [
        new(1,"chrome","Classic Chrome","Filmstill"), new(2,"portra","Portra","Filmstill"),
        new(3,"gold","Kodak Gold 200","Alex Armitage"), new(4,"provia","Provia 100F","Alex Armitage"),
        new(5,"ektar","Ektar 100","Alex Armitage"), new(6,"autumn","Warm Autumn","Alex Armitage"),
        new(7,"astia","Astia","Filmstill"), new(8,"negative","Classic Neg","Filmstill"), new(9,"velvia","Velvia","Filmstill")
    ];
    private sealed record CatalogEntry(string key, string label, string author);
    public static readonly NikonLook[] Catalog = ReadCatalog();
    private static NikonLook[] ReadCatalog()
    {
        using var file = Asset("catalog.json");
        var entries = JsonSerializer.Deserialize<CatalogEntry[]>(file)!;
        return All.Concat(entries.Select((e,i) => new NikonLook(i + 10, e.key, e.label, e.author))).ToArray();
    }
}

internal static class NikonOutput
{
    private static byte[] NameField(string text)
    {
        var normalized = text.Replace('đ', 'd').Replace('Đ', 'D').Normalize(NormalizationForm.FormD);
        var ascii = new string(normalized.Where(c => c is >= ' ' and <= '~').Take(19).ToArray()).Trim();
        if (ascii.Length == 0) ascii = "Zf Recipe";
        var name = new byte[20];
        Encoding.ASCII.GetBytes(ascii).CopyTo(name, 0);
        return name;
    }

    public static byte[] Encode(Recipe r)
    {
        r.Validate();
        if (r.Look is { } look)
        {
            var bytes = (byte[])look.File.Clone();
            if (r.Name != look.Label && r.Name != r.OriginalLook?.Label) NameField(r.Name).CopyTo(bytes, look.Records[0x200]);
            if (!look.UsesCurve) bytes[look.Records[0x1900]] = (byte)(128 + r.Contrast);
            bytes[look.Records[0x1e00]] = (byte)(128 + r.Saturation);
            return bytes;
        }

        // Classic Picture Controls use 0300 tagged records and quarter-step adjustments.
        ushort profile = r.Profile switch { "Standard" => 0x0001, "Neutral" => 0x03c2, "Vivid" => 0x00c3,
            "Portrait" => 0x0486, "Landscape" => 0x04c7, "Flat" => 0x0493, _ => throw new InvalidDataException() };
        using var output = new MemoryStream();
        void Tag(int id, params byte[] data)
        {
            Span<byte> header = stackalloc byte[8];
            BinaryPrimitives.WriteInt32BigEndian(header, id);
            BinaryPrimitives.WriteInt32BigEndian(header[4..], data.Length);
            output.Write(header);
            output.Write(data);
        }
        void Quarter(int id, int value) => Tag(id, (byte)(128 + value * 4), 4);
        output.Write("NCP\0"u8);
        Tag(0x100, "0300"u8.ToArray());
        Tag(0x200, NameField(r.Name));
        Tag(0x300, (byte)(profile >> 8), (byte)profile);
        Tag(0x400, 0, 0); Tag(0x500, 255, 1);
        Quarter(0x600, 2); Quarter(0x700, 0); Quarter(0x800, r.Contrast);
        Quarter(0x900, 0); Quarter(0xa00, r.Saturation); Quarter(0xb00, r.Hue);
        Tag(0xc00, 255, 0); Tag(0xd00, 255, 0); Tag(0xe00, 255, 4);
        for (var tag = 0xf00; tag <= 0x1400; tag += 0x100) Tag(tag, 255, 1);
        Tag(0x1500, 255, 10); Quarter(0x1600, 1);
        output.Write(new byte[4]);
        return output.ToArray();
    }

    public static string ToCard(string root, Recipe recipe)
    {
        var data = Encode(recipe);
        var dir = Directory.CreateDirectory(Path.Combine(root, "NIKON", "CUSTOMPC")).FullName;
        var temp = Path.Combine(dir, Guid.NewGuid().ToString("N") + ".tmp");
        try
        {
            File.WriteAllBytes(temp, data);
            for (int i = 1; i <= 99; i++)
            {
                var target = Path.Combine(dir, $"PICCON{i:00}.NP3");
                try { File.Move(temp, target); return target; }
                catch (IOException) when (File.Exists(target)) { }
            }
            throw new IOException("All 99 NP3 file slots on this card are in use.");
        }
        finally { File.Delete(temp); }
    }
    public static string[] BankToCard(string root,Recipe[] slots)
    {
        foreach(var recipe in slots)recipe.Validate();
        var written=new List<string>();
        try
        {
            foreach(var recipe in slots)
            {
                var path=ToCard(root,recipe);written.Add(path);
                if(!File.ReadAllBytes(path).SequenceEqual(Encode(recipe)))throw new IOException("Card readback verification failed.");
            }
            return written.ToArray();
        }
        catch
        {
            foreach(var path in written)File.Delete(path);
            throw;
        }
    }
}
