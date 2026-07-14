using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows.Data;
using SecsLogAnalyzer.Core;
using SecsLogAnalyzer.Wpf.Services;

namespace SecsLogAnalyzer.Wpf.ViewModels;

/// <summary>SECS 通信日志 Tab：加载单个 .log 文件，展示 消息/命令/事件/告警 四视图。
/// 5 个结构化过滤条件：时间(小时) / CmdId 前缀 / 源(模糊) / 目的(模糊) / 状态(枚举)。
/// 这 5 个过滤条件主要针对 Commands 视图；其它视图仅时间过滤生效。</summary>
public sealed class SecsLogViewModel : ObservableObject
{
    /// <summary>CmdID 前缀选项（全部/MES/SYS/TST）。</summary>
    public static readonly string[] CmdIdOptions = { "全部", "MES", "SYS", "TST" };

    public SecsLogViewModel()
    {
        Messages = new ObservableCollection<Message>();
        Commands = new ObservableCollection<Command>();
        Events = new ObservableCollection<EventRecord>();
        Alarms = new ObservableCollection<AlarmRecord>();

        MessagesView = CollectionViewSource.GetDefaultView(Messages);
        CommandsView = CollectionViewSource.GetDefaultView(Commands);
        EventsView = CollectionViewSource.GetDefaultView(Events);
        AlarmsView = CollectionViewSource.GetDefaultView(Alarms);

        LoadCommand = new RelayCommand(_ => _ = LoadAsync(), _ => !IsLoading && !string.IsNullOrEmpty(LogFile));
        ClearFilterCommand = new RelayCommand(_ => ResetFilters(), _ => HasAnyFilter);

        AvailableHours = new ObservableCollection<string>();
        AvailableStatuses = new ObservableCollection<string>();
        AvailableCmdIds = new ObservableCollection<string>(CmdIdOptions);

        ResetFilters(silent: true);
        SelectedViewKind = "Commands";
    }

    public ObservableCollection<Message> Messages { get; }
    public ObservableCollection<Command> Commands { get; }
    public ObservableCollection<EventRecord> Events { get; }
    public ObservableCollection<AlarmRecord> Alarms { get; }

    public ICollectionView MessagesView { get; }
    public ICollectionView CommandsView { get; }
    public ICollectionView EventsView { get; }
    public ICollectionView AlarmsView { get; }

    /// <summary>时间过滤可选值（动态：从数据中提取的小时，前置"全部"）。</summary>
    public ObservableCollection<string> AvailableHours { get; }
    /// <summary>状态过滤可选值（动态：从 Commands 中提取的去重状态，前置"全部"）。</summary>
    public ObservableCollection<string> AvailableStatuses { get; }
    /// <summary>CmdID 前缀选项（静态：全部/MES/SYS/TST）。</summary>
    public ObservableCollection<string> AvailableCmdIds { get; }

    private string? _logFile;
    public string? LogFile
    {
        get => _logFile;
        set
        {
            if (SetProperty(ref _logFile, value))
            {
                LoadCommand.RaiseCanExecuteChanged();
                OnPropertyChanged(nameof(StatusText));
            }
        }
    }

    private bool _isLoading;
    public bool IsLoading
    {
        get => _isLoading;
        private set
        {
            if (SetProperty(ref _isLoading, value))
            {
                LoadCommand.RaiseCanExecuteChanged();
                OnPropertyChanged(nameof(StatusText));
            }
        }
    }

    public string StatusText
    {
        get
        {
            if (IsLoading) return "加载中…";
            if (Messages.Count == 0) return string.IsNullOrEmpty(LogFile) ? "未选择日志" : "未加载";
            return $"{Messages.Count} 消息 · {Commands.Count} 命令 · {Events.Count} 事件 · {Alarms.Count} 告警";
        }
    }

    // ============ 5 个结构化过滤条件 ============

    private string _hourFilter = "全部";
    public string HourFilter
    {
        get => _hourFilter;
        set { if (SetProperty(ref _hourFilter, value)) ApplyFilter(); }
    }

    private string _cmdIdFilter = "全部";
    public string CmdIdFilter
    {
        get => _cmdIdFilter;
        set { if (SetProperty(ref _cmdIdFilter, value)) ApplyFilter(); }
    }

    private string _srcFilter = string.Empty;
    public string SrcFilter
    {
        get => _srcFilter;
        set { if (SetProperty(ref _srcFilter, value)) ApplyFilter(); }
    }

    private string _destFilter = string.Empty;
    public string DestFilter
    {
        get => _destFilter;
        set { if (SetProperty(ref _destFilter, value)) ApplyFilter(); }
    }

