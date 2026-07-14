using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using SecsLogAnalyzer.Wpf.ViewModels;

namespace SecsLogAnalyzer.Wpf.Views;

public partial class SecsLogView : UserControl
{
    public SecsLogView()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
        Loaded += (_, _) => BuildColumns();
    }

    private SecsLogViewModel? _vm;

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (_vm != null) _vm.PropertyChanged -= VmOnPropertyChanged;
        _vm = e.NewValue as SecsLogViewModel;
        if (_vm != null)
        {
            _vm.PropertyChanged += VmOnPropertyChanged;
            BuildColumns();
        }
    }

    private void VmOnPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SecsLogViewModel.SelectedViewKind)) BuildColumns();
    }

    private void Grid_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        try
        {
            if (e.OriginalSource is not DependencyObject d) return;
            var row = FindAncestor<DataGridRow>(d);
            if (row?.Item is not object record) return;
            var kind = _vm?.SelectedViewKind ?? "Commands";
            var title = $"SECS · {kind} 记录详情";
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

    private void BuildColumns()
    {
        if (_vm == null) return;
        Grid.Columns.Clear();
        var kind = _vm.SelectedViewKind;
        var cellStyle = CreateCellElementStyle();
        if (kind == "Messages")
        {
            AddCol("时间", "Timestamp", cellStyle);
            AddCol("SF", "Sf", cellStyle);
            AddCol("方向", "Direction", cellStyle);
            AddCol("SysId", "SysId", cellStyle);
            AddCol("原始报文", "RawLines", cellStyle, maxLength: 600);
        }
        else if (kind == "Commands")
        {
            AddCol("时间", "Time", cellStyle);
            AddCol("类型", "Type", cellStyle);
            AddCol("CmdID", "CmdId", cellStyle, maxLength: 320);
            AddCol("Carrier", "Carrier", cellStyle);
            AddCol("源", "Source", cellStyle);
            AddCol("目的", "Dest", cellStyle);
            AddCol("优先级", "Priority", cellStyle);
            AddCol("RC", "Rc", cellStyle);
            AddCol("Ack 时间", "AckTime", cellStyle);
            AddCol("SysId", "SysId", cellStyle);
            AddCol("状态", "Status", cellStyle);
            AddCol("事件", "EventsText", cellStyle, maxLength: 500);
        }
        else if (kind == "Events")
        {
            AddCol("时间", "Time", cellStyle);
            AddCol("CEID", "Ceid", cellStyle);
            AddCol("标签", "Label", cellStyle, maxLength: 320);
            AddCol("RptId", "RptId", cellStyle);
            AddCol("变量", "Vars", cellStyle, maxLength: 400);
            AddCol("SysId", "SysId", cellStyle);
        }
        else if (kind == "Alarms")
        {
            AddCol("时间", "Time", cellStyle);
            AddCol("ALCD", "Alcd", cellStyle);
            AddCol("ALID", "Alid", cellStyle);
            AddCol("描述", "Altx", cellStyle, maxLength: 400);
            AddCol("SysId", "SysId", cellStyle);
        }
    }

    private void AddCol(string header, string path, Style cellStyle, int maxLength = 200)
    {
        var col = new DataGridTextColumn
        {
            Header = header,
            Binding = new Binding(path) { Mode = BindingMode.OneWay },
            ElementStyle = cellStyle,
            MaxWidth = maxLength,
        };
        Grid.Columns.Add(col);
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