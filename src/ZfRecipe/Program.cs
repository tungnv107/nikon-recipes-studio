using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Platform;
using Avalonia.Themes.Fluent;
using Avalonia.Styling;

namespace ZfRecipe;

internal static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        System.Globalization.CultureInfo.DefaultThreadCurrentUICulture=System.Globalization.CultureInfo.GetCultureInfo("en-US");
        Velopack.VelopackApp.Build().Run();
        return AppBuilder.Configure<StudioApp>().UsePlatformDetect().WithInterFont().StartWithClassicDesktopLifetime(args);
    }
}

internal sealed class StudioApp : Application
{
    public override void Initialize()
    {
        Styles.Add(new FluentTheme());
        using var iconStream = AssetLoader.Open(new Uri("avares://ZfRecipe/Branding/app-icon.png"));
        Styles.Add(new Style(s => s.Is<Window>())
        {
            Setters = { new Setter(Window.IconProperty, new WindowIcon(iconStream)) }
        });
        RequestedThemeVariant = ThemeVariant.Dark;
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            desktop.MainWindow = new StudioWindow();
        base.OnFrameworkInitializationCompleted();
    }
}
