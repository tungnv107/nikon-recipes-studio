using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace ZfRecipe;

internal static class CommunityCatalog
{
    // My library keeps every personal entry. Suppress its exact factory copy in the full list.
    public static Recipe[] LibraryEntries(IReadOnlyList<Recipe> saved, IEnumerable<Recipe> extras)
    {
        static Recipe Identity(Recipe r) => r with
        {
            Id = Guid.Empty,
            Preset = r.Look?.Key,
            NativeData = r.Look is { Key.Length: > 0 } ? null : r.NativeData
        };
        var known = saved.Select(Identity).ToHashSet();
        var defaults = NikonLook.Catalog.Select(p => p.Recipe()).Concat(extras);
        return saved.Concat(defaults.Where(r => known.Add(Identity(r)))).ToArray();
    }

    private static readonly HttpClient Http=new(){Timeout=TimeSpan.FromSeconds(25)};
    private const string Repo="https://api.github.com/repos/shouryan01/Nikon-Recipes";
    private sealed record Cache(string Tree,Dictionary<string,string> Files);
    private static string CachePath(Library lib)=>Path.Combine(Path.GetDirectoryName(lib.BankPath)!,"catalog-cache.json");
    private static Cache Read(Library lib)
    {
        var path=CachePath(lib);
        if(File.Exists(path))
        {
            try{return JsonSerializer.Deserialize<Cache>(File.ReadAllText(path))??new("",[]);}
            catch(JsonException){ }
        }
        return new("",[]);
    }
    public static IEnumerable<Recipe> Extras(Library lib)
    {
        foreach(var payload in Read(lib).Files.Values.Where(s=>s.Length>0))
        {
            Recipe? recipe;
            try{recipe=NikonLook.Import(Convert.FromBase64String(payload));}
            catch(Exception e) when(e is InvalidDataException or FormatException){continue;}
            yield return recipe;
        }
    }
    private static string GitBlob(byte[] data)
    {
        using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA1);
        hash.AppendData(Encoding.ASCII.GetBytes($"blob {data.Length}\0"));hash.AppendData(data);
        return Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant();
    }
    private static async Task<JsonDocument> Get(string url)
    {
        using var request=new HttpRequestMessage(HttpMethod.Get,url);
        request.Headers.UserAgent.Add(new ProductInfoHeaderValue("ZfRecipeStudio","0.2"));
        using var response=await Http.SendAsync(request);response.EnsureSuccessStatusCode();
        using var stream=await response.Content.ReadAsStreamAsync();return await JsonDocument.ParseAsync(stream);
    }
    public static async Task<int> Refresh(Library lib)
    {
        using var tree=await Get(Repo+"/git/trees/main?recursive=1");var root=tree.RootElement;
        if(root.GetProperty("truncated").GetBoolean())throw new InvalidDataException("GitHub returned an incomplete catalog.");
        var previous=Read(lib);
        var revision=root.GetProperty("sha").GetString()!;
        if(previous.Tree==revision)return previous.Files.Values.Count(x=>x.Length>0);
        var shipped=NikonLook.Catalog.Select(p=>GitBlob(p.File)).ToHashSet();
        var next=new Dictionary<string,string>();
        foreach(var item in root.GetProperty("tree").EnumerateArray())
        {
            string path=item.GetProperty("path").GetString()!, sha=item.GetProperty("sha").GetString()!;
            if(!path.EndsWith(".np3",StringComparison.OrdinalIgnoreCase)||sha.Length!=40||!sha.All(Uri.IsHexDigit)||
                item.GetProperty("type").GetString()!="blob"||item.GetProperty("size").GetInt64()>65536||shipped.Contains(sha)||next.ContainsKey(sha))continue;
            if(previous.Files.TryGetValue(sha,out var cached)){next.Add(sha,cached);continue;}
            using var blob=await Get(Repo+"/git/blobs/"+sha);
            var data=Convert.FromBase64String(blob.RootElement.GetProperty("content").GetString()!);
            if(GitBlob(data)!=sha)throw new InvalidDataException("The downloaded preset does not match the catalog.");
            try{NikonLook.Import(data);next[sha]=Convert.ToBase64String(data);}
            catch(InvalidDataException){next[sha]="";} // Other NP3 base profiles are outside this Flexible Color catalog.
        }
        var file=CachePath(lib);Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        StudioWindow.AtomicBytes(file,JsonSerializer.SerializeToUtf8Bytes(new Cache(revision,next)));
        return next.Values.Count(s=>s.Length>0);
    }
}
