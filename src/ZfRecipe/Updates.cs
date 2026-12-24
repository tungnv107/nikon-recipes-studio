using Velopack;

namespace ZfRecipe;

public partial class StudioWindow
{
    private bool checkingUpdate;
    private async Task CheckUpdates(bool manual)
    {
        if(checkingUpdate)return;
        checkingUpdate=true;
        try
        {
            var config=Path.Combine(Path.GetDirectoryName(library.BankPath)!,"updates-folder.txt");
            var source=Environment.GetEnvironmentVariable("ZFRECIPE_UPDATE_FEED")?.Trim();
            if(string.IsNullOrEmpty(source) && File.Exists(config))source=File.ReadAllText(config).Trim();
            if(string.IsNullOrEmpty(source))
            {
                if(!manual)return;
                if(!await Dialog("Zf Recipe Studio updates","Choose the release folder containing releases.*.json and the .nupkg packages. The installed app will check it on startup.","Choose folder…","Close",false))return;
                source=await Folder("Choose a Velopack release folder");if(source==null)return;
            }
            if(!Directory.Exists(source) && !(Uri.TryCreate(source,UriKind.Absolute,out var uri)&&uri.Scheme=="https"))
                throw new IOException("The update source is unavailable.");
            var manager=new UpdateManager(source);
            if(!manager.IsInstalled)
            {
                if(manual)await Dialog("Standalone ZIP edition","Automatic updates are available in the installed edition. To update the ZIP edition, extract the new version into a separate folder and open it.","OK","Close",false);
                return;
            }
            var update=await manager.CheckForUpdatesAsync();
            if(manual && Directory.Exists(source)){Directory.CreateDirectory(Path.GetDirectoryName(config)!);AtomicBytes(config,System.Text.Encoding.UTF8.GetBytes(source));}
            if(update==null){if(manual)Status.Text="You have the latest version on this channel.";return;}
            if(!await Dialog("Zf Recipe Studio updates",$"Version {update.TargetFullRelease.Version} is available. Download, verify, and restart?","Updates","Later",false)||!await MayReplace())return;
            await manager.DownloadUpdatesAsync(update);
            allowClose=true;manager.ApplyUpdatesAndRestart(update);
        }
        catch(Exception e){Status.Text="Unable to update. "+e.Message;}
        finally{checkingUpdate=false;}
    }
}
