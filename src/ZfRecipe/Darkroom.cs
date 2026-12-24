using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using MetadataExtractor;
using MetadataExtractor.Formats.Exif.Makernotes;
using SkiaSharp;

namespace ZfRecipe;

public partial class StudioWindow
{
    private bool darkroom;
    private bool exporting;
    private readonly List<Bitmap> stripImages=[];
    private int stripGeneration;
    private static bool Supported(string f)=>Path.GetExtension(f).ToLowerInvariant() is ".jpg" or ".jpeg" or ".png" or ".nef";
    private Task ShowDarkroom()
    {
        darkroom=!darkroom;
        Deck.IsVisible=true;
        DarkTools.IsVisible=darkroom;
        DarkroomButton.Content=darkroom?"× Darkroom":"Darkroom";
        CompareToggle.IsChecked=darkroom;
        if(darkroom) DrawStrip();
        return Task.CompletedTask;
    }

    private void SetupDarkroom()
    {
        MediaFilter.ItemsSource=new[]{"All","RAW","JPEG / PNG"};MediaFilter.SelectedIndex=0;
        MediaFilter.SelectionChanged+=(_,_)=>DrawStrip();
        FolderButton.Click+=async (_,_)=>await Guard(async ()=>
        {
            var path=await Folder("Open photo folder");if(path!=null)await Ingest([path]);
        });
        JpegButton.Click+=async (_,_)=>await Guard(()=>SaveJpegs(false));
        BatchButton.Click+=async (_,_)=>await Guard(()=>SaveJpegs(true));
        ResetRecipe.Click+=async (_,_)=>{if(await MayReplace()) Edit(baseline,"Recipe adjustments reset.");};
        Stage.DoubleTapped+=(_,_)=>Zoom();
        ZoomButton.Click+=(_,_)=>Zoom();
        DragDrop.SetAllowDrop(this,true);
        AddHandler(DragDrop.DragOverEvent,(_,e)=>e.DragEffects=e.DataTransfer.Contains(DataFormat.File)?DragDropEffects.Copy:DragDropEffects.None);
        AddHandler(DragDrop.DropEvent,async (_,e)=>
        {
            var files=e.DataTransfer.TryGetFiles()?.Select(f=>f.Path.LocalPath).ToArray()??[];
            if(files.Length>0)await Guard(()=>Ingest(files));
        });
        Closed+=(_,_)=>{imageRequest++;stripGeneration++;foreach(var img in stripImages)img.Dispose();};
        ScalingChanged += (_, _) => { if (darkroom) DrawStrip(); };
    }
    private void Zoom(){Deck.IsVisible=!Deck.IsVisible;ZoomButton.Content=Deck.IsVisible?"Zoom":"Fit view";}
    private async Task Ingest(IEnumerable<string> paths)
    {
        var files=paths.SelectMany(p=>System.IO.Directory.Exists(p)?System.IO.Directory.EnumerateFiles(p):new[]{p})
            .Where(Supported).Distinct().OrderBy(p=>p,StringComparer.OrdinalIgnoreCase).ToList();
        if(files.Count==0)throw new InvalidDataException("This folder contains no JPEG, PNG, or NEF photos.");
        var first=await Task.Run(()=>LoadPhoto(files[0]));
        photos.Clear();photos.AddRange(files);photo=0;
        imageRequest++;SetPhoto(0,first);if(!darkroom)await ShowDarkroom();
    }
    private bool VisiblePhoto(string p)=>MediaFilter.SelectedIndex switch
    { 1=>p.EndsWith(".nef",StringComparison.OrdinalIgnoreCase),2=>!p.EndsWith(".nef",StringComparison.OrdinalIgnoreCase),_=>true };

    private void DrawStrip()
    {
        int generation=++stripGeneration;
        Filmstrip.Children.Clear();foreach(var img in stripImages)img.Dispose();stripImages.Clear();
        var items=photos.Select((p,i)=>(p,i)).Where(x=>VisiblePhoto(x.p)).ToArray();
        var thumbnails=new List<(string Path, Image Image)>();
        // Keep the current photo within reach even in folders with thousands of files.
        int center=Math.Max(0,Array.FindIndex(items,x=>x.i==photo)), start=Math.Max(0,Math.Min(center-6,items.Length-14));
        foreach(var (p,i) in items.Skip(start).Take(14))
        {
            var title=PhotoName(p);
            var thumb=new Image{Height=28,Width=86,Stretch=Stretch.UniformToFill};
            thumbnails.Add((p,thumb));
            var panel=new StackPanel{Width=86,Children={thumb,new TextBlock{Text=title,TextTrimming=TextTrimming.CharacterEllipsis,FontSize=10}}};
            var button=new Button{Content=panel,BorderBrush=Brush.Parse(i==photo?"#E9A55B":"#404147")};
            button.Click+=async (_,_)=>await Guard(()=>SelectPhoto(i));
            Filmstrip.Children.Add(button);
        }
        BatchButton.Content=$"Batch ({items.Length})";
        _=LoadThumbnails(thumbnails,generation, PixelSize.FromSize(new Size(86,28), RenderScaling));
    }
    private async Task LoadThumbnails(List<(string Path,Image Image)> items,int generation,PixelSize size)
    {
        foreach(var item in items)
        {
            try
            {
                var bitmap=await Task.Run(()=>
                {
                    using var sourceImage=LoadPhoto(item.Path);
                    using var small=Preview.CropThumbnail(sourceImage,size);
                    return Preview.Render(small,new Recipe(),true);
                });
                if(generation!=stripGeneration){bitmap.Dispose();return;}
                stripImages.Add(bitmap);item.Image.Source=bitmap;
            }
            catch(Exception ex) when(ex is IOException or InvalidDataException or UnauthorizedAccessException or System.ComponentModel.Win32Exception){ }
        }
    }

