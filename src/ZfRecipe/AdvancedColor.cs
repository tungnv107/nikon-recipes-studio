using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using System.Buffers.Binary;

namespace ZfRecipe;

public partial class StudioWindow
{
    private async Task AdvancedColor()
    {
        var current=Current().Validate();
        if(current.Look is not {} look)return;
        var bytes=NikonOutput.Encode(current);
        var win=new Window{Title="Flexible Color · "+current.Name,Width=540,Height=585,MinWidth=380,MinHeight=330,WindowStartupLocation=WindowStartupLocation.CenterOwner};
        var root=new DockPanel{Margin=new Thickness(16)};
        var tabs=new TabControl();
        var pages=new List<TabItem>();
        StackPanel Page(string header)
        {
            var fields=new StackPanel{Spacing=6,Margin=new Thickness(3,8)};
            pages.Add(new TabItem{Header=header,Content=new ScrollViewer{Content=fields}});
            return fields;
        }
        void Field(StackPanel panel,string title,int offset,int min,int max,int factor=1,bool angle=false)
        {
            var raw=angle?(BinaryPrimitives.ReadUInt16BigEndian(bytes.AsSpan(offset))&4095):bytes[offset]-128;
            var value=new NumericUpDown{Minimum=min,Maximum=max,Increment=1m/factor,Value=(decimal)raw/factor,
                FormatString=factor==1?"0":"0.##",Width=130};
            value.ValueChanged+=(_,_)=>
            {
                int n=(int)Math.Round((value.Value??0)*factor);
                if(angle)BinaryPrimitives.WriteUInt16BigEndian(bytes.AsSpan(offset),(ushort)((bytes[offset]&0xf0)<<8|n));
                else bytes[offset]=(byte)(128+n);
            };
            var row=new Grid{ColumnDefinitions=new ColumnDefinitions("*,Auto")};
            row.Children.Add(new TextBlock{Text=title,VerticalAlignment=VerticalAlignment.Center});Grid.SetColumn(value,1);row.Children.Add(value);panel.Children.Add(row);
        }
        void Heading(StackPanel target,string text)=>target.Children.Add(new TextBlock{Text=text,FontWeight=FontWeight.Bold,Margin=new Thickness(0,8,0,0)});
        var basePage=Page("Adjustments");
        Field(basePage,"Sharpening",look.Records[0x600],-3,9,4);
        Field(basePage,"Mid-range sharpening",look.Records[0x1600],-5,5,4);
        Field(basePage,"Clarity",look.Records[0x700],-5,5,4);
        if(!look.UsesCurve)
        {
            string[] names=["Highlights","Shadows","White level","Black level"];
            for(int i=0;i<4;i++)Field(basePage,names[i],look.Records[0x1a00+i*256],-100,100);
        }
        else Heading(basePage,"Tone curve from the original NP3");
        var blender=Page("Color Blender");
        string[] colors=["Red","Orange","Yellow","Green","Cyan","Blue","Purple","Magenta"];
        for(int i=0;i<colors.Length;i++)
        {
            Heading(blender,colors[i]);
            int o=look.Records[0x1f00]+3*i;
            Field(blender,"Hue",o,-100,100);Field(blender,"Chroma",o+1,-100,100);Field(blender,"Brightness",o+2,-100,100);
        }
        var grading=Page("Color Grading");
        int grade=look.Records[0x2000];
        for(int i=0;i<3;i++)
        {
            Heading(grading,new[]{"Highlights","Mid-tone","Shadows"}[i]);
            Field(grading,"Hue",grade+i*4,0,360,1,true);
            Field(grading,"Chroma",grade+i*4+2,-100,100);
            Field(grading,"Brightness",grade+i*4+3,-100,100);
        }
        Field(grading,"Blending",grade+16,0,100);Field(grading,"Balance",grade+18,-100,100);
        tabs.ItemsSource=pages;tabs.SelectedIndex=0;
        var apply=new Button{Content="Apply"};var cancel=new Button{Content="Cancel"};
        var buttons=new StackPanel{Orientation=Orientation.Horizontal,Spacing=8,HorizontalAlignment=HorizontalAlignment.Right,Children={cancel,apply}};
        DockPanel.SetDock(buttons,Dock.Bottom);root.Children.Add(buttons);root.Children.Add(tabs);win.Content=root;
        apply.Click+=(_,_)=>win.Close(true);cancel.Click+=(_,_)=>win.Close(false);
        if(await win.ShowDialog<bool>(this) && !bytes.SequenceEqual(NikonOutput.Encode(current)))
        {
            var edited=current with {NativeData=Convert.ToBase64String(bytes)};
            Edit(edited,"Flexible Color adjustments applied.");nativeChanged=true;Changed();
        }
    }
}
