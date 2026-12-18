using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;

namespace CopilotPulse;

internal sealed partial class UpdateWindow : Window
{
    private readonly UpdateService service = new();
    private readonly CancellationTokenSource cancel = new();
    private readonly UpdateViewModel viewModel;

    internal Task? PendingUpdate { get; private set; }

    internal UpdateWindow(Preferences preferences, UpdateRelease? initialRelease = null, string? initialInstaller = null, UpdateActions? actions = null)
    {
        var effectiveActions = actions ?? new UpdateActions(
            service.CheckAsync,
            service.DownloadAsync,
            (path, available) => UpdateHandoff.LaunchAsync(path, available),
            () => Application.Current.Shutdown());

        viewModel = new UpdateViewModel(
            preferences,
            initialRelease,
            initialInstaller,
            effectiveActions,
            p => { if (!App.Demo && !App.Smoke) Store.Write("preferences.json", p); });

        InitializeComponent();
        Icon = BrandIcon.Window;
        var root = (UIElement)Content;
        Content = null;
        DataContext = viewModel;
        _ = new UtilitySkin(this, root);

        Closing += (_, e) => { if (viewModel.IsApplying) e.Cancel = true; };
        Closed += (_, _) => { cancel.Cancel(); cancel.Dispose(); };
    }

    private void OnInstallClick(object sender, RoutedEventArgs e) => PendingUpdate = viewModel.UpdateAsync(cancel.Token);
    private void OnCheckClick(object sender, RoutedEventArgs e) => _ = viewModel.CheckAsync(cancel.Token);
    private void OnBrowserClick(object sender, RoutedEventArgs e)
    {
        try { Process.Start(new ProcessStartInfo(viewModel.ReleasePageUrl) { UseShellExecute = true }); }
        catch (System.Exception) { }
    }
}
