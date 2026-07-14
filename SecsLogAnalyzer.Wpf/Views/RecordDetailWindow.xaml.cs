using System.Reflection;
using System.Windows;
using System.Windows.Controls;

namespace SecsLogAnalyzer.Wpf.Views;

public partial class RecordDetailWindow : Window
{
    public IList<FieldRow> Fields { get; }
    public string Raw { get; }

    public sealed record FieldRow(string Key, string Value);

    /// <summary>构造：传入任意记录对象，反射其公共属性生成 字段/值 列表。</summary>
    public RecordDetailWindow(object record, string displayTitle)
    {
        Fields = new List<FieldRow>();
        Raw = "";

        foreach (var p in record.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            // 跳过派生属性，避免与基础字段重复
            if (p.Name is "EventsText" or "IsCompleted" or "NeedsAttention" or "HasEvents"
                or "Sf" or "IsRequest" or "IsReply" or "TimeDt") continue;

            object? val;
            try { val = p.GetValue(record); }
            catch (Exception ex) { Fields.Add(new FieldRow(p.Name, $"【读取异常】{ex.Message}")); continue; }

            string s;
            if (val is System.Collections.IList list)
            {
                var sb = new System.Text.StringBuilder();
                var i = 0;
                foreach (var item in list)
                {
                    if (item is ValueTuple<string, string, string> t)
                        sb.AppendLine($"  [{i}] {t.Item1}  CEID={t.Item2}  {t.Item3}");
                    else
                        sb.AppendLine($"  [{i}] {item}");
                    i++;
                }
                s = sb.ToString();
            }
            else if (val is System.Collections.IEnumerable en and not string)
            {
                var sb = new System.Text.StringBuilder();
                foreach (var item in en) sb.AppendLine(item?.ToString());
                s = sb.ToString();
            }
            else
            {
                s = val?.ToString() ?? "";
            }
            Fields.Add(new FieldRow(p.Name, s));
        }

        var rawProp = record.GetType().GetProperty("Raw", BindingFlags.Public | BindingFlags.Instance);
        if (rawProp != null)
        {
            try { Raw = rawProp.GetValue(record)?.ToString() ?? ""; }
            catch { Raw = ""; }
        }

        InitializeComponent();
        // 在 InitializeComponent 之后再设 Title，覆盖 XAML 里的默认值 "记录详情"
        Title = displayTitle;
        DataContext = this;
    }

    private void CopyAll_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var sb = new System.Text.StringBuilder();
            sb.AppendLine($"# {Title}");
            sb.AppendLine();
            sb.AppendLine("## 字段");
            foreach (var f in Fields)
            {
                sb.Append(f.Key).Append(": ").AppendLine(f.Value);
            }
            if (!string.IsNullOrEmpty(Raw))
            {
                sb.AppendLine();
                sb.AppendLine("## 原始行");
                sb.Append(Raw);
            }
            Clipboard.SetText(sb.ToString());
            FlashButton(sender as Button, "复制全部");
        }
        catch (Exception ex)
        {
            MessageBox.Show($"复制失败：{ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void CopyRaw_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrEmpty(Raw)) return;
        try
        {
            Clipboard.SetText(Raw);
            FlashButton(sender as Button, "复制原始行");
        }
        catch (Exception ex)
        {
            MessageBox.Show($"复制失败：{ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private static void FlashButton(Button? btn, string originalText)
    {
        if (btn == null) return;
        btn.Content = "已复制 ✓";
        Task.Delay(1500).ContinueWith(_ =>
        {
            try { btn.Dispatcher.Invoke(() => btn.Content = originalText); }
            catch { /* 窗口可能已关闭，忽略 */ }
        });
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}