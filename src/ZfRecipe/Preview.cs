using Avalonia.Media.Imaging;
using SkiaSharp;

namespace ZfRecipe;

internal static class Preview
{
    // Rows include skin tones, foliage, sky, primaries and a neutral ramp.
    private static readonly string[][] Swatches = [
        ["#705044","#b87f65","#dbad91","#ead2b8","#ad6958","#77454d"],
        ["#354739","#607454","#a2a576","#c5b89b","#9d795a","#785b48"],
        ["#344958","#567a8e","#9fb6bb","#c8cfcc","#83839b","#595679"],
        ["#af5654","#d39857","#d7bd6b","#66917d","#577c9b","#85637c"],
        ["#262625","#474745","#727270","#9c9c98","#c9c8c3","#eceae4"]
    ];

    public static SKBitmap Chart()
    {
        using var surface = new SKBitmap(840, 530);
        using var canvas = new SKCanvas(surface);
        using var paint = new SKPaint { IsAntialias = true };
        canvas.Clear(SKColor.Parse("#20211f"));
        for (var row = 0; row < Swatches.Length; row++)
            for (var col = 0; col < Swatches[row].Length; col++)
            {
                paint.Color = SKColor.Parse(Swatches[row][col]);
                canvas.DrawRoundRect(18 + col * 135, 18 + row * 100, 128, 93, 4, 4, paint);
            }
        return surface.Copy();
    }

    public static SKBitmap Load(string path, bool full = false)
    {
        if (Path.GetExtension(path).Equals(".nef", StringComparison.OrdinalIgnoreCase))
        {
            using var raw = RawPhoto.Decode(path,full);
            var ratio = full ? 1 : Math.Min(1,1200d/Math.Max(raw.Width,raw.Height));
            return ratio == 1 ? raw.Copy() : raw.Resize(new SKImageInfo(Math.Max(1,(int)(raw.Width*ratio)),Math.Max(1,(int)(raw.Height*ratio))),SKFilterQuality.Medium);
        }
        using var stream = File.OpenRead(path);
        using var codec = SKCodec.Create(stream) ?? throw new InvalidDataException("Unable to read this image.");
        if (codec.EncodedFormat is not (SKEncodedImageFormat.Jpeg or SKEncodedImageFormat.Png))
            throw new InvalidDataException("Choose a JPEG or PNG image.");
        var info = codec.Info;
        if ((long)info.Width * info.Height > 100_000_000) throw new InvalidDataException("The image exceeds 100 megapixels.");
        var scale = full ? 1f : Math.Min(1f, 1200f / Math.Max(info.Width, info.Height));
        var size = codec.GetScaledDimensions(scale);
        using var decoded = SKBitmap.Decode(codec, new SKImageInfo(size.Width, size.Height))
            ?? throw new InvalidDataException("Invalid image data.");
        var w = Math.Max(1, (int)(info.Width * scale));
        var h = Math.Max(1, (int)(info.Height * scale));
        var rotated = (int)codec.EncodedOrigin >= 5;
        var result = new SKBitmap(rotated ? h : w, rotated ? w : h);
        using var canvas = new SKCanvas(result);
        canvas.Clear(SKColor.Parse("#242422"));
        switch (codec.EncodedOrigin)
        {
            case SKEncodedOrigin.TopRight: canvas.Translate(w, 0); canvas.Scale(-1, 1); break;
            case SKEncodedOrigin.BottomRight: canvas.Translate(w, h); canvas.RotateDegrees(180); break;
            case SKEncodedOrigin.BottomLeft: canvas.Translate(0, h); canvas.Scale(1, -1); break;
            case SKEncodedOrigin.LeftTop: canvas.RotateDegrees(90); canvas.Scale(1, -1); break;
            case SKEncodedOrigin.RightTop: canvas.Translate(h, 0); canvas.RotateDegrees(90); break;
            case SKEncodedOrigin.RightBottom: canvas.Translate(h, w); canvas.RotateDegrees(90); canvas.Scale(-1, 1); break;
            case SKEncodedOrigin.LeftBottom: canvas.Translate(0, w); canvas.RotateDegrees(-90); break;
        }
        using var paint = new SKPaint { FilterQuality = SKFilterQuality.Medium };
        canvas.DrawBitmap(decoded, new SKRect(0, 0, w, h), paint);
        return result;
    }

