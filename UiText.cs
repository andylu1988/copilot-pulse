using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace CopilotPulse;

internal static partial class UiText
{
    private sealed class Originals { internal Dictionary<DependencyProperty, (string Source, string Display)> Values = new(); }
    private static readonly ConditionalWeakTable<DependencyObject, Originals> Sources = new();

    private static void Property(DependencyObject node, DependencyProperty property)
    {
        if (node.GetValue(property) is not string text) return;
        var values = Sources.GetOrCreateValue(node).Values;
        string source = values.TryGetValue(property, out var old) && old.Display == text ? old.Source : text;
        string display = Translate(source);
        values[property] = (source, display);
        if (text != display) node.SetCurrentValue(property, display);
    }

    internal static void Apply(DependencyObject node)
    {
        if (node is TextBlock) Property(node, TextBlock.TextProperty);
        if (node is ContentControl) Property(node, ContentControl.ContentProperty);
        if (node is HeaderedItemsControl) Property(node, HeaderedItemsControl.HeaderProperty);
        if (node is FrameworkElement) Property(node, FrameworkElement.ToolTipProperty);
        if (node is Window) Property(node, Window.TitleProperty);
        Property(node, System.Windows.Automation.AutomationProperties.NameProperty);
        if (node is ItemsControl items) foreach (object item in items.Items) if (item is DependencyObject child) Apply(child);
        if (node is Visual) for (int i = 0; i < VisualTreeHelper.GetChildrenCount(node); i++) Apply(VisualTreeHelper.GetChild(node, i));
    }
}
