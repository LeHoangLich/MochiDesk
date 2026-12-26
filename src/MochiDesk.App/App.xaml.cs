using System.Windows;

namespace MochiDesk.App;

/// <summary>
/// Interaction logic for App.xaml
/// </summary>
public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        if (e.Args.Contains("--smoke-exit", StringComparer.OrdinalIgnoreCase))
        {
            Shutdown(0);
        }
    }
}

