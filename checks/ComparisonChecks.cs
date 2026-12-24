using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using SkiaSharp;
using ZfRecipe;

internal static class ComparisonChecks
{
    public static void Run(StudioWindow window)
    {
        T Find<T>(string name) where T : Control => window.FindControl<T>(name)!;
        var frame = Find<Grid>("ImageFrame");
        var original = Find<Image>("OriginalImage");
        var adjusted = Find<Image>("AdjustedImage");
        var divider = Find<Border>("Divider");
        var toggle = Find<CheckBox>("CompareToggle");
        var slider = Find<Slider>("Compare");
        void NextPhoto(string expected)
        {
            Find<Button>("NextPhoto").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var limit = System.Diagnostics.Stopwatch.StartNew();
            while (Find<TextBlock>("PhotoNumber").Text != expected && limit.Elapsed.TotalSeconds < 10)
            {
                Dispatcher.UIThread.RunJobs();
                Thread.Sleep(5);
            }
            if (Find<TextBlock>("PhotoNumber").Text != expected) throw new Exception("Photo selection timed out.");
        }
        SKBitmap Capture()
        {
            window.UpdateLayout();
            var size = new PixelSize((int)Math.Ceiling(frame.Bounds.Width), (int)Math.Ceiling(frame.Bounds.Height));
            using var rendered = new RenderTargetBitmap(size);
            rendered.Render(frame);
            using var png = new MemoryStream();
            rendered.Save(png);
            png.Position = 0;
            return SKBitmap.Decode(png);
        }
        void Verify(string label)
        {
            toggle.IsChecked = true;
            window.UpdateLayout();
            var recipeImage = adjusted.Source;
            // Capture independent full-frame references, without using the comparison clip.
            original.Opacity = divider.Opacity = 0;
            using var after = Capture();
            adjusted.Source = original.Source;
            using var before = Capture();
            adjusted.Source = recipeImage;
            original.Opacity = divider.Opacity = 1;
            window.UpdateLayout();
            var bitmap = (Bitmap)recipeImage!;
            var scale = Math.Min(frame.Bounds.Width / bitmap.Size.Width, frame.Bounds.Height / bitmap.Size.Height);
            double width = bitmap.Size.Width * scale, height = bitmap.Size.Height * scale;
            double left = (frame.Bounds.Width - width) / 2, top = (frame.Bounds.Height - height) / 2;
            foreach (int percent in new[] { 0, 25, 50, 75, 100 })
            {
                slider.Value = percent;
                using var split = Capture();
                var cut = left + width * percent / 100;
                int informative = 0, mismatches = 0;
                for (int y = (int)top + 4; y < top + height - 4; y += 5)
                    for (int x = (int)left + 4; x < left + width - 4; x += 5)
                    {
                        if (Math.Abs(x - cut) < 3) continue;
                        var a = before.GetPixel(x,y);
                        var b = after.GetPixel(x,y);
                        if (a == b) continue;
                        informative++;
                        if (split.GetPixel(x,y) != (x < cut ? a : b)) mismatches++;
                    }
                if (informative < 100 || mismatches != 0)
                    throw new InvalidOperationException($"{label} at {percent}%: {mismatches}/{informative} displayed pixels differ from the expected side. Frame {frame.Bounds}; original {original.Bounds}.");
            }
            var pointer = new Pointer(Pointer.GetNextFreeId(), PointerType.Mouse, true);
            Point Position(double fraction) => adjusted.TranslatePoint(
                new Point(adjusted.Bounds.Width * fraction, adjusted.Bounds.Height / 2), window)!.Value;
            var press = new PointerPointProperties(RawInputModifiers.LeftMouseButton, PointerUpdateKind.LeftButtonPressed);
            var held = new PointerPointProperties(RawInputModifiers.LeftMouseButton, PointerUpdateKind.Other);
            var release = new PointerPointProperties(RawInputModifiers.None, PointerUpdateKind.LeftButtonReleased);
            adjusted.RaiseEvent(new PointerPressedEventArgs(adjusted, pointer, window, Position(.25), 1, press, KeyModifiers.None, 1));
            if (Math.Abs(slider.Value - 25) > .05 || pointer.Captured != frame) throw new Exception("Press did not place the divider.");
            frame.RaiseEvent(new PointerEventArgs(InputElement.PointerMovedEvent, frame, pointer, window, Position(.75), 2, held, KeyModifiers.None));
            if (Math.Abs(slider.Value - 75) > .05) throw new Exception("Dragging did not move the divider.");
            frame.RaiseEvent(new PointerReleasedEventArgs(frame, pointer, window, Position(.5), 3, release, KeyModifiers.None, MouseButton.Left));
            if (Math.Abs(slider.Value - 50) > .05 || pointer.Captured != null) throw new Exception("Release did not finish the drag.");
            toggle.IsChecked = false;
            using var off = Capture();
            // Hiding the slider changes the stage height. Compare at its new layout size.
            original.Opacity = divider.Opacity = 0;
            using var fullRecipe = Capture();
            original.Opacity = divider.Opacity = 1;
            if (original.IsVisible || divider.IsVisible || adjusted.Source != recipeImage || !fullRecipe.Pixels.SequenceEqual(off.Pixels))
                throw new Exception("Switching comparison off did not restore the full recipe.");
            Console.WriteLine($"OK  {label}: rendered split at 0/25/50/75/100%, pointer drag and comparison off");
        }
        NextPhoto("2 / 3"); // Portrait with large horizontal margins, as in the reported case.
        Verify("Portrait photo");
        NextPhoto("3 / 3");
        Verify("Landscape chart");
        toggle.IsChecked = false;
    }
}
