using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using Microsoft.Win32;

namespace CopilotPulse;

internal sealed partial class DiagnosticsWindow : Window
{
    private readonly DiagnosticsViewModel viewModel;
    private readonly UtilitySkin skin;
    private bool closed;

    internal DiagnosticsWindow(Func<Task<DiagnosticReport>> diagnose)
    {
        viewModel = new DiagnosticsViewModel(diagnose, isClosed: () => closed);

        InitializeComponent();
        Icon = BrandIcon.Window;
        Height = Math.Min(740, SystemParameters.WorkArea.Height - 24);
        var root = (UIElement)Content;
        Content = null;
        DataContext = viewModel;
        skin = new UtilitySkin(this, root);

        Loaded += async (_, _) => await ReloadAsync();
        Closed += (_, _) => closed = true;
    }

    internal void ApplySkin() => skin.Apply();
    internal Task ReloadAsync() => viewModel.ReloadAsync();

#if ENABLE_REVIEW_HARNESS
    internal void ExportReview(string directory)
    {
        if (viewModel.Report != null)
            File.WriteAllText(Path.Combine(directory, "diagnostics.json"), viewModel.SerializeReport());
    }
#endif

    private void OnCheckAgainClick(object sender, RoutedEventArgs e) => _ = ReloadAsync();
    private void OnSignInClick(object sender, RoutedEventArgs e) => (Owner as MainWindow)?.OpenDiagnosticLogin();
    private void OnRefreshClick(object sender, RoutedEventArgs e) => (Owner as MainWindow)?.RefreshDiagnosticSource();
    private void OnCloseClick(object sender, RoutedEventArgs e) => Close();

    private void OnExportClick(object sender, RoutedEventArgs e)
    {
        if (viewModel.Report == null) return;
        var save = new SaveFileDialog { Filter = "JSON (*.json)|*.json", FileName = "CopilotPulse-diagnostics.json" };
        if (save.ShowDialog(this) != true) return;
        try { File.WriteAllText(save.FileName, viewModel.SerializeReport()); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { MessageBox.Show(this, viewModel.SaveFailedMessage); }
    }
}
