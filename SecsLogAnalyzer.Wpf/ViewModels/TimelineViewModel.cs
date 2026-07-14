using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Windows.Data;
using SecsLogAnalyzer.Core;

namespace SecsLogAnalyzer.Wpf.ViewModels;

/// <summary>跨日志时间线：输入 CmdID 或 CarrierID，从已加载的多个 Tab 里收集事件，按时间排序展示。</summary>
public sealed class TimelineViewModel : ObservableObject
{
    private readonly SecsLogViewModel _secs;
    private readonly StkTransferViewModel _transfer;
    private readonly StkEventViewModel _event;
    private readonly StkWcfViewModel _wcf;
    private readonly StkOperationViewModel _operation;
    private readonly StkAlarmViewModel _alarm;
    private readonly StkExceptionViewModel _exception;

    public TimelineViewModel(
        SecsLogViewModel secs,
        StkTransferViewModel transfer,
        StkEventViewModel @event,
        StkWcfViewModel wcf,
        StkOperationViewModel operation,
        StkAlarmViewModel alarm,
        StkExceptionViewModel exception)
    {
        _secs = secs;
        _transfer = transfer;
        _event = @event;
        _wcf = wcf;
        _operation = operation;
        _alarm = alarm;
        _exception = exception;

        Entries = new ObservableCollection<TimelineEntry>();
        View = CollectionViewSource.GetDefaultView(Entries);
        View.SortDescriptions.Add(new SortDescription(nameof(TimelineEntry.TimeDt), ListSortDirection.Ascending));

        SearchCommand = new RelayCommand(_ => Search(), _ => !string.IsNullOrEmpty(CmdId) || !string.IsNullOrEmpty(CarrierId));
        ClearCommand = new RelayCommand(_ => { CmdId = string.Empty; CarrierId = string.Empty; Entries.Clear(); });
    }

    private string _cmdId = string.Empty;
    public string CmdId
    {
        get => _cmdId;
        set
        {
            if (SetProperty(ref _cmdId, value)) SearchCommand.RaiseCanExecuteChanged();
        }
    }

    private string _carrierId = string.Empty;
    public string CarrierId
    {
        get => _carrierId;
        set
        {
            if (SetProperty(ref _carrierId, value)) SearchCommand.RaiseCanExecuteChanged();
        }
    }

    public ObservableCollection<TimelineEntry> Entries { get; }
    public ICollectionView View { get; }

    public RelayCommand SearchCommand { get; }
    public RelayCommand ClearCommand { get; }

    private static DateTime? ParseTime(string s)
    {
        // STK 时间戳形如 2026-07-10 00:00:02,719
        return DateTime.TryParseExact(
            s.Replace(',', '.'),
            "yyyy-MM-dd HH:mm:ss.fff",
            CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeLocal,
            out var dt) ? dt : null;
    }

    // 仅时间（SECS 日志头）：HH:MM:SS.fff
    private static readonly Regex TimeOnlyRe = new(@"^\d{2}:\d{2}:\d{2}[.,]\d{3}$", RegexOptions.Compiled);
    // 完整时间戳：YYYY-MM-DD HH:MM:SS,fff
    private static readonly Regex FullTsRe = new(@"^(\d{4}-\d{2}-\d{2}) \d{2}:\d{2}:\d{2}[.,]\d{3}$", RegexOptions.Compiled);

    /// <summary>同一时刻多来源条目的次级排序：SECS 触发 → WCF 转发 → GUI 操作 → Transfer 执行 → Event 状态变化 → Alarm/Exception。</summary>
    private static int SourceOrder(string src) => src switch
    {
        "SECS" => 0,
        "WCF" => 1,
        "Operation" => 2,
        "Transfer" => 3,
        "Event" => 4,
        "Alarm" => 5,
        "Exception" => 6,
        _ => 99,
    };

    /// <summary>Transfer 三段的内部次序：Create → Start → End。</summary>
    private static int TransferKindOrder(string eventType) => eventType switch
    {
        "Create" => 0,
        "Start" => 1,
        "End" => 2,
        _ => 3,
    };

