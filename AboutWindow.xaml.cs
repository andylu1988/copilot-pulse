using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;

namespace CopilotPulse;

internal sealed partial class AboutWindow : Window
{
    private readonly UpdateService service = new();
    private readonly CancellationTokenSource cancel = new();
    private readonly Action openUpdates;
    private readonly AboutViewModel viewModel;

    internal AboutWindow(Preferences preferences, Action openUpdates)
    {
        this.openUpdates = openUpdates;
        viewModel = new AboutViewModel(
            preferences,
            async (repo, ct) => (await service.LatestAsync(repo, ct))?.Version,
            () => App.Demo || App.Smoke);

        InitializeComponent();
        Icon = BrandIcon.Window;
        var root = (UIElement)Content;
        Content = null;
        DataContext = viewModel;
        _ = new UtilitySkin(this, root);

        Loaded += async (_, _) => await CheckLatestAsync();
        Closed += (_, _) => cancel.Cancel();
    }

    internal Task CheckLatestAsync() => viewModel.CheckLatestAsync(cancel.Token);

    private void OnCheckLatestClick(object sender, RoutedEventArgs e) => _ = CheckLatestAsync();
    private void OnOpenUpdatesClick(object sender, RoutedEventArgs e) => openUpdates();
    private void OnProjectClick(object sender, RoutedEventArgs e) =>
        Process.Start(new ProcessStartInfo("https://github.com/andylu1988/copilot-pulse") { UseShellExecute = true });
}
