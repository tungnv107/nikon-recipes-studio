using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;

namespace ZfRecipe;

public sealed class LeverFace : Control
{
    public override void Render(DrawingContext ctx)
    {
        var center=new Point(Bounds.Width/2,Bounds.Height/2);
        var r=Math.Min(center.X,center.Y)-1;
        ctx.DrawEllipse(Brush.Parse("#090a0b"),new Pen(Brush.Parse("#404247")),center,r,r);
        ctx.DrawEllipse(Brush.Parse("#252628"),new Pen(Brush.Parse("#4b4c4f")),center,r*.53,r*.53);
        for(int x=-16;x<=16;x+=3)for(int y=-16;y<=16;y+=3)
            if(x*x+y*y<r*r*.23)ctx.DrawEllipse(Brush.Parse("#111214"),null,new Point(center.X+x,center.Y+y),1,1);
    }
}

public sealed class Dial : Control
{
    public int Min { get; set; } = -3;
    public int Max { get; set; } = 3;
    public bool Slots { get; set; }
    public event Action<int>? Requested;
    private int value;
    public int Value { get => value; set { this.value = value; InvalidateVisual(); } }
    private static readonly IBrush Face = new LinearGradientBrush { StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
        EndPoint = new RelativePoint(1, 1, RelativeUnit.Relative), GradientStops = { new GradientStop(Color.Parse("#34363a"), 0),
        new GradientStop(Color.Parse("#1c1e22"), .6), new GradientStop(Color.Parse("#111214"), 1) } };
    public Dial() { Focusable = true; Cursor = new Cursor(StandardCursorType.Hand); }
    internal static void Label(DrawingContext ctx, string text, Point center, double size, IBrush brush, bool bold = false)
    {
        var glyph = new FormattedText(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
            new Typeface(FontFamily.Default, FontStyle.Normal, bold ? FontWeight.Bold : FontWeight.Normal), size, brush);
        ctx.DrawText(glyph, new Point(center.X - glyph.Width / 2, center.Y - glyph.Height / 2));
    }
    public override void Render(DrawingContext ctx)
    {
        var mid = new Point(Bounds.Width / 2, Bounds.Height / 2);
        var radius = Math.Min(mid.X, mid.Y) - (Slots ? 17 : 12);
        if (radius < 5) return;
        Point Polar(double angle, double r) => new(mid.X + r * Math.Sin(angle * Math.PI / 180),
            mid.Y - r * Math.Cos(angle * Math.PI / 180));
        var accent = Brush.Parse(IsEnabled ? "#efaa50" : "#73757a");
        ctx.DrawEllipse(Brushes.Black, new Pen(Brush.Parse("#44464a")), mid, radius, radius);
        for (int i = 0; i <= 48; i++)
        {
            var angle = -140 + 280 * i / 48.0;
            ctx.DrawLine(new Pen(Brush.Parse(i % 6 == 0 ? "#8b8d90" : "#4a4b4f"), i % 6 == 0 ? 2 : 1),
                Polar(angle, radius - 2), Polar(angle, radius - (i % 6 == 0 ? 7 : 4)));
        }
        ctx.DrawEllipse(Face, new Pen(Brush.Parse("#46484c")), mid, radius - 8, radius - 8);
        ctx.DrawEllipse(null, new Pen(Brush.Parse("#303136")), mid, radius - 13, radius - 13);
        if (Slots)
            for (int i = 1; i <= 9; i++)
                Label(ctx, $"C{i}", Polar(-140 + 35 * (i - 1), radius + 10), 9,
                    i == value ? accent : Brush.Parse("#95989c"), i == value);
        if (value >= Min && value <= Max)
        {
            var a = -140 + 280.0 * (value - Min) / (Max - Min);
            ctx.DrawLine(new Pen(accent, 2.5), Polar(a, radius * .57), Polar(a, radius - 9));
        }
        Label(ctx, Slots ? value > 0 ? $"C{value}" : "—" : IsEnabled ? Recipe.Signed(value) : "ƒ",
            mid, Slots ? 18 : 16, Brushes.White, true);
    }
    private void Pick(Point p)
    {
        double x = p.X - Bounds.Width / 2, y = p.Y - Bounds.Height / 2;
        if (Math.Abs(x) + Math.Abs(y) < 5) return;
        var deg = Math.Clamp(Math.Atan2(x, -y) * 180 / Math.PI, -140, 140);
        Requested?.Invoke(Min + (int)Math.Round((deg + 140) * (Max - Min) / 280));
    }
    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
        Focus(); e.Pointer.Capture(this); Pick(e.GetPosition(this)); e.Handled = true;
    }
    protected override void OnPointerMoved(PointerEventArgs e)
    { if (!Slots && e.Pointer.Captured == this) Pick(e.GetPosition(this)); }
    protected override void OnPointerReleased(PointerReleasedEventArgs e) { e.Pointer.Capture(null); }
    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.Key is not (Key.Left or Key.Down or Key.Up or Key.Right)) return;
        Requested?.Invoke(Math.Clamp(value + (e.Key is Key.Right or Key.Up ? 1 : -1), Min, Max)); e.Handled = true;
    }
}