    /// <summary>统一所有条目的 Time/TimeDt：把仅有时间的 SECS 行补上从 STK 行推断的日期，并格式化为完整时间戳。</summary>
    private static void NormalizeTimes(List<TimelineEntry> entries)
    {
        // 从已有完整时间戳的条目中取一个日期作为 SECS-only 行的回退日期
        string fallbackDate = "";
        foreach (var e in entries)
        {
            var m = FullTsRe.Match(e.Time);
            if (m.Success) { fallbackDate = m.Groups[1].Value; break; }
        }

        foreach (var e in entries)
        {
            var t = e.Time ?? "";
            if (TimeOnlyRe.IsMatch(t) && !string.IsNullOrEmpty(fallbackDate))
                t = $"{fallbackDate} {t}";
            t = t.Replace(',', '.');
            if (DateTime.TryParseExact(t, "yyyy-MM-dd HH:mm:ss.fff",
                CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out var dt))
            {
                e.TimeDt = dt;
                e.Time = dt.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture);
            }
            else if (DateTime.TryParse(t, CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out dt))
            {
                e.TimeDt = dt;
                e.Time = dt.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture);
            }
        }
    }

    private object? _selectedItem;
    public object? SelectedItem
    {
        get => _selectedItem;
        set => SetProperty(ref _selectedItem, value);
    }

    private bool _isSearching;
    public bool IsSearching
    {
        get => _isSearching;
        private set => SetProperty(ref _isSearching, value);
    }

    public string StatusText => Entries.Count == 0 ? "未查询" : $"{Entries.Count} 条时间线";

    public async void Search()
    {
        if (string.IsNullOrEmpty(CmdId) && string.IsNullOrEmpty(CarrierId)) return;
        IsSearching = true;
        try
        {
            var cmdId = CmdId.Trim();
            var carrierId = CarrierId.Trim();
            var list = await Task.Run(() => CollectEntries(cmdId, carrierId)).ConfigureAwait(true);
            NormalizeTimes(list);
            // 预排序：主键 TimeDt 升序；同一时刻按来源次级排序
            //   SECS → WCF → Operation → Transfer(Create→Start→End) → Event → Alarm → Exception
            // View.SortDescription 仅按 TimeDt 单键排，ListCollectionView 稳定排序会保留
            // 这里 ThenBy 链建立的相对顺序作为并列时的 tie-breaker
            list = list
                .OrderBy(e => e.TimeDt)
                .ThenBy(e => SourceOrder(e.Source))
                .ThenBy(e => e.Source == "Transfer" ? TransferKindOrder(e.EventType) : 0)
                .ToList();
            Entries.Clear();
            foreach (var e in list) Entries.Add(e);
            View.Refresh();
            OnPropertyChanged(nameof(StatusText));
        }
        finally
        {
            IsSearching = false;
        }
    }

    private List<TimelineEntry> CollectEntries(string cmdId, string carrierId)
    {
        var result = new List<TimelineEntry>();
        var addedEvents = new HashSet<StkEventRecord>();
        // 记录每个 CmdID 的 Start/End 时间，用于后续时间窗 Event 收集
        var startByCmd = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
        var endByCmd = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);

        // Transfer — 按 CmdID 直接匹配（Create/Start/End 三段）。
        foreach (var r in _transfer.Records.OfType<StkTransferRecord>())
        {
            if (!string.IsNullOrEmpty(cmdId) && !r.CmdId.Equals(cmdId, StringComparison.OrdinalIgnoreCase)) continue;
            if (string.IsNullOrEmpty(cmdId) && !string.IsNullOrEmpty(carrierId)
                && !r.CarrierId.Equals(carrierId, StringComparison.OrdinalIgnoreCase)) continue;
            result.Add(new TimelineEntry
            {
                Time = r.Time,
                Source = "Transfer",
                EventType = r.Kind,
                Detail = $"Cmd={r.CmdId} Carrier={r.CarrierId} {r.TransferType} {r.SrcLoc}→{r.DestLoc} {r.CmdState} {r.DelayReason}".Trim(),
                Raw = r.Raw,
            });
            if (r.Kind == "Start" && ParseTime(r.Time) is { } s) startByCmd[r.CmdId] = s;
            else if (r.Kind == "End" && ParseTime(r.Time) is { } e) endByCmd[r.CmdId] = e;
        }

        // Event — 按 CarrierID 或 CmdID 匹配（Event Text 可能含 CarrierID/位置）。
        foreach (var r in _event.Records.OfType<StkEventRecord>())
        {
            bool match = false;
            if (!string.IsNullOrEmpty(carrierId) && r.CarrierId.Equals(carrierId, StringComparison.OrdinalIgnoreCase)) match = true;
            if (!string.IsNullOrEmpty(cmdId) && r.CommandId.Equals(cmdId, StringComparison.OrdinalIgnoreCase)) match = true;
            if (!match && (!string.IsNullOrEmpty(carrierId) || !string.IsNullOrEmpty(cmdId)))
            {
                if ((!string.IsNullOrEmpty(carrierId) && r.EventText.Contains(carrierId, StringComparison.OrdinalIgnoreCase))
                    || (!string.IsNullOrEmpty(cmdId) && r.EventText.Contains(cmdId, StringComparison.OrdinalIgnoreCase)))
                    match = true;
            }
            if (!match) continue;
            result.Add(new TimelineEntry
            {
                Time = r.Time,
                Source = "Event",
                EventType = r.EventName,
                Detail = $"Unit={r.Unit} Carrier={r.CarrierId} {r.KeyInfo}".Trim(),
                Raw = r.Raw,
            });
            addedEvents.Add(r);
        }

        // WCF — Transfer/Pause/Resume 方法，按原始行包含 CmdID/CarrierID。
        foreach (var r in _wcf.Records.OfType<StkWcfRecord>())
        {
            if (r.Method != "Transfer" && r.Method != "Pause" && r.Method != "Resume") continue;
            bool match = false;
            if (!string.IsNullOrEmpty(carrierId) && r.Raw.Contains(carrierId, StringComparison.OrdinalIgnoreCase)) match = true;
            if (!string.IsNullOrEmpty(cmdId) && r.Raw.Contains(cmdId, StringComparison.OrdinalIgnoreCase)) match = true;
            if (string.IsNullOrEmpty(carrierId) && string.IsNullOrEmpty(cmdId)) match = true;
            if (!match) continue;
            result.Add(new TimelineEntry
            {
                Time = r.Time,
                Source = "WCF",
                EventType = r.Method,
                Detail = $"{r.Direction} {r.Peer}: {r.Method}",
                Raw = r.Raw,
            });
        }

        // Operation — Function Name=Transfer 且原始行包含 CmdID/CarrierID。
        foreach (var r in _operation.Records.OfType<StkOperationRecord>())
        {
            if (r.FunctionName != "Transfer" && r.FunctionName != "Pause" && r.FunctionName != "Resume") continue;
            bool match = false;
            if (!string.IsNullOrEmpty(carrierId) && (r.FunctionData.Contains(carrierId, StringComparison.OrdinalIgnoreCase) || r.Raw.Contains(carrierId, StringComparison.OrdinalIgnoreCase))) match = true;
            if (!string.IsNullOrEmpty(cmdId) && (r.FunctionData.Contains(cmdId, StringComparison.OrdinalIgnoreCase) || r.Raw.Contains(cmdId, StringComparison.OrdinalIgnoreCase))) match = true;
            if (string.IsNullOrEmpty(carrierId) && string.IsNullOrEmpty(cmdId)) match = true;
            if (!match) continue;
            result.Add(new TimelineEntry
            {
                Time = r.Time,
                Source = "Operation",
                EventType = r.FunctionName,
                Detail = $"User={r.User} UI={r.UiName} Data={r.FunctionData}".Trim(),
                Raw = r.Raw,
            });
        }

        // SECS — S2F49/S2F50/S6F11，按原始行包含 CmdID/CarrierID。
        foreach (var c in _secs.Commands)
        {
            bool match = false;
            if (!string.IsNullOrEmpty(cmdId) && c.CmdId.Equals(cmdId, StringComparison.OrdinalIgnoreCase)) match = true;
            if (!string.IsNullOrEmpty(carrierId) && c.Carrier.Equals(carrierId, StringComparison.OrdinalIgnoreCase)) match = true;
            if (!match) continue;
            result.Add(new TimelineEntry
            {
                Time = c.Time,
                Source = "SECS",
                EventType = c.Type,
                Detail = $"Cmd={c.CmdId} Carrier={c.Carrier} {c.Source}→{c.Dest} RC={c.Rc} ({c.Status})",
                Raw = c.Raw,
            });
            foreach (var ev in c.Events)
            {
                result.Add(new TimelineEntry
                {
                    Time = ev.Time,
                    Source = "SECS",
                    EventType = $"S6F11 CEID={ev.Ceid}",
                    Detail = ev.Label,
                    Raw = "",
                });
            }
        }

        // Alarm/Exception — 时间窗内的相邻条目：按 CmdID/CarrierID 出现时间窗 ±2min 取相邻。
        if (result.Count > 0)
        {
            var times = result.Select(e => ParseTime(e.Time)).Where(t => t.HasValue).Select(t => t!.Value).ToList();
            if (times.Count > 0)
            {
                var min = times.Min().AddMinutes(-2);
                var max = times.Max().AddMinutes(2);
                foreach (var a in _alarm.Records.OfType<StkAlarmRecord>())
                {
                    if (ParseTime(a.Time) is { } t && t >= min && t <= max)
                        result.Add(new TimelineEntry { Time = a.Time, Source = "Alarm", EventType = a.AlarmCode, Detail = a.Comment, Raw = a.Raw });
                }
                foreach (var x in _exception.Records.OfType<StkExceptionRecord>())
                {
                    if (ParseTime(x.Time) is { } t && t >= min && t <= max)
                        result.Add(new TimelineEntry { Time = x.Time, Source = "Exception", EventType = "", Detail = x.Message, Raw = x.Raw });
                }
            }
        }

        // 补充：Transfer Start..End 时间窗内，Unit 含 "Crane" 或 "_RM" 的 Event 日志
        // 这些 Event 通常与搬送执行直接相关（Crane/Robot Module 的状态变化），但 Event Text 不一定含 CmdID/CarrierID
        if (startByCmd.Count > 0 && endByCmd.Count > 0)
        {
            var windows = new List<(DateTime Start, DateTime End)>();
            foreach (var (cid, s) in startByCmd)
            {
                if (endByCmd.TryGetValue(cid, out var e) && s <= e)
                    windows.Add((s, e));
            }
            if (windows.Count > 0)
            {
                foreach (var r in _event.Records.OfType<StkEventRecord>())
                {
                    if (addedEvents.Contains(r)) continue;
                    if (string.IsNullOrEmpty(r.Unit)) continue;
                    if (!r.Unit.Contains("Crane", StringComparison.OrdinalIgnoreCase)
                        && !r.Unit.Contains("_RM", StringComparison.OrdinalIgnoreCase)) continue;
                    var t = ParseTime(r.Time);
                    if (t is null) continue;
                    bool inWindow = false;
                    foreach (var (s, e) in windows)
                    {
                        if (t >= s && t <= e) { inWindow = true; break; }
                    }
                    if (!inWindow) continue;
                    result.Add(new TimelineEntry
                    {
                        Time = r.Time,
                        Source = "Event",
                        EventType = r.EventName,
                        Detail = $"Unit={r.Unit} Carrier={r.CarrierId} {r.KeyInfo}".Trim(),
                        Raw = r.Raw,
                    });
                    addedEvents.Add(r);
                }
            }
        }

        return result;
    }
}