using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using SkiaSharp;
using ZfRecipe;

internal static class Program
{
    private static void Check(bool ok, string label)
    {
        if (!ok) throw new InvalidOperationException(label);
        Console.WriteLine("OK  " + label);
    }

    [STAThread]
    private static void Main(string[] args)
    {
        AppBuilder.Configure<StudioApp>().UsePlatformDetect().WithInterFont().SetupWithoutStarting();
        var folder = Directory.CreateTempSubdirectory("zf-studio-check-");
        try
        {
            var recipe = new Recipe { Name = "Nắng chiều", Profile = "Neutral", WhiteBalance = "Choose color temperature",
                Kelvin = 6200, Contrast = -2, Saturation = 1, Hue = -1, Amber = 2, Magenta = -1, ActiveDLighting = "Low" };
            Check(Recipe.Parse(recipe.ToJson()) == recipe, "Cross-platform JSON round trip including Vietnamese text");
            Check(recipe.Card().Contains("6200 K") && recipe.Card().Contains("A2 (A–B), G1 (G–M)") &&
                recipe.Card().Contains("Active D-Lighting: Low"), "Camera card and WB axes");
            try { (recipe with { Hue = 4 }).ToJson(); throw new Exception("Range validation failed"); }
            catch (InvalidDataException) { Check(true, "Reject unsupported camera values"); }
            try { Recipe.Parse("{}"); throw new Exception("Schema validation failed"); }
            catch (System.Text.Json.JsonException) { Check(true, "Reject unrelated JSON"); }
            var lib = new Library(folder.FullName);
            lib.Save(recipe);
            lib.Save(recipe with { Saturation = 2 });
            Check(lib.Read().Single().Entry?.Saturation == 2, "Atomic update of an existing library recipe");
            File.WriteAllText(Path.Combine(folder.FullName, "bad.json"), "{");
            Check(lib.Read().Count(item => item.Entry != null) == 1, "Recover valid entries alongside malformed files");

            using var chart = Preview.Chart();
            using var raw = Preview.Render(chart, new Recipe(), true);
            using var adjusted = Preview.Render(chart, recipe);
            using var originalStream = new MemoryStream();
            using var editedStream = new MemoryStream();
            raw.Save(originalStream);
            adjusted.Save(editedStream);
            originalStream.Position = editedStream.Position = 0;
            using var a = SKBitmap.Decode(originalStream);
            using var b = SKBitmap.Decode(editedStream);
            Check(a.GetPixel(50, 50) != b.GetPixel(50, 50), "Preview changes actual pixels");
            foreach (var format in new[] { SKEncodedImageFormat.Png, SKEncodedImageFormat.Jpeg })
            {
                var path = Path.Combine(folder.FullName, "sample." + format);
                using var img = SKImage.FromBitmap(chart);
                using var data = img.Encode(format, 90);
                File.WriteAllBytes(path, data.ToArray());
                using var loaded = Preview.Load(path);
                Check(loaded.Width == chart.Width && loaded.Height == chart.Height, format + " photo input");
            }

            var presets = NikonLook.Catalog;
            Check(presets.Length == 353 && presets.Select(p=>p.Key).Distinct().Count()==presets.Length,
                "Bundled Nikon catalog has unique persistent identifiers");
            Check(presets.All(p=>NikonOutput.Encode(p.Recipe()).SequenceEqual(p.File)),
                "Every unedited Nikon sample exports byte-for-byte identically");
            var additions = presets.Skip(264).ToArray();
            var previousPack = additions.Take(81).Select(p => p.Recipe() with
            {
                Id = Guid.NewGuid(), Preset = null, NativeData = Convert.ToBase64String(p.File)
            }).ToArray();
            Check(CommunityCatalog.LibraryEntries([], []).Length == 353 &&
                additions.Count(p => p.Author == "good-news-everyone") == 8,
                "Fresh offline library includes all community presets");
            var upgraded = CommunityCatalog.LibraryEntries(previousPack, [previousPack[0]]);
            Check(upgraded.Length == 353 && upgraded.Take(81).SequenceEqual(previousPack) &&
                previousPack[0].Look?.Author == "yunmin311",
                "Legacy JSON imports retain My library membership and creator without duplicate defaults");
            Check(CommunityCatalog.LibraryEntries([previousPack[0] with { Amber = 1 }], []).Length == 354,
                "A personal white balance variant remains available alongside the factory recipe");
            var look = presets[0]; var changed=look.Recipe() with {Saturation=16};
            var native=NikonOutput.Encode(changed);
            Check(native[look.Records[0x1e00]]==144 && native.Zip(look.File).Count(v=>v.First!=v.Second)==1,
                "Edited Flexible Color saturation changes exactly one native field");
            Check(NikonOutput.Encode(changed with {Amber=3,ActiveDLighting="High"}).SequenceEqual(native),
                "Camera-only settings stay outside NP3");
            var imported=NikonLook.Import(native);
            Check(NikonOutput.Encode(Recipe.Parse(imported.ToJson())).SequenceEqual(native),"Imported NP3 survives cross-platform JSON transfer");
            try{NikonLook.Import(new byte[67]);throw new Exception("Accepted invalid native file");}
            catch(InvalidDataException){Check(true,"Reject invalid NP3 import");}
            var allCard=NikonOutput.BankToCard(Path.Combine(folder.FullName,"all-slots"),BenchPack.Default().Slots);
            Check(allCard.Length==9 && allCard.Select(File.ReadAllBytes).Zip(NikonLook.All).All(x=>x.First.SequenceEqual(x.Second.File)),
                "Verified nine-slot card export");
            using(var sample=SKImage.FromBitmap(chart))
            {
                var file=Path.Combine(folder.FullName,"roundtrip.jpg");
                File.WriteAllBytes(file,JpegOutput.Encode(sample,imported,"asset:chart"));
                Check(JpegOutput.ReadRecipe(file)==imported,"Photo to recipe reads edited native recipe from exported JPEG");
            }
            if(args.Length>2)
            {
                Directory.CreateDirectory(args[2]);
                File.WriteAllBytes(Path.Combine(args[2],"custom.NP3"),NikonOutput.Encode(recipe));
                File.WriteAllBytes(Path.Combine(args[2],"flex.NP3"),native);
            }
            var card1=NikonOutput.ToCard(folder.FullName,recipe);
            var card2=NikonOutput.ToCard(folder.FullName,changed);
            Check(card1.EndsWith("PICCON01.NP3") && card2.EndsWith("PICCON02.NP3") &&
                File.ReadAllBytes(card2).SequenceEqual(native),"Card naming, collision avoidance and binary readback");
            Check(BenchPack.Parse(BenchPack.Default().Encode()).Slots.SequenceEqual(BenchPack.Default().Slots),
                "Nine-slot collection round trip");
            var bank=BenchPack.Default();bank.Slots[0]=recipe;lib.SaveBank(bank);lib.SaveBank(bank);
            Check(File.Exists(Path.Combine(Path.GetDirectoryName(lib.BankPath)!,"previous.zfpack")),"Bank backup");
            foreach(var profile in Recipe.Profiles)
            {
                var bytes=NikonOutput.Encode(recipe with {Profile=profile});
                Check(bytes.AsSpan(0,4).SequenceEqual("NCP\0"u8) && bytes.AsSpan(12,4).SequenceEqual("0300"u8),
                    "Classic NP3 container · "+profile);
            }
            var win = new StudioWindow(lib);
            T Control<T>(string name) where T : Control => win.FindControl<T>(name)!;
            void Click(string name) => Control<Button>(name).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            win.Show();
            Dispatcher.UIThread.RunJobs();
            Check(win.Icon != null, "Native editor window uses the application icon");
            Check(Control<TextBox>("RecipeName").Text == recipe.Name && Control<NumericUpDown>("Temperature").Value == 6200,
                "Open a saved bank in the native editor");
            Control<TextBox>("RecipeName").Text = "Phiên bản mới";
            Click("SaveButton");
            Check(lib.Read().Any(x => x.Entry?.Name == "Phiên bản mới"), "Save through the window command");
            ComparisonChecks.Run(win);
            LibraryPreviewChecks.Run(win);
            Click("NextSlot");
            Check(Control<Dial>("BankDial").Value==2 && Control<TextBox>("RecipeName").Text=="Portra","Slot selector loads original sample");
            var sat=Control<Dial>("SaturationDial").Value;
            Click("SatMinus"); Check(Control<Dial>("SaturationDial").Value==sat-1,"Tactile dial step");
            Click("SatPlus");
            Control<BalancePad>("Pad").Set(3,-2);Check(Control<TextBlock>("ShiftValue").Text=="A3  G2","WB grid axes");
            Click("ResetPad"); Click("DarkroomButton");
            Check(Control<StackPanel>("Filmstrip").Children.Count==3 && Control<StackPanel>("DarkTools").IsVisible,"Darkroom entry and media strip");
            Click("DarkroomButton");
            win.Close();
            if(args.Length>0)
            {
                var fresh=new StudioWindow(new Library(Path.Combine(folder.FullName,"fresh")));
                fresh.Show();Dispatcher.UIThread.RunJobs();
                fresh.FindControl<Button>("NextSlot")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                var size=fresh.ClientSize;
                using var shot=new Avalonia.Media.Imaging.RenderTargetBitmap(new PixelSize((int)size.Width,(int)size.Height));
                fresh.UpdateLayout();shot.Render(fresh);shot.Save(args[0]);
                fresh.Width=880;fresh.Height=600;fresh.UpdateLayout();
                var last=fresh.FindControl<Button>("OutputButton")!;
                var pos=last.TranslatePoint(new Point(last.Bounds.Width,0),fresh);
                Check(pos?.X<=fresh.ClientSize.Width+1,"Output action fits smaller window");
                fresh.Close();
            }
            if(args.Length>1)
            {
                using var nef=Preview.Load(args[1],true);
                Check(nef.Width>3000 && nef.Height>2000,"Full-size Nikon NEF development");
                using var sample=SKImage.FromBitmap(nef);
                string jpg=Path.Combine(folder.FullName,"nef-export.jpg");
                File.WriteAllBytes(jpg,JpegOutput.Encode(sample,recipe,args[1]));
                var metadata=MetadataExtractor.ImageMetadataReader.ReadMetadata(jpg);
                Check(metadata.OfType<MetadataExtractor.Formats.Exif.ExifIfd0Directory>().Any(d=>d.Tags.Any(t=>t.Description?.Contains("Z f",StringComparison.OrdinalIgnoreCase)==true)) &&
                    JpegOutput.ReadRecipe(jpg)==recipe,"Exported JPEG retains Zf capture metadata and recipe");
            }
        }
        finally { folder.Delete(true); }
    }
}