    private string _carrierFilter = string.Empty;
    public string CarrierFilter
    {
        get => _carrierFilter;
        set { if (SetProperty(ref _carrierFilter, value)) ApplyFilter(); }
    }

    private string _statusFilter = "全部";
    public string StatusFilter
    {
        get => _statusFilter;
        set { if (SetProperty(ref _statusFilter, value)) ApplyFilter(); }
    }

    private string _filterText = string.Empty;
    public string FilterText
    {
        get => _filterText;
        set
        {
            if (SetProperty(ref _filterText, value))
            {
                ClearFilterCommand.RaiseCanExecuteChanged();
                ApplyFilter();
            }
        }
    }

    public bool HasAnyFilter =>
        HourFilter != "全部"
        || CmdIdFilter != "全部"
        || !string.IsNullOrEmpty(SrcFilter)
        || !string.IsNullOrEmpty(DestFilter)
        || !string.IsNullOrEmpty(CarrierFilter)
        || StatusFilter != "全部"
        || !string.IsNullOrEmpty(FilterText);

    public void ResetFilters(bool silent = false)
    {
        HourFilter = "全部";
        CmdIdFilter = "全部";
        SrcFilter = string.Empty;
        DestFilter = string.Empty;
        CarrierFilter = string.Empty;
        StatusFilter = "全部";
        FilterText = string.Empty;
        if (!silent) ApplyFilter();
    }

    // ============ 视图切换 ============

    private string _selectedViewKind = "Commands";
    public string SelectedViewKind
    {
        get => _selectedViewKind;
        set
        {
            if (SetProperty(ref _selectedViewKind, value))
            {
                OnPropertyChanged(nameof(ActiveView));
                ApplyFilter();
            }
        }
    }

    public ICollectionView ActiveView => SelectedViewKind switch
    {
        "Messages" => MessagesView,
        "Events" => EventsView,
        "Alarms" => AlarmsView,
        _ => CommandsView,
    };

    public RelayCommand LoadCommand { get; }
    public RelayCommand ClearFilterCommand { get; }

    private object? _selectedItem;
    public object? SelectedItem
    {
        get => _selectedItem;
        set => SetProperty(ref _selectedItem, value);
    }

    public async Task LoadAsync()
    {
        if (string.IsNullOrEmpty(LogFile) || !File.Exists(LogFile)) return;
        IsLoading = true;
        try
        {
            var file = LogFile;
            var (ms, recs) = await Task.Run(() =>
            {
                var parsed = LogParser.Parse(file);
                var built = Extractor.BuildRecords(parsed);
                return (parsed, built);
            }).ConfigureAwait(true);

            Messages.Clear();
            Commands.Clear();
            Events.Clear();
            Alarms.Clear();
            foreach (var m in ms) Messages.Add(m);
            foreach (var c in recs.Commands) Commands.Add(c);
            foreach (var e in recs.Events) Events.Add(e);
            foreach (var a in recs.Alarms) Alarms.Add(a);

            PopulateDropdowns();
            ActiveView.Refresh();
        }
        finally
        {
            IsLoading = false;
            OnPropertyChanged(nameof(StatusText));
        }
    }

    /// <summary>从已加载的 Commands 里提取去重的小时列表和状态列表，前置"全部"。</summary>
    private void PopulateDropdowns()
    {
        var hours = new HashSet<string>();
        var statuses = new HashSet<string>(StringComparer.Ordinal);
        foreach (var c in Commands)
        {
            var h = ExtractHour(c.Time);
            if (!string.IsNullOrEmpty(h)) hours.Add(h);
            if (!string.IsNullOrEmpty(c.Status)) statuses.Add(c.Status);
        }
        var prevHour = HourFilter;
        var prevStatus = StatusFilter;
        AvailableHours.Clear();
        AvailableHours.Add("全部");
        foreach (var h in hours.OrderBy(x => x)) AvailableHours.Add(h);
        AvailableStatuses.Clear();
        AvailableStatuses.Add("全部");
        foreach (var s in statuses.OrderBy(x => x, StringComparer.Ordinal)) AvailableStatuses.Add(s);
        // 当前选择值若在新列表里被保留，否则回退"全部"。
        if (!AvailableHours.Contains(prevHour)) HourFilter = "全部";
        if (!AvailableStatuses.Contains(prevStatus)) StatusFilter = "全部";
    }

