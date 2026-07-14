using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace SecsLogAnalyzer.Wpf.Views;

public partial class TimelineView : UserControl
{
    public TimelineView() => InitializeComponent();

    private void Grid_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        try
        {
            if (e.OriginalSource is not DependencyObject d) return;
            var row = FindAncestor<DataGridRow>(d);
            if (row?.Item is not object record) return;
            var win = new RecordDetailWindow(record, "时间线记录详情")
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
}