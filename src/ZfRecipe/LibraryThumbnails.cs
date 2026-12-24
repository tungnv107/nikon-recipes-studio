using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using SkiaSharp;

namespace ZfRecipe;

// Each card owns its displayed bitmap. A single worker renders only the visible page.
internal sealed class LibraryThumbnails : IDisposable
{
    private sealed record Tile(Recipe Recipe, Border Viewport, Image Image);
    private readonly List<Tile> tiles = [];
    private readonly Window window;
    private readonly string path;
    private SKBitmap photograph;
    private bool fullSize, rendering, closed;
    private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(75) };

    public LibraryThumbnails(Window window, string path, SKBitmap preview)
    {
        this.window = window;
        this.path = path;
        photograph = preview.Copy();
        fullSize = path.StartsWith("asset:", StringComparison.Ordinal);
        window.ScalingChanged += OnScalingChanged;
        timer.Tick += async (_, _) => { timer.Stop(); await RenderPending(); };
    }

    public void Add(Recipe recipe, Border viewport, Image image)
    {
        tiles.Add(new Tile(recipe, viewport, image));
        viewport.SizeChanged += OnSizeChanged;
        Schedule();
    }

    private void OnSizeChanged(object? sender, SizeChangedEventArgs args) => Schedule();
    private void OnScalingChanged(object? sender, EventArgs args) => Schedule();

    private void Schedule()
    {
        timer.Stop();
        timer.Start();
    }

    private PixelSize Target(Tile tile) => PixelSize.FromSize(tile.Viewport.Bounds.Size, window.RenderScaling);

    private async Task RenderPending()
    {
        if (closed || rendering) return;
        rendering = true;
        try
        {
            while (!closed)
            {
                var tile = tiles.FirstOrDefault(t => Target(t) is { Width: > 0, Height: > 0 } size &&
                    (t.Image.Source as Bitmap)?.PixelSize != size);
                if (tile == null) break;
                var size = Target(tile);
                var bitmap = await Task.Run(() =>
                {
                    if (!fullSize && (size.Width > photograph.Width || size.Height > photograph.Height))
                    {
                        fullSize = true;
                        try
                        {
                            var full = StudioWindow.LoadPhoto(path, true);
                            photograph.Dispose();
                            photograph = full;
                        }
                        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException or System.ComponentModel.Win32Exception)
                        {
                            // The open image remains available if the original file was moved.
                        }
                    }
                    using var crop = Preview.CropThumbnail(photograph, size);
                    return Preview.Render(crop, tile.Recipe);
                });
                if (closed || !tiles.Contains(tile) || size != Target(tile))
                    bitmap.Dispose();
                else
                {
                    var previous = tile.Image.Source as Bitmap;
                    tile.Image.Source = bitmap;
                    previous?.Dispose();
                }
            }
        }
        finally
        {
            rendering = false;
            if (closed) photograph.Dispose();
        }
    }

    public void Clear()
    {
        foreach (var tile in tiles)
        {
            tile.Viewport.SizeChanged -= OnSizeChanged;
            var bitmap = tile.Image.Source as Bitmap;
            tile.Image.Source = null;
            bitmap?.Dispose();
        }
        tiles.Clear();
        timer.Stop();
    }

    public void Dispose()
    {
        closed = true;
        window.ScalingChanged -= OnScalingChanged;
        Clear();
        if (!rendering) photograph.Dispose();
    }
}
