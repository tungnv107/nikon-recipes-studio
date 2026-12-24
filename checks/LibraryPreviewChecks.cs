using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SkiaSharp;
using ZfRecipe;

internal static class LibraryPreviewChecks
{
    public static void Run(StudioWindow studio)
    {
        // Alternating two-pixel stripes disappear if the source is first reduced to 150 px.
        using var pattern = new SKBitmap(480, 800);
        using (var canvas = new SKCanvas(pattern))
        using (var paint = new SKPaint { Color = SKColors.White })
        {
            canvas.Clear(SKColors.Black);
            for (int x = 0; x < pattern.Width; x += 4) canvas.DrawRect(x, 270, 2, 260, paint);
        }
        var target = PixelSize.FromSize(new Size(240, 130), 2);
        using var cropped = Preview.CropThumbnail(pattern, target);
        for (int y = 0; y < target.Height; y += 23)
            for (int x = 0; x < target.Width; x++)
                if (cropped.GetPixel(x, y) != pattern.GetPixel(x, 270 + y))
                    throw new Exception("Library crop lost fine detail at 200% display scaling.");

        studio.FindControl<Button>("LibraryButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        var window = studio.OwnedWindows.Single(w => w.Title == "Recipe Library");
        Image[] Cards() => window.GetVisualDescendants().OfType<Image>().Where(i => i.Parent is Border).ToArray();
        bool Ready()
        {
            var cards = Cards();
            return cards.Length == 9 && cards.All(i => i.Source is Bitmap b &&
                b.PixelSize == PixelSize.FromSize(((Border)i.Parent!).Bounds.Size, window.RenderScaling));
        }
        void WaitFor(Func<bool> completed, string label)
        {
            var remaining = System.Diagnostics.Stopwatch.StartNew();
            var frame = new DispatcherFrame();
            var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(20) };
            timer.Tick += (_, _) => { if (completed() || remaining.Elapsed.TotalSeconds > 25) frame.Continue = false; };
            timer.Start();
            try { Dispatcher.UIThread.PushFrame(frame); } finally { timer.Stop(); }
            if (!completed()) throw new Exception("Library preview timed out: " + label);
        }
        WaitFor(Ready, "first page");
        var firstSize = ((Bitmap)Cards()[0].Source!).PixelSize;
        window.Width += 90;
        window.Height += 45;
        WaitFor(() => Ready() && ((Bitmap)Cards()[0].Source!).PixelSize.Width > firstSize.Width, "window resize");
        var next = window.GetVisualDescendants().OfType<Button>().Single(b => b.Content as string == "›");
        var title = window.GetVisualDescendants().OfType<TextBlock>().First(t => t.Text == "Phiên bản mới");
        next.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        WaitFor(Ready, "next page");
        if (title.GetVisualRoot() != null) throw new Exception("Recipe page kept old cards.");
        var search = window.GetVisualDescendants().OfType<TextBox>().Single();
        search.Text = "xyz_no_match";
        WaitFor(() => Cards().Length == 0, "empty search");
        search.Text = "";
        WaitFor(() => Cards().Any(i => i.Source != null), "page restored");
        window.Close();
        Dispatcher.UIThread.RunJobs();
        Console.WriteLine($"OK  Library: {firstSize} thumbnails, resize, paging, filtering, close during rendering and 2x fine detail.");
    }
}