    public static SKBitmap CropThumbnail(SKBitmap source, Avalonia.PixelSize size)
    {
        // Center-crop in source pixels before filtering to the display's physical resolution.
        double scale = Math.Max((double)size.Width / source.Width, (double)size.Height / source.Height);
        float w = (float)(size.Width / scale), h = (float)(size.Height / scale);
        var crop = SKRect.Create((source.Width - w) / 2, (source.Height - h) / 2, w, h);
        var result = new SKBitmap(size.Width, size.Height);
        using var canvas = new SKCanvas(result);
        using var paint = new SKPaint { FilterQuality = SKFilterQuality.Medium };
        canvas.DrawBitmap(source, crop, SKRect.Create(size.Width, size.Height), paint);
        return result;
    }

    public static Bitmap Render(SKBitmap source, Recipe recipe, bool original = false)
    {
        using var output = Develop(source,recipe,original);
        using var img = SKImage.FromBitmap(output);
        using var data = img.Encode(SKEncodedImageFormat.Png, 100);
        using var encoded = data.AsStream();
        return new Bitmap(encoded);
    }

    public static SKBitmap Develop(SKBitmap source, Recipe recipe, bool original = false)
    {
        var look = recipe.Look;
        var (contrast, saturation) = recipe.Profile switch
        {
            "Neutral" => (0.93, 0.92), "Vivid" => (1.12, 1.22), "Portrait" => (0.97, 0.92),
            "Landscape" => (1.09, 1.15), "Flat" => (0.78, 0.80), _ => (1.0, 1.0)
        };
        contrast *= 1 + recipe.Contrast * (look == null ? 0.09 : 0.006);
        saturation *= 1 + recipe.Saturation * (look == null ? 0.13 : 0.01);
        var warmth = recipe.WhiteBalance switch
        {
            "Cloudy" => 7, "Shade" => 14, "Incandescent" => -18,
            "Choose color temperature" => Math.Clamp((recipe.Kelvin - 5200) / 160.0, -22, 22), _ => 0
        };
        warmth += recipe.Amber * 2.4;
        var tint = recipe.Magenta * 1.5;
        var angle = recipe.Hue * Math.PI / 36;
        var cosine = Math.Cos(angle);
        var sine = Math.Sin(angle);
        var output = source.Copy();
        if (!original)
        {
            var pixels = source.Pixels;
            SKColor Transform(SKColor p)
            {
                if (look != null) p = ApplyFlexible(p,look);
                var luma = 0.299 * p.Red + 0.587 * p.Green + 0.114 * p.Blue;
                var u = p.Blue - luma;
                var v = p.Red - luma;
                var r = saturation * (v * cosine + u * sine);
                var b = saturation * (u * cosine - v * sine);
                var g = -(0.299 * r + 0.114 * b) / 0.587;
                var mid = (luma - 128) * contrast + 128;
                return new SKColor(Channel(mid + contrast * r + warmth + tint),
                    Channel(mid + contrast * g - tint), Channel(mid + contrast * b - warmth + tint));
            }
            if(pixels.Length<33*33*33)
                for(int i=0;i<pixels.Length;i++)pixels[i]=Transform(pixels[i]);
            else ApplyCube(pixels,Transform);
            output.Pixels = pixels;
        }
        return output;
    }
    private static void ApplyCube(SKColor[] pixels,Func<SKColor,SKColor> transform)
    {
        const int edge=33, plane=edge*edge;
        var cube=new SKColor[edge*plane];
        byte Sample(int i)=>(byte)Math.Round(i*255d/32);
        for(int r=0;r<edge;r++)
            for(int g=0;g<edge;g++)
                for(int b=0;b<edge;b++)
                    cube[r*plane+g*edge+b]=transform(new SKColor(Sample(r),Sample(g),Sample(b)));
        var lower=new int[256];var weight=new double[256];
        for(int i=0;i<256;i++)
        {
            lower[i]=Math.Min(31,i*32/255);
            int lo=Sample(lower[i]);weight[i]=Math.Clamp((i-lo)/(double)(Sample(lower[i]+1)-lo),0,1);
        }
        for(int i=0;i<pixels.Length;i++)
        {
            var p=pixels[i];int at=lower[p.Red]*plane+lower[p.Green]*edge+lower[p.Blue];
            double x=weight[p.Red],y=weight[p.Green],z=weight[p.Blue];
            double red=0,green=0,blue=0;
            for(int a=0;a<2;a++)for(int b=0;b<2;b++)for(int c=0;c<2;c++)
            {
                var color=cube[at+a*plane+b*edge+c];
                var w=(a==0?1-x:x)*(b==0?1-y:y)*(c==0?1-z:z);
                red+=w*color.Red;green+=w*color.Green;blue+=w*color.Blue;
            }
            pixels[i]=new SKColor(Channel(red),Channel(green),Channel(blue));
        }
    }

