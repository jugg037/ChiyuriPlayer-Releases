namespace ChiyuriPlayer.PC;
public partial class App : System.Windows.Application
{
    protected override void OnStartup(System.Windows.StartupEventArgs e)
    {
        LibVLCSharp.Shared.Core.Initialize();
        base.OnStartup(e);
    }
}