public sealed class BalancePad : Control
{
    public int Amber { get; private set; }
    public int Magenta { get; private set; }
    public event Action? Changed;
    public BalancePad() { Focusable = true; Cursor = new Cursor(StandardCursorType.Cross); }
    public void Set(int a, int m)
    {
        Amber = Math.Clamp(a, -6, 6); Magenta = Math.Clamp(m, -6, 6);
        InvalidateVisual(); Changed?.Invoke();
    }
    public override void Render(DrawingContext ctx)
    {
        var w = Bounds.Width / 13; var h = Bounds.Height / 13;
        for (int x = 0; x < 13; x++)
            for (int y = 0; y < 13; y++)
            {
                var color = Color.FromRgb((byte)(37 + x * 4 + (12-y)*2), (byte)(44 + y*3),
                    (byte)(52 + (12-x)*3 + (12-y)*2));
                ctx.FillRectangle(new SolidColorBrush(color), new Rect(x*w, y*h, w+.2, h+.2));
            }
        for (int i = 1; i < 13; i++)
        {
            var pen = new Pen(Brush.Parse("#26323539"), 1);
            ctx.DrawLine(pen, new Point(i*w, 0), new Point(i*w, Bounds.Height));
            ctx.DrawLine(pen, new Point(0, i*h), new Point(Bounds.Width, i*h));
        }
        var mid = new Point(Bounds.Width/2, Bounds.Height/2);
        var axis = new Pen(Brush.Parse("#809a9b9e"));
        ctx.DrawLine(axis,new Point(0,mid.Y),new Point(Bounds.Width,mid.Y));
        ctx.DrawLine(axis,new Point(mid.X,0),new Point(mid.X,Bounds.Height));
        Dial.Label(ctx,"B",new Point(7,mid.Y),10,Brushes.LightBlue,true);
        Dial.Label(ctx,"A",new Point(Bounds.Width-7,mid.Y),10,Brushes.Wheat,true);
        Dial.Label(ctx,"M",new Point(mid.X,7),10,Brushes.LightPink,true);
        Dial.Label(ctx,"G",new Point(mid.X,Bounds.Height-7),10,Brushes.LightGreen,true);
        ctx.DrawRectangle(Brush.Parse("#eb9e45"),new Pen(Brushes.White,1.5),new Rect((Amber+6.5)*w-3.5,(6.5-Magenta)*h-3.5,7,7));
    }
    private void Pick(Point p) => Set((int)Math.Floor(p.X*13/Bounds.Width)-6,6-(int)Math.Floor(p.Y*13/Bounds.Height));
    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
        Focus(); e.Pointer.Capture(this); Pick(e.GetPosition(this)); e.Handled = true;
    }
    protected override void OnPointerMoved(PointerEventArgs e) { if (e.Pointer.Captured == this) Pick(e.GetPosition(this)); }
    protected override void OnPointerReleased(PointerReleasedEventArgs e) { e.Pointer.Capture(null); }
    protected override void OnKeyDown(KeyEventArgs e)
    {
        switch(e.Key)
        {
            case Key.Left: Set(Amber-1,Magenta); break;
            case Key.Right: Set(Amber+1,Magenta); break;
            case Key.Down: Set(Amber,Magenta-1); break;
            case Key.Up: Set(Amber,Magenta+1); break;
            default: return;
        }
        e.Handled=true;
    }
}
