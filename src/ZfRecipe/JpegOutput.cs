using System.Buffers.Binary;
using System.Text;
using MetadataExtractor;
using MetadataExtractor.Formats.Exif;
using SkiaSharp;

namespace ZfRecipe;

internal static class JpegOutput
{
    private static readonly byte[] RecipeMark="ZfRecipe/1\0"u8.ToArray();
    private static IEnumerable<(int Id,byte[] Bytes)> Segments(string path)
    {
        using var f=File.OpenRead(path);
        if(f.ReadByte()!=255 || f.ReadByte()!=216)yield break;
        while(f.ReadByte()==255)
        {
            int marker;do{marker=f.ReadByte();}while(marker==255);
            if(marker is <0 or 0xda or 0xd9)yield break;
            var hi=f.ReadByte();var lo=f.ReadByte();int len=(hi<<8)+lo-2;
            if(len<0 || f.Position+len>f.Length)yield break;
            var bytes=new byte[len];f.ReadExactly(bytes);yield return(marker,bytes);
        }
    }
    public static Recipe? ReadRecipe(string path)
    {
        using var payload=new MemoryStream();
        foreach(var (id,data) in Segments(path))
            if(id==239 && data.AsSpan().StartsWith(RecipeMark))
            {
                if(payload.Length+data.Length>190000)return null;
                payload.Write(data,RecipeMark.Length,data.Length-RecipeMark.Length);
            }
        if(payload.Length==0)return null;
        try{return Recipe.Parse(Encoding.UTF8.GetString(payload.ToArray()));}
        catch(Exception e) when(e is System.Text.Json.JsonException or InvalidDataException){return null;}
    }
    public static byte[] Encode(SKImage image,Recipe recipe,string path)
    {
        using var pixels=image.Encode(SKEncodedImageFormat.Jpeg,95);
        using var output=new MemoryStream();output.WriteByte(255);output.WriteByte(216);
        void Segment(byte id,byte[] value)
        {
            output.WriteByte(255);output.WriteByte(id);
            Span<byte> length=stackalloc byte[2];BinaryPrimitives.WriteUInt16BigEndian(length,checked((ushort)(value.Length+2)));
            output.Write(length);output.Write(value);
        }
        if(!path.StartsWith("asset:",StringComparison.Ordinal))
        {
            var exif=Segments(path).FirstOrDefault(s=>s.Id==225 && s.Bytes.AsSpan().StartsWith("Exif\0\0"u8)).Bytes;
            if(exif!=null && NormalizeExif(exif,image.Width,image.Height))Segment(225,exif);
            else
            {
                var summary=MakeExif(path);
                if(summary!=null)Segment(225,summary);
            }
        }
        foreach(var chunk in Encoding.UTF8.GetBytes(recipe.ToJson()).Chunk(60000))
            Segment(239,[..RecipeMark,..chunk]);
        using var source=pixels.AsStream();source.Position=2;source.CopyTo(output);return output.ToArray();
    }
    private static bool NormalizeExif(byte[] data,int w,int h)
    {
        // Modify only inline TIFF values; retain the original offsets used by Nikon MakerNotes.
        var b=data.AsMemory(6);
        if(b.Length<8)return false;
        bool le=b.Span[0]==73;
        if(b.Span[1]!=b.Span[0] || (!le && b.Span[0]!=77))return false;
        ushort U16(int o)=>le?BinaryPrimitives.ReadUInt16LittleEndian(b.Span[o..]):BinaryPrimitives.ReadUInt16BigEndian(b.Span[o..]);
        uint U32(int o)=>le?BinaryPrimitives.ReadUInt32LittleEndian(b.Span[o..]):BinaryPrimitives.ReadUInt32BigEndian(b.Span[o..]);
        void Write(int o,int type,int n)
        {
            if(type==3){if(le)BinaryPrimitives.WriteUInt16LittleEndian(b.Span[o..],(ushort)n);else BinaryPrimitives.WriteUInt16BigEndian(b.Span[o..],(ushort)n);}
            if(type==4){if(le)BinaryPrimitives.WriteUInt32LittleEndian(b.Span[o..],(uint)n);else BinaryPrimitives.WriteUInt32BigEndian(b.Span[o..],(uint)n);}
        }
        if(U16(2)!=42)return false;
        uint offset=U32(4);
        for(int depth=0;depth<2 && offset>0;depth++)
        {
            if(offset>b.Length-2)return false;
            int i=(int)offset;uint next=0;int count=U16(i);i+=2;
            if(i+count*12+4>b.Length)return false;
            for(int k=0;k<count;k++,i+=12)
            {
                if(U32(i+4)!=1)continue;
                int tag=U16(i),type=U16(i+2);
                if(tag==0x8769 && depth==0 && type==4)next=U32(i+8);
                else if(tag==274)Write(i+8,type,1);
                else if(tag is 256 or 0xa002)Write(i+8,type,w);
                else if(tag is 257 or 0xa003)Write(i+8,type,h);
            }
            if(depth==0)b.Span.Slice(i,4).Clear(); // The old thumbnail depicts the source image.
            offset=next;
        }
        return true;
    }
    private static byte[]? MakeExif(string path)
    {
        IReadOnlyList<MetadataExtractor.Directory> metadata;
        try{metadata=ImageMetadataReader.ReadMetadata(path);}catch(ImageProcessingException){return null;}
        var root=metadata.OfType<ExifIfd0Directory>().FirstOrDefault();
        var exif=metadata.OfType<ExifSubIfdDirectory>().FirstOrDefault();
        if(root==null && exif==null)return null;
        var main=new SortedDictionary<int,(int Type,int Count,byte[] Data)>();
        var capture=new SortedDictionary<int,(int Type,int Count,byte[] Data)>();
        foreach(int id in new[]{271,272,306,315,33432})
            if(root?.GetString(id) is { Length: >0 and <500 } text)
            {var value=Encoding.ASCII.GetBytes(text.TrimEnd('\0')+"\0");main[id]=(2,value.Length,value);}
        foreach(int id in new[]{36867,36868,42036})
            if(exif?.GetString(id) is { Length: >0 and <500 } text)
            {var value=Encoding.ASCII.GetBytes(text.TrimEnd('\0')+"\0");capture[id]=(2,value.Length,value);}
        foreach(int id in new[]{33434,33437,37386})
            if(exif!=null && exif.TryGetRational(id,out var r) && r.Numerator>=0 && r.Denominator>0)
            {capture[id]=(5,1,[..BitConverter.GetBytes((uint)r.Numerator),..BitConverter.GetBytes((uint)r.Denominator)]);}
        if(exif!=null && exif.TryGetInt32(34855,out int iso) && iso is >=0 and <=65535)capture[34855]=(3,1,BitConverter.GetBytes((ushort)iso));
        main[274]=(3,1,BitConverter.GetBytes((ushort)1));
        int captureOffset=8+2+12*(main.Count+1)+4;
        main[34665]=(4,1,BitConverter.GetBytes(captureOffset));
        using var tiff=new MemoryStream();using var writer=new BinaryWriter(tiff);
        writer.Write("II"u8);writer.Write((ushort)42);writer.Write(8);
        int dataOffset=captureOffset+2+12*capture.Count+4;
        var extra=new List<byte>();
        foreach(var group in new[]{main,capture})
        {
            writer.Write((ushort)group.Count);
            foreach(var (id,v) in group)
            {
                writer.Write((ushort)id);writer.Write((ushort)v.Type);writer.Write(v.Count);
                if(v.Data.Length<=4){writer.Write(v.Data);writer.Write(new byte[4-v.Data.Length]);}
                else{writer.Write(dataOffset+extra.Count);extra.AddRange(v.Data);if(extra.Count%2!=0)extra.Add(0);}
            }
            writer.Write(0);
        }
        writer.Write(extra.ToArray());return [.."Exif\0\0"u8,..tiff.ToArray()];
    }
}
