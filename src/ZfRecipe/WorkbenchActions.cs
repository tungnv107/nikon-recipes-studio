using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;

namespace ZfRecipe;

public partial class StudioWindow
{
    private async Task<string?> Folder(string title) =>
        (await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions{Title=title})).FirstOrDefault()?.TryGetLocalPath();
    private async Task<string?> SavePath(string title,string suggested,string ext) =>
        (await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions{Title=title,SuggestedFileName=suggested,DefaultExtension=ext}))?.TryGetLocalPath();

    private async Task<string?> Options(string title,params string[] items)
    {
        var window=new Window{Title=title,Width=360,SizeToContent=SizeToContent.Height,CanResize=false,WindowStartupLocation=WindowStartupLocation.CenterOwner};
        var panel=new StackPanel{Margin=new Thickness(15),Spacing=5};
        foreach(var item in items)
        {
            var button=new Button{Content=item,HorizontalAlignment=HorizontalAlignment.Stretch};
            button.Click+=(_,_)=>window.Close(item); panel.Children.Add(button);
        }
        window.Content=panel;
        return await window.ShowDialog<string?>(this);
    }

    private async Task NikonExport()
    {
        var r=Current().Validate();
        var choice=await Options("Nikon Picture Control","Save NP3 file…","Write to memory card…","Write all nine slots to card…","Verify files on card…","Import Flexible Color NP3…","Shooting settings card");
        if(choice==null)return;
        if(choice.StartsWith("Shooting")){await ShowCard();return;}
        if(choice.StartsWith("Import"))
        {
            var file=await Pick("Import Flexible Color",new FilePickerFileType("Flexible Color NP3"){Patterns=["*.np3","*.NP3"],AppleUniformTypeIdentifiers=["public.data"]});
            if(file==null)return;
            if(new FileInfo(file).Length>65536)throw new InvalidDataException("The NP3 file is too large.");
            var entry=NikonLook.Import(await File.ReadAllBytesAsync(file));
            if(await MayReplace()) Edit(entry,"NP3 imported. Save the recipe to add it to your library.");
            return;
        }
        if(choice.StartsWith("Save"))
        {
            var path=await SavePath("Export Picture Control","PICCON01.NP3","NP3");
            if(path==null)return;
            AtomicBytes(path,NikonOutput.Encode(r)); Status.Text="Exported "+Path.GetFileName(path);return;
        }
        var root=await CardRoot(); if(root==null)return;
        if(choice.StartsWith("Verify"))
        {
            var dir=Path.Combine(root,"NIKON","CUSTOMPC");
            var files=Directory.Exists(dir)?Directory.GetFiles(dir).Where(p=>Path.GetExtension(p).Equals(".np3",StringComparison.OrdinalIgnoreCase)).ToArray():[];
            var wanted=NikonOutput.Encode(r);
            var matches=files.Where(p=>new FileInfo(p).Length==wanted.Length && File.ReadAllBytes(p).SequenceEqual(wanted)).Select(Path.GetFileName);
            await Dialog("Verify card",$"{files.Length} NP3 files.\nByte-for-byte matches for the current recipe: "+(string.Join(", ",matches) is { Length: >0 } m?m:"No matches"),"OK","Close",false);
            return;
        }
        if(choice.StartsWith("Write all"))
        {
            var slots=bank.Slots.ToArray();slots[slot]=r;
            var added=NikonOutput.BankToCard(root,slots);
            Status.Text=$"Wrote and verified {added.Length} NP3 files · {root}";return;
        }
        var written=NikonOutput.ToCard(root,r);
        if(!File.ReadAllBytes(written).SequenceEqual(NikonOutput.Encode(r)))throw new IOException("The file on the card differs from the exported data.");
        Status.Text="Wrote and verified "+written;
    }
    private string? cardRoot;
    private async Task<string?> CardRoot()=>cardRoot!=null && Directory.Exists(cardRoot)?cardRoot:await Folder("Choose the root folder of the memory card");
    private async Task ScanCard()
    {
        var found=DriveInfo.GetDrives().Where(d=>d.IsReady && Directory.Exists(Path.Combine(d.RootDirectory.FullName,"NIKON","CUSTOMPC"))).Select(d=>d.RootDirectory.FullName).ToArray();
        var choice=await Options("Select a Nikon memory card",[..found,"Choose card root…"]);
        if(choice==null)return;
        var root=choice=="Choose card root…"?await Folder("Choose the root folder of the Nikon card"):choice;
        if(root==null)return;
        var dir=Path.Combine(root,"NIKON","CUSTOMPC");
        cardRoot=root;
        var files=Directory.Exists(dir)?Directory.GetFiles(dir).Where(p=>new[]{".np3",".np2",".ncp"}.Contains(Path.GetExtension(p).ToLowerInvariant())).ToArray():[];
        if(await Dialog("Nikon memory card",$"{root}\n{files.Length} Picture Control files in NIKON/CUSTOMPC.\n"+string.Join("\n",files.Select(Path.GetFileName)),"Back up to ZIP…","Close",true))
        {
            var zip=await SavePath("Back up Picture Controls","Nikon-CustomPC.zip","zip");if(zip==null)return;
            var tmp=zip+"."+Guid.NewGuid().ToString("N")+".tmp";
            try
            {
                using(var archive=System.IO.Compression.ZipFile.Open(tmp,System.IO.Compression.ZipArchiveMode.Create))
                    foreach(var f in files)System.IO.Compression.ZipFileExtensions.CreateEntryFromFile(archive,f,"NIKON/CUSTOMPC/"+Path.GetFileName(f));
                File.Move(tmp,zip,true);
            }finally{File.Delete(tmp);}
        }
        Status.Text=$"Selected {root} · {files.Length} Picture Control files.";
    }
    internal static void AtomicBytes(string path,byte[] data)
    {
        var tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{File.WriteAllBytes(tmp,data);File.Move(tmp,path,true);}finally{File.Delete(tmp);}
    }
    private async Task RandomBank()
    {
        if(!await Dialog("Random 9","Replace all nine local slots with random recipes? A backup of the current bank will be saved.","Random 9","Keep current",false))return;
        var current=Current().Validate();
        var snapshot=bank.Slots.ToArray();snapshot[slot]=current;
        library.SaveBank(bank with {Slots=snapshot});
        var entries=NikonLook.Catalog.ToArray();Random.Shared.Shuffle(entries);
        var next=new BenchPack("zf-pack/1","Random 9",entries.Take(9).Select(x=>x.Recipe() with {Id=Guid.NewGuid()}).ToArray());
        library.SaveBank(next);bank=next;Edit(bank.Slots[slot],"Assigned nine random recipes. Restore the previous bank from Collections.");
    }
    private async Task ShowCollections()
    {
        var choice=await Options("Collections · "+bank.Name,"Save as collection…","Local collections…","Export C1–C9 pack…","Open collection file…","Restore previous bank","Export recipe JSON…","Import recipe JSON…");
        if(choice==null)return;
        if(choice.StartsWith("Save as")){await SaveCollection();return;}
        if(choice.StartsWith("Local")){await ManageCollections();return;}
        if(choice.StartsWith("Import recipe")){await ImportRecipe();return;}
        var current=Current().Validate();
        if(choice.StartsWith("Export recipe")){await Export(current.ToJson(),"json",current.Name);return;}
        if(choice.StartsWith("Export C1"))
        {
            var path=await SavePath("Save collection",bank.Name+".zfpack","zfpack"); if(path==null)return;
            var slots=bank.Slots.ToArray();slots[slot]=current;
            var pack=bank with {Name=Path.GetFileNameWithoutExtension(path),Slots=slots};
            AtomicBytes(path,System.Text.Encoding.UTF8.GetBytes(pack.Encode()));Status.Text="Exported "+Path.GetFileName(path);return;
        }
        var restore=choice.StartsWith("Restore");
        var target=restore?Path.Combine(Path.GetDirectoryName(library.BankPath)!,"previous.zfpack"):
            await Pick("Open collection",new FilePickerFileType("Nikon Zf pack"){Patterns=["*.zfpack"],AppleUniformTypeIdentifiers=["public.data"]});
        if(target==null)return;
        if(!File.Exists(target))throw new IOException("There is no saved bank to restore.");
        if(new FileInfo(target).Length>1_000_000)throw new InvalidDataException("The collection file is too large.");
        var selected=BenchPack.Parse(await File.ReadAllTextAsync(target));
        if(!await Dialog("Load collection",$"Replace all nine slots with “{selected.Name}”?","Load nine slots","Cancel",false))return;
        var backup=bank.Slots.ToArray();backup[slot]=current;
        library.SaveBank(bank with {Slots=backup});
        library.SaveBank(selected);bank=selected;Edit(bank.Slots[slot],"Loaded "+bank.Name);
    }

    private string CollectionDirectory=>Path.Combine(Path.GetDirectoryName(library.BankPath)!,"collections");
    private async Task<BenchPack?> EditPackDetails(BenchPack pack)
    {
        var win=new Window{Title="Collection details",Width=420,SizeToContent=SizeToContent.Height,WindowStartupLocation=WindowStartupLocation.CenterOwner};
        var name=new TextBox{Text=pack.Name,MaxLength=80,Watermark="Collection name"};var author=new TextBox{Text=pack.Author,MaxLength=100,Watermark="Author"};
        var notes=new TextBox{Text=pack.Notes,MaxLength=1024,Watermark="Notes",AcceptsReturn=true,Height=70};
        var save=new Button{Content="Save collection"};
        save.Click+=(_,_)=>{if(!string.IsNullOrWhiteSpace(name.Text))win.Close(pack with{Name=name.Text.Trim(),Author=author.Text??"",Notes=notes.Text??""});};
        win.Content=new StackPanel{Margin=new Thickness(15),Spacing=6,Children={new TextBlock{Text="Collection name"},name,new TextBlock{Text="Author"},author,new TextBlock{Text="Notes"},notes,save}};
        return await win.ShowDialog<BenchPack?>(this);
    }
    private async Task SaveCollection()
    {
        var slots=bank.Slots.ToArray();slots[slot]=Current().Validate();
        var pack=await EditPackDetails(bank with {Slots=slots});if(pack==null)return;
        Directory.CreateDirectory(CollectionDirectory);
        AtomicBytes(Path.Combine(CollectionDirectory,Guid.NewGuid().ToString("N")+".zfpack"),System.Text.Encoding.UTF8.GetBytes(pack.Encode()));
        Status.Text="Saved collection "+pack.Name;
    }
    private async Task ManageCollections()
    {
        var files=Directory.Exists(CollectionDirectory)?Directory.GetFiles(CollectionDirectory,"*.zfpack"):[];
        if(files.Length==0){await Dialog("Collections","There are no saved collections on this computer.","OK","Close",false);return;}
        var packs=files.Select(f=>(Path:f,Pack:BenchPack.Parse(File.ReadAllText(f)))).OrderBy(x=>x.Pack.Name).ToArray();
        var labels=packs.Select((p,i)=>$"{i+1}. {p.Pack.Name} · {p.Pack.Author}").ToArray();
        var pick=await Options("Collections",labels);if(pick==null)return;
        var selected=packs[Array.IndexOf(labels,pick)];
        var act=await Options(selected.Pack.Name,"Load into C1–C9","Edit details","Delete collection");
        if(act=="Load into C1–C9")
        {
            if(!await Dialog("Load collection", $"Replace all nine slots with “{selected.Pack.Name}”?","Load","Cancel",false))return;
            var saved=bank.Slots.ToArray();saved[slot]=Current().Validate();
            library.SaveBank(bank with{Slots=saved});library.SaveBank(selected.Pack);
            bank=selected.Pack;Edit(bank.Slots[slot],"Loaded "+bank.Name);
        }
        else if(act=="Edit details")
        {
            var updated=await EditPackDetails(selected.Pack);if(updated!=null)AtomicBytes(selected.Path,System.Text.Encoding.UTF8.GetBytes(updated.Encode()));
        }
        else if(act=="Delete collection" && await Dialog("Delete collection",$"Delete “{selected.Pack.Name}” from your local library?","Delete","Keep current",false))File.Delete(selected.Path);
    }

    private async Task ShowLibrary()
    {
        var saved=library.Read().Select(e=>e.Entry).OfType<Recipe>().ToList();
        var candidates=CommunityCatalog.LibraryEntries(saved,CommunityCatalog.Extras(library));
        var selected=await LibraryPicker(candidates,saved.Count);
        if(selected!=null && await MayReplace())
            Edit(saved.Contains(selected)?selected:selected with {Id=Guid.NewGuid()},"Selected "+selected.Name+" · Save to assign it to this slot.");
    }

    private async Task<Recipe?> LibraryPicker(Recipe[] candidates,int savedCount)
    {
        var window=new Window{Title="Recipe Library",Width=750,Height=610,MinWidth=520,MinHeight=330,WindowStartupLocation=WindowStartupLocation.CenterOwner};
        var root=new DockPanel{Margin=new Thickness(14)};
        var search=new TextBox{Watermark="Search recipes or creators…"};
        var filter=new CheckBox{Content=$"My library ({savedCount})"};
        var head=new Grid{ColumnDefinitions=new ColumnDefinitions("*,Auto,Auto"),ColumnSpacing=10,Margin=new Thickness(0,0,0,10)};
        var refresh=new Button{Content="Sync catalog"};
        refresh.Click+=async(_,_)=>
        {
            refresh.IsEnabled=false;
            try{var n=await CommunityCatalog.Refresh(library);Status.Text=$"Catalog updated · {n} additional presets.";window.Close();}
            catch(Exception e) when(e is HttpRequestException or IOException or InvalidDataException or TaskCanceledException or System.Text.Json.JsonException)
            {Status.Text="Using the offline library. "+e.Message;refresh.Content="Retry sync";}
            finally{refresh.IsEnabled=true;}
        };
        head.Children.Add(search);head.Children.Add(filter);Grid.SetColumn(filter,1);head.Children.Add(refresh);Grid.SetColumn(refresh,2);DockPanel.SetDock(head,Dock.Top);root.Children.Add(head);
        var pager=new StackPanel{Orientation=Orientation.Horizontal,Spacing=8,HorizontalAlignment=HorizontalAlignment.Center};
        var prev=new Button{Content="‹"};var next=new Button{Content="›"};var count=new TextBlock{VerticalAlignment=VerticalAlignment.Center};
        pager.Children.Add(prev);pager.Children.Add(count);pager.Children.Add(next);DockPanel.SetDock(pager,Dock.Bottom);root.Children.Add(pager);
        var grid=new Grid{ColumnDefinitions=new ColumnDefinitions("*,*,*"),RowDefinitions=new RowDefinitions("*,*,*"),ColumnSpacing=6,RowSpacing=6,Margin=new Thickness(0,0,0,8)};
        root.Children.Add(grid); window.Content=root;
        using var thumbnails = new LibraryThumbnails(window, photos[photo], source);
        int page=0;
        void Draw()
        {
            thumbnails.Clear();
            grid.Children.Clear();
            var needle=search.Text?.Trim()??"";
            var matches=(filter.IsChecked==true?candidates.Take(savedCount):candidates).Where(r=>(r.Name+" "+r.Look?.Author).Contains(needle,StringComparison.OrdinalIgnoreCase)).ToArray();
            int pages=Math.Max(1,(matches.Length+8)/9);page=Math.Clamp(page,0,pages-1);count.Text=$"{matches.Length} recipe   ·   {page+1} / {pages}";
            prev.IsEnabled=page>0;next.IsEnabled=page<pages-1;
            int n=0;
            foreach(var item in matches.Skip(page*9).Take(9))
            {
                var details=new StackPanel{Margin=new Thickness(6,3),Children={new TextBlock{Text=item.Name,FontWeight=FontWeight.SemiBold,TextTrimming=TextTrimming.CharacterEllipsis},new TextBlock{Text=item.Look?.Author??item.Profile,FontSize=11}}};
                var image = new Image { Stretch = Stretch.Fill };
                RenderOptions.SetBitmapInterpolationMode(image, BitmapInterpolationMode.HighQuality);
                var viewport = new Border { Child = image, ClipToBounds = true };
                var card=new DockPanel();DockPanel.SetDock(details,Dock.Bottom);card.Children.Add(details);card.Children.Add(viewport);
                thumbnails.Add(item, viewport, image);
                var button=new Button{Content=card,Padding=new Thickness(0),HorizontalAlignment=HorizontalAlignment.Stretch,VerticalAlignment=VerticalAlignment.Stretch,HorizontalContentAlignment=HorizontalAlignment.Stretch,VerticalContentAlignment=VerticalAlignment.Stretch};
                button.Click+=(_,_)=>window.Close(item);Grid.SetRow(button,n/3);Grid.SetColumn(button,n%3);grid.Children.Add(button);n++;
            }
        }
        filter.IsCheckedChanged+=(_,_)=>{page=0;Draw();};search.TextChanged+=(_,_)=>{page=0;Draw();};
        prev.Click+=(_,_)=>{page--;Draw();};next.Click+=(_,_)=>{page++;Draw();};
        Draw();
        return await window.ShowDialog<Recipe?>(this);
    }
}
