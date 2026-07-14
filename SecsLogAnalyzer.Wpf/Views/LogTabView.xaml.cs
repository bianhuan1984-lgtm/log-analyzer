using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using SecsLogAnalyzer.Wpf.ViewModels;

namespace SecsLogAnalyzer.Wpf.Views;

public partial class LogTabView : UserControl
{
    public LogTabView()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        Grid.Columns.Clear();
        if (e.NewValue is not LogTabViewModelBase vm) return;
        foreach (var c in vm.Columns)
        {
            var col = new DataGridTextColumn
            {
                Header = c.Header,
                Binding = new Binding(c.Path)
                {
                    Mode = BindingMode.OneWay,
                    StringFormat = c.Format,
                },
                ElementStyle = CreateCellElementStyle(),
            };
            Grid.Columns.Add(col);
        }
    }

    private void Grid_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        try
        {
            // 双击行（不是表头）才弹窗
            if (e.OriginalSource is not DependencyObject d) return;
            var row = FindAncestor<DataGridRow>(d);
            if (row?.Item is not object record) return;
            var title = DataContext is LogTabViewModelBase vm ? $"{vm.DisplayName} 记录详情" : "记录详情";
            var win = new RecordDetailWindow(record, title)
            {
                Owner = Window.GetWindow(this),
            };
            win.Show();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"弹窗失败：\n{ex.GetType().Name}: {ex.Message}\n\n{ex.StackTrace}", "错误",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private static T? FindAncestor<T>(DependencyObject d) where T : DependencyObject
    {
        while (d != null && d is not T) d = VisualTreeHelper.GetParent(d) ?? LogicalTreeHelper.GetParent(d);
        return d as T;
    }

    private static Style CreateCellElementStyle()
    {
        var s = new Style(typeof(TextBlock));
        s.Setters.Add(new Setter(TextBlock.VerticalAlignmentProperty, VerticalAlignment.Center));
        s.Setters.Add(new Setter(TextBlock.PaddingProperty, new Thickness(6, 0, 6, 0)));
        s.Setters.Add(new Setter(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis));
        return s;
    }
}