    private async Task SaveJpegs(bool batch)
    {
        if(exporting)return;
        var r=Current().Validate();
        var inputs=batch?photos.Where(VisiblePhoto).ToArray():new[]{photos[photo]};
        if(inputs.Length==0)return;
        string? dest=batch?await Folder("Choose a folder for exported JPEGs"):await SavePath("Export JPEG",Path.GetFileNameWithoutExtension(PhotoName(inputs[0]))+"-recipe.jpg","jpg");
        if(dest==null)return;
        exporting=true;BatchButton.IsEnabled=JpegButton.IsEnabled=false;
        int done=0;var errors=new List<string>();
        try
        {
            foreach(var p in inputs)
            {
                Status.Text=$"Exporting {done+errors.Count+1}/{inputs.Length} · {PhotoName(p)}";
                try
                {
                    await Task.Run(()=>
                    {
                        using var raw=LoadPhoto(p,true);
                        using var result=Preview.Develop(raw,r);
                        using var img=SKImage.FromBitmap(result);
                        var data=JpegOutput.Encode(img,r,p);
                        if(!batch) {AtomicBytes(dest,data);return;}
                        var stem=Path.Combine(dest,Path.GetFileNameWithoutExtension(PhotoName(p))+"-recipe");
                        var temp=Path.Combine(dest,Guid.NewGuid().ToString("N")+".tmp");
                        try
                        {
                            File.WriteAllBytes(temp,data);
                            for(int n=0;;n++)
                            {
                                var path=stem+(n==0?"":"-"+n)+".jpg";
                                try{File.Move(temp,path);break;}catch(IOException) when(File.Exists(path)){}
                            }
                        }finally{File.Delete(temp);}
                    });
                    done++;
                }
                catch(Exception ex) when(ex is IOException or InvalidDataException or UnauthorizedAccessException){errors.Add(PhotoName(p)+" · "+ex.Message);}
            }
            Status.Text=$"Exported {done}/{inputs.Length} JPEG.";
            if(errors.Count>0)await Dialog("Photos that could not be exported",string.Join("\n",errors.Take(12)),"OK","Close",true);
        }
        finally{exporting=false;BatchButton.IsEnabled=JpegButton.IsEnabled=true;}
    }

    private async Task AnalyzePhoto()
    {
        var path=await Pick("Photo → Recipe · Choose a reference photo",PhotoType);if(path==null)return;
        var pool=library.Read().Select(e=>e.Entry).OfType<Recipe>().Concat(NikonLook.Catalog.Select(x=>x.Recipe())).ToList();
        Recipe? match=JpegOutput.ReadRecipe(path);string mode=match==null?"":"Recovered the complete recipe embedded by Zf Recipe Studio.";
        try
        {
            var meta=ImageMetadataReader.ReadMetadata(path).OfType<NikonType2MakernoteDirectory>().FirstOrDefault()?.GetByteArray(0x23);
            if(match==null && meta?.Length>=28)
            {
                var name=System.Text.Encoding.ASCII.GetString(meta,8,20).TrimEnd('\0',' ');
                match=pool.FirstOrDefault(r=>r.Name.Equals(name,StringComparison.OrdinalIgnoreCase) ||
                    (r.Look is {} p && System.Text.Encoding.ASCII.GetString(p.File,p.Records[0x200],20).TrimEnd('\0',' ').Equals(name,StringComparison.OrdinalIgnoreCase)));
                if(match!=null)mode="Nikon MakerNote Picture Control name matches "+name;
            }
        }
        catch(Exception ex) when(ex is ImageProcessingException or IOException or ArgumentException){ }
        if(match==null)
        {
            Status.Text="Comparing the reference photo against recipes applied to the current image…";
            using var small=source.Resize(new SKImageInfo(40,32),SKFilterQuality.Medium);
            match=await Task.Run(()=>
            {
                using var target=LoadPhoto(path);using var sample=target.Resize(new SKImageInfo(40,32),SKFilterQuality.Medium);
                var signature=ColorSignature(sample);
                return pool.MinBy(r=>{using var edited=Preview.Develop(small,r);return ColorSignature(edited).Zip(signature,(a,b)=>(a-b)*(a-b)).Sum();})!;
            });
            mode="Estimated from color distributions. The current image was used to test each recipe. Photos of the same scene give a closer comparison.";
        }
        if(await Dialog("Photo → Recipe",mode+"\n\n"+match.Name+" · "+(match.Look?.Author??match.Profile),"Apply recipe","Close",false) && await MayReplace())
            Edit(match with {Id=Guid.NewGuid()},"Photo → Recipe match applied.");
    }
    private static double[] ColorSignature(SKBitmap image)
    {
        var bins=new double[24];
        foreach(var p in image.Pixels) {bins[p.Red/32]++;bins[8+p.Green/32]++;bins[16+p.Blue/32]++;}
        return bins;
    }
}
