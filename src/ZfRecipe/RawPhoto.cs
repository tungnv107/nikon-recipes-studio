using System.Diagnostics;
using SkiaSharp;

namespace ZfRecipe;

internal static class RawPhoto
{
    public static SKBitmap Decode(string path, bool full)
    {
        var onMac = OperatingSystem.IsMacOS();
        var exe = Path.Combine(AppContext.BaseDirectory, "Native", onMac ? "osx" : "win-x64", onMac ? "dcraw_emu" : "dcraw_emu.exe");
        if (onMac && File.Exists(Path.Combine(AppContext.BaseDirectory, "dcraw_emu")))
            exe = Path.Combine(AppContext.BaseDirectory, "dcraw_emu");
        var folder = Directory.CreateTempSubdirectory("zf-develop-");
        try
        {
            var start = new ProcessStartInfo(exe) { WorkingDirectory = folder.FullName, UseShellExecute = false,
                CreateNoWindow = true, RedirectStandardError = true, RedirectStandardOutput = true };
            foreach (var arg in new[] {"-w","-o","1","-Z","frame.ppm"}) start.ArgumentList.Add(arg);
            if (!full) start.ArgumentList.Add("-h");
            start.ArgumentList.Add(Path.GetFullPath(path));
            using var proc = Process.Start(start) ?? throw new IOException("Unable to start LibRaw.");
            var errors = proc.StandardError.ReadToEndAsync();
            var messages = proc.StandardOutput.ReadToEndAsync();
            if (!proc.WaitForExit(120000)) { proc.Kill(true); proc.WaitForExit(); throw new IOException("LibRaw timed out."); }
            Task.WaitAll(errors,messages);
            var result = Path.Combine(folder.FullName,"frame.ppm");
            if (proc.ExitCode != 0 || !File.Exists(result)) throw new IOException("LibRaw could not decode this image. " + errors.Result.Trim());
            using var stream = File.OpenRead(result);
            return ReadPpm(stream);
        }
        finally { folder.Delete(true); }
    }

    internal static SKBitmap ReadPpm(Stream stream)
    {
        string Token()
        {
            var token = new System.Text.StringBuilder();
            int ch;
            while ((ch = stream.ReadByte()) >= 0)
            {
                if (ch is 9 or 10 or 13 or 32) { if(token.Length > 0) break; continue; }
                if (token.Length > 12) throw new InvalidDataException("Invalid PPM header.");
                token.Append((char)ch);
            }
            return token.ToString();
        }
        if (Token() != "P6" || !int.TryParse(Token(),out int w) || !int.TryParse(Token(),out int h) ||
            w < 1 || h < 1 || (long)w*h > 100_000_000 || Token() != "255")
            throw new InvalidDataException("LibRaw returned an unsupported RGB image.");
        using var bmp = new SKBitmap(w,h,SKColorType.Rgba8888,SKAlphaType.Opaque);
        var rgb = new byte[w*3]; var rgba = new byte[w*4];
        for (int y=0;y<h;y++)
        {
            stream.ReadExactly(rgb);
            for (int x=0;x<w;x++) { rgba[x*4]=rgb[x*3]; rgba[x*4+1]=rgb[x*3+1]; rgba[x*4+2]=rgb[x*3+2]; rgba[x*4+3]=255; }
            System.Runtime.InteropServices.Marshal.Copy(rgba,0,bmp.GetPixels()+y*bmp.RowBytes,rgba.Length);
        }
        return bmp.Copy();
    }
}
