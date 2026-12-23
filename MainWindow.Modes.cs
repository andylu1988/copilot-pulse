using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace CopilotPulse;

public partial class MainWindow
{
    private string appliedMode="";
    private void InitializeDisplayMode()
    {
        preferences.DisplayMode=DisplayModes.Normalize(preferences.DisplayMode,preferences.Compact);
        if(App.MiniAtStartup && preferences.DisplayMode!="mini")
        {
            preferences.MiniReturnMode=preferences.DisplayMode=="compact" ? "compact" : "full";
            preferences.DisplayMode="mini";
        }
        ApplyDisplayMode();
        RefreshNumericState();
        UpdateTaskbarProgress();
    }
    private void ApplyDisplayMode()
    {
        string mode=DisplayModes.Normalize(preferences.DisplayMode,preferences.Compact);
        if(appliedMode==mode)return;
        if (appliedMode == "island" && IslandDrawer.Visibility == Visibility.Visible) SetIslandDrawerOpen(false);
        if (IsLoaded && !string.IsNullOrEmpty(appliedMode)) SaveCurrentModePosition(appliedMode);
        appliedMode=mode;preferences.DisplayMode=mode;
        if (mode is not ("mini" or "island")) preferences.Compact = mode == "compact";
        Width = mode == "mini" ? 244 : mode == "island" ? 380 : 408;
        FullView.Visibility = mode is "mini" or "island" ? Visibility.Collapsed : Visibility.Visible;
        MiniHost.Visibility = mode == "mini" ? Visibility.Visible : Visibility.Collapsed;
        IslandHost.Visibility = mode == "island" ? Visibility.Visible : Visibility.Collapsed;
        IslandDrawer.Visibility = Visibility.Collapsed;
        DetailsPanel.Visibility = mode == "compact" ? Visibility.Collapsed : Visibility.Visible;
        MiniTools.Visibility = Visibility.Collapsed;
        RefreshOutlineGeometry();
        RefreshDisplayEffects();
        UpdateTaskbarProgress();
        UpdateMainTimerInterval();
        if (IsLoaded) Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.ContextIdle, new Action(() => { RestoreModePosition(mode); ReinforceTopmost(); }));
    }
    private void RestoreModePosition(string mode)
    {
        if (closing || !IsLoaded) return;
        if (mode == "island")
        {
            RefreshIslandView();
            PositionIslandAtTop();
            return;
        }
        if (mode == "mini")
        {
            if (HasSavedPosition(preferences.MiniLeft, preferences.MiniTop))
            {
                automaticMove = true;
                Left = preferences.MiniLeft;
                Top = preferences.MiniTop;
                automaticMove = false;
            }
            KeepOnCurrentScreen();
            SaveCurrentModePosition("mini");
            return;
        }
        if (HasSavedPosition(preferences.Left, preferences.Top))
        {
            automaticMove = true;
            Left = preferences.Left;
            Top = preferences.Top;
            automaticMove = false;
        }
        KeepOnCurrentScreen();
        SaveCurrentModePosition(mode);
    }

    private void KeepOnCurrentScreen()
    {
        if(closing || !IsLoaded || !IsVisible)return;
        RevealTucked();
        var area=System.Windows.Forms.Screen.FromHandle(new System.Windows.Interop.WindowInteropHelper(this).Handle).WorkingArea;
        var origin=PointToScreen(new Point(0,0));var dpi=VisualTreeHelper.GetDpi(this);
        double width=ActualWidth*dpi.DpiScaleX,height=ActualHeight*dpi.DpiScaleY;
        double x=origin.X<area.Left?area.Left-origin.X:origin.X+width>area.Right?area.Right-origin.X-width:0;
        double y=origin.Y<area.Top?area.Top-origin.Y:origin.Y+height>area.Bottom?area.Bottom-origin.Y-height:0;
        if(x!=0)Left+=x/dpi.DpiScaleX;if(y!=0)Top+=y/dpi.DpiScaleY;
        SavePreferences();
    }
    private void SetDisplayMode(string mode)
    {
        RevealTucked();
        string normalizedMode = DisplayModes.Normalize(mode,preferences.Compact);
        if (normalizedMode is "mini" or "island" && preferences.DisplayMode is not "mini" and not "island")
            preferences.MiniReturnMode = preferences.DisplayMode == "compact" ? "compact" : "full";
        preferences.DisplayMode=normalizedMode;
        ApplyDisplayMode();SavePreferences();skinWindow?.RefreshSelection();
    }
    private void EnterMini(object sender,RoutedEventArgs e)
    {
        var menu = BuildMiniMetricMenu(preferences.DisplayMode != "mini");
        menu.PlacementTarget = sender as UIElement ?? MiniHost;
        menu.IsOpen = true;
    }
    private void EnterMiniDirect(object sender,RoutedEventArgs e)=>SetDisplayMode("mini");
    private void EnterIsland(object sender,RoutedEventArgs e)=>SetDisplayMode("island");
    private void ExpandMini(object sender,RoutedEventArgs e)=>SetDisplayMode(preferences.MiniReturnMode=="compact" ? "compact" : "full");
    private MenuItem BuildDisplayModeMenu()
    {
        var menu=new MenuItem {Header=UiText.Translate("显示模式")};
        foreach(string mode in new[]{"island","mini","compact","full"})
        {
            var item=new MenuItem {Header=UiText.Translate(DisplayModes.Label(mode)),IsCheckable=true,IsChecked=preferences.DisplayMode==mode};
            item.Click+=(_,_)=>SetDisplayMode(mode);menu.Items.Add(item);
        }
        return menu;
    }
    private void RefreshNumericState()
    {
        string effective=paused?"paused":status;
        if(effective=="live" && data!=null && DateTimeOffset.Now-data.FetchedAt>TimeSpan.FromSeconds(Math.Max(180,preferences.RefreshSeconds*3+30)))effective="stale";
        FullAmount.Update(data?.Total,effective,data?.FetchedAt);
        MiniDisplay.Update(ShowMiniTaskDelta ? miniBaselineDelta : ShowMiniHistoryDelta ? miniTrendDelta : data?.Total,effective,data?.FetchedAt,ShowMiniTaskDelta,MiniMetricCaption);
        RefreshDesktopAppearance(effective);
        RefreshIslandView();
    }
    private void RefreshDisplayEffects()
    {
        FullAmount.RefreshAppearance();MiniDisplay.RefreshAppearance();FullAtmosphere.RefreshAppearance();
        RefreshPacingBar();
        RefreshIslandGlowRing();
    }
    private void MiniMouseDown(object sender,MouseButtonEventArgs e)
    {
        DependencyObject? node=e.OriginalSource as DependencyObject;
        while(node!=null) {if(node is Button)return;node=VisualTreeHelper.GetParent(node);}
        if(e.ClickCount==2) {SetDisplayMode(preferences.MiniReturnMode=="compact" ? "compact" : "full");e.Handled=true;return;}
        if(e.LeftButton==MouseButtonState.Pressed && !preferences.DesktopLocked)
        {
            BeginDesktopDrag();
            try { e.Handled = true; DragMove(); }
            finally { EndDesktopDrag(); }
        }
    }
    private void MiniContextMenu(object sender,MouseButtonEventArgs e)
    {
        var menu=BuildSettingsMenu();
        var toIsland = new MenuItem { Header = UiText.T("切换至灵动岛（顶边胶囊）", "Switch to Dynamic Island") };
        toIsland.Click += (_, _) => SetDisplayMode("island");
        var expandMain = new MenuItem { Header = UiText.T("展开主面板", "Expand main panel") };
        expandMain.Click += (_, _) => ExpandMini(this, new RoutedEventArgs());
        menu.Items.Insert(0, new Separator());
        menu.Items.Insert(0, expandMain);
        menu.Items.Insert(0, toIsland);
        UiText.Apply(menu);
        menu.PlacementTarget=MiniHost;menu.Placement=PlacementMode.MousePoint;menu.IsOpen=true;e.Handled=true;
    }
    private void MiniEnter(object sender,MouseEventArgs e)
    {
        MiniTools.Visibility=Visibility.Visible;
        MiniTools.BeginAnimation(OpacityProperty,null);
        if(preferences.ReduceMotion||!SystemParameters.ClientAreaAnimation)MiniTools.Opacity=1;
        else { var fade = new DoubleAnimation(1,TimeSpan.FromMilliseconds(150)); Timeline.SetDesiredFrameRate(fade, preferences.AnimationFps); MiniTools.BeginAnimation(OpacityProperty,fade); }
    }
    private void MiniLeave(object sender,MouseEventArgs e)
    {
        double opacity=MiniTools.Opacity;
        MiniTools.BeginAnimation(OpacityProperty,null); MiniTools.Opacity=opacity;
        if(preferences.ReduceMotion||!SystemParameters.ClientAreaAnimation){MiniTools.Visibility=Visibility.Collapsed;return;}
        var fade=new DoubleAnimation(0,TimeSpan.FromMilliseconds(140));
        Timeline.SetDesiredFrameRate(fade, preferences.AnimationFps);
        fade.Completed+=(_,_)=>{if(!MiniHost.IsMouseOver)MiniTools.Visibility=Visibility.Collapsed;};
        MiniTools.BeginAnimation(OpacityProperty,fade);
    }
}