    private void ApplyFilter()
    {
        var text = FilterText ?? string.Empty;
        var hour = HourFilter == "全部" ? null : HourFilter;
        var cmdId = CmdIdFilter == "全部" ? null : CmdIdFilter;
        var src = SrcFilter ?? string.Empty;
        var dest = DestFilter ?? string.Empty;
        var carrier = CarrierFilter ?? string.Empty;
        var status = StatusFilter == "全部" ? null : StatusFilter;

        MessagesView.Filter = o => MatchMessage(o as Message, text, hour);
        CommandsView.Filter = o => MatchCommand(o as Command, text, hour, cmdId, src, dest, carrier, status);
        EventsView.Filter = o => MatchEvent(o as EventRecord, text, hour);
        AlarmsView.Filter = o => MatchAlarm(o as AlarmRecord, text, hour);
        ActiveView.Refresh();
        ClearFilterCommand.RaiseCanExecuteChanged();
    }

    /// <summary>从 "HH:MM:SS,fff" 或 "2026-07-10 HH:MM:SS,fff" 抽取 "HH"。</summary>
    private static string? ExtractHour(string? time)
    {
        if (string.IsNullOrEmpty(time)) return null;
        var m = HourRe.Match(time);
        return m.Success ? m.Groups[1].Value : null;
    }
    private static readonly Regex HourRe = new(@"\b(\d{2}):", RegexOptions.Compiled);

    private static bool MatchMessage(Message? m, string text, string? hour)
    {
        if (m == null) return false;
        if (hour != null && ExtractHour(m.Timestamp) != hour) return false;
        if (!string.IsNullOrEmpty(text)
            && !m.Sf.Contains(text, StringComparison.OrdinalIgnoreCase)
            && !m.Direction.Contains(text, StringComparison.OrdinalIgnoreCase)
            && !m.RawLines.Any(l => l.Contains(text, StringComparison.OrdinalIgnoreCase)))
            return false;
        return true;
    }

    private static bool MatchCommand(Command? c, string text, string? hour, string? cmdIdPrefix, string src, string dest, string carrier, string? status)
    {
        if (c == null) return false;
        if (hour != null && ExtractHour(c.Time) != hour) return false;
        if (cmdIdPrefix != null && !c.CmdId.Contains(cmdIdPrefix, StringComparison.OrdinalIgnoreCase)) return false;
        if (!string.IsNullOrEmpty(src) && !c.Source.Contains(src, StringComparison.OrdinalIgnoreCase)) return false;
        if (!string.IsNullOrEmpty(dest) && !c.Dest.Contains(dest, StringComparison.OrdinalIgnoreCase)) return false;
        if (!string.IsNullOrEmpty(carrier) && !c.Carrier.Contains(carrier, StringComparison.OrdinalIgnoreCase)) return false;
        if (status != null && c.Status != status) return false;
        if (!string.IsNullOrEmpty(text)
            && !c.CmdId.Contains(text, StringComparison.OrdinalIgnoreCase)
            && !c.Carrier.Contains(text, StringComparison.OrdinalIgnoreCase)
            && !c.Type.Contains(text, StringComparison.OrdinalIgnoreCase)
            && !c.Source.Contains(text, StringComparison.OrdinalIgnoreCase)
            && !c.Dest.Contains(text, StringComparison.OrdinalIgnoreCase)
            && (c.Rc?.Contains(text, StringComparison.OrdinalIgnoreCase) ?? false) == false
            && !c.Status.Contains(text, StringComparison.OrdinalIgnoreCase)
            && !c.Events.Any(e => e.Ceid.Contains(text) || e.Label.Contains(text, StringComparison.OrdinalIgnoreCase))
            && !c.Raw.Contains(text, StringComparison.OrdinalIgnoreCase))
            return false;
        return true;
    }

    private static bool MatchEvent(EventRecord? e, string text, string? hour)
    {
        if (e == null) return false;
        if (hour != null && ExtractHour(e.Time) != hour) return false;
        if (!string.IsNullOrEmpty(text)
            && !e.Ceid.Contains(text, StringComparison.OrdinalIgnoreCase)
            && !e.Label.Contains(text, StringComparison.OrdinalIgnoreCase)
            && !e.Vars.Any(v => v.Contains(text, StringComparison.OrdinalIgnoreCase))
            && !e.Raw.Contains(text, StringComparison.OrdinalIgnoreCase))
            return false;
        return true;
    }

    private static bool MatchAlarm(AlarmRecord? a, string text, string? hour)
    {
        if (a == null) return false;
        if (hour != null && ExtractHour(a.Time) != hour) return false;
        if (!string.IsNullOrEmpty(text)
            && !a.Alid.Contains(text, StringComparison.OrdinalIgnoreCase)
            && !a.Altx.Contains(text, StringComparison.OrdinalIgnoreCase)
            && !a.Alcd.Contains(text, StringComparison.OrdinalIgnoreCase)
            && !a.Raw.Contains(text, StringComparison.OrdinalIgnoreCase))
            return false;
        return true;
    }
}