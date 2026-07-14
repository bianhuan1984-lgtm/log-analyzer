using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows.Data;
using SecsLogAnalyzer.Core;

namespace SecsLogAnalyzer.Wpf.ViewModels;

/// <summary>概览 Tab：聚合各 Tab 已加载记录数 + 各类日志 Top-N 统计。</summary>
public sealed class OverviewViewModel : ObservableObject
{
    private readonly IReadOnlyList<LogTabViewModelBase> _tabs;
    private readonly SecsLogViewModel _secs;

    public OverviewViewModel(IReadOnlyList<LogTabViewModelBase> tabs, SecsLogViewModel secs)
    {
        _tabs = tabs;
        _secs = secs;
        SummaryRows = new ObservableCollection<SummaryRow>();
        TopStats = new ObservableCollection<TopStatRow>();
        RefreshCommand = new RelayCommand(_ => Refresh());
    }

    public ObservableCollection<SummaryRow> SummaryRows { get; }
    public ObservableCollection<TopStatRow> TopStats { get; }
    public RelayCommand RefreshCommand { get; }

    public string StatusText => $"已加载 {SummaryRows.Count(r => r.Count > 0)} 个来源";

    public void Refresh()
    {
        SummaryRows.Clear();
        TopStats.Clear();

        // SECS 概览
        SummaryRows.Add(new SummaryRow("SECS", "—", _secs.Messages.Count, _secs.Commands.Count, _secs.Events.Count, _secs.Alarms.Count));

        foreach (var tab in _tabs)
        {
            SummaryRows.Add(new SummaryRow(
                tab.DisplayName,
                tab.LogDirectory ?? "未选择",
                tab.Records.Count,
                null, null, null));
        }

        // Top-N 统计
        AddTopN("SECS · 命令类型", _secs.Commands.Cast<Command>().GroupBy(c => c.Type).Select(g => (g.Key, g.Count())));
        AddTopN("SECS · CEID", _secs.Events.Cast<EventRecord>().GroupBy(e => e.Ceid).Select(g => ($"{g.Key} {Extractor.LabelCeid(g.Key)}", g.Count())));
        AddTopN("SECS · 告警 ALID", _secs.Alarms.Cast<AlarmRecord>().GroupBy(a => a.Alid).Select(g => (g.Key, g.Count())));
        AddTopN("Transfer · 搬送类型", _tabs.OfType<StkTransferViewModel>().First().Records.OfType<StkTransferRecord>().GroupBy(r => r.TransferType).Select(g => (g.Key, g.Count())));
        AddTopN("Transfer · CmdState", _tabs.OfType<StkTransferViewModel>().First().Records.OfType<StkTransferRecord>().Where(r => r.Kind == "End").GroupBy(r => r.CmdState).Select(g => (g.Key, g.Count())));
        AddTopN("Event · Event Name", _tabs.OfType<StkEventViewModel>().First().Records.OfType<StkEventRecord>().GroupBy(r => r.EventName).Select(g => (g.Key, g.Count())));
        AddTopN("WCF · 方法", _tabs.OfType<StkWcfViewModel>().First().Records.OfType<StkWcfRecord>().GroupBy(r => r.Method).Select(g => (g.Key, g.Count())));
        AddTopN("PLC · IO 名 Top 30", _tabs.OfType<StkPlcViewModel>().First().Records.OfType<StkPlcRecord>().GroupBy(r => r.IoName).Select(g => (g.Key, g.Count())).OrderByDescending(p => p.Item2).Take(30));
        AddTopN("Exception · 消息 Top 30", _tabs.OfType<StkExceptionViewModel>().First().Records.OfType<StkExceptionRecord>().GroupBy(r => r.Message).Select(g => (g.Key, g.Count())).OrderByDescending(p => p.Item2).Take(30));

        OnPropertyChanged(nameof(StatusText));
    }

    private void AddTopN(string title, IEnumerable<(string, int)> source)
    {
        var list = source.OrderByDescending(p => p.Item2).ThenBy(p => p.Item1).Take(20).ToList();
        if (list.Count == 0) return;
        TopStats.Add(new TopStatRow(title, "", 0)); // 分组标题
        foreach (var (key, count) in list)
            TopStats.Add(new TopStatRow("", key, count));
    }

    public sealed record SummaryRow(string Tab, string Path, int Count, int? SecsCmds, int? SecsEvents, int? SecsAlarms);
    public sealed record TopStatRow(string Group, string Key, int Count);
}