    // Photographic approximation in display RGB. The exported NP3 retains the native Nikon tables.
    private static SKColor ApplyFlexible(SKColor p, NikonLook look)
    {
        var file = look.File;
        p.ToHsv(out float h,out float s,out float v);
        ReadOnlySpan<int> hues = [0,30,60,120,180,240,270,300,360];
        int band = 0;
        while(band < 7 && h >= hues[band+1]) band++;
        float blend = (h-hues[band])/(hues[band+1]-hues[band]);
        int p1 = look.Records[0x1f00]+3*band, p2=look.Records[0x1f00]+3*((band+1)%8);
        float Mix(int channel) => (file[p1+channel]-128)*(1-blend)+(file[p2+channel]-128)*blend;
        p = SKColor.FromHsv((h+Mix(0)*0.30f+360)%360,Math.Clamp(s*(1+Mix(1)/100),0,100),Math.Clamp(v*(1+Mix(2)/150),0,100));
        double luma = (0.299*p.Red+0.587*p.Green+0.114*p.Blue)/255;
        double tonal = look.UsesCurve ? 0 :
            ((1-luma)*(1-luma)*(look.Value(0x1b00)*.4+look.Value(0x1d00)*.3)
             + luma*luma*(look.Value(0x1a00)*.4+look.Value(0x1c00)*.3));
        double r=0,g=0,b=0;
        var grade = look.Records[0x2000];
        var balanced=Math.Clamp(luma+(file[grade+18]-128)/400d,0,1);
        var overlap=(file[grade+16]-128)/100d;
        for(int i=0;i<3;i++)
        {
            int o = grade + 4*i;
            var tone = SKColor.FromHsv(((file[o]&15)*256+file[o+1])%360,100,100);
            var weight = i==0 ? balanced*balanced : i==1 ? 2*balanced*(1-balanced) : (1-balanced)*(1-balanced);
            weight=Math.Pow(weight,1.5-overlap);
            double intensity = weight*(file[o+2]-128)/350;
            r+=(tone.Red-128)*intensity; g+=(tone.Green-128)*intensity; b+=(tone.Blue-128)*intensity;
            tonal+=weight*(file[o+3]-128)*.4;
        }
        byte Map(byte input,double tint)
        {
            double n=input;
            if(look.Records.TryGetValue(2,out int at))
                n=System.Buffers.Binary.BinaryPrimitives.ReadUInt16BigEndian(file.AsSpan(at+66+2*input))*255d/32767;
            return Channel(n+tonal+tint);
        }
        return new SKColor(Map(p.Red,r),Map(p.Green,g),Map(p.Blue,b));
    }

    private static byte Channel(double value) => (byte)Math.Clamp(Math.Round(value), 0, 255);
}
