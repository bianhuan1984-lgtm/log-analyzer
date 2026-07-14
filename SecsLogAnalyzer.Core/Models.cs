using System.Collections.ObjectModel;

namespace SecsLogAnalyzer.Core;

/// <summary>SECS-II 数据项（L 列表 / A U4 U2 B 等叶子）</summary>
public sealed class Item
{
    public string Type { get; init; } = "";
    public int Count { get; init; }
    public string? Value { get; init; }
    public List<Item> Children { get; } = new();

    public bool IsList => Type == "L";

    /// <summary>对 L[n] of [A name, value] 结构返回 {name: value_item}</summary>
    public Dictionary<string, Item> FindPairs()
    {
        var dict = new Dictionary<string, Item>();
        if (!IsList) return dict;
        foreach (var child in Children)
        {
            if (child.IsList && child.Children.Count == 2
                && child.Children[0].Type == "A"
                && child.Children[1].Type != "L")
            {
                dict[child.Children[0].Value ?? ""] = child.Children[1];
            }
        }
        return dict;
    }
}

/// <summary>SECS-II 消息：头 + 数据树</summary>
public sealed class Message
{
    public string Timestamp { get; init; } = "";
    public int Stream { get; init; }
    public int Function { get; init; }
    public string Direction { get; init; } = "";   // "E->H" / "H->E"
    public int SysId { get; init; }
    public List<string> RawLines { get; } = new();
    public Item? Root { get; set; }

    public string Sf => $"S{Stream}F{Function}";
    public bool IsRequest => Function % 2 == 1;
    public bool IsReply => Function % 2 == 0;
}

/// <summary>主控命令（TRANSFER/CANCEL）+ 应答 + 关联事件</summary>
public sealed class Command
{
    public string Time { get; set; } = "";
    public string Type { get; set; } = "";
    public string CmdId { get; set; } = "";
    public string Carrier { get; set; } = "";
    public string Source { get; set; } = "";
    public string Dest { get; set; } = "";
    public string Priority { get; set; } = "";
    public string? Rc { get; set; }
    public string AckTime { get; set; } = "";
    public int SysId { get; set; }
    public string Status { get; set; } = "";
    public List<(string Time, string Ceid, string Label)> Events { get; set; } = new();
    public string Raw { get; set; } = "";

    public bool HasEvents => Events.Count > 0;

    /// <summary>事件列表的可读格式："08:00:00 [107] Transfer Started; 08:00:01 [108] ..."。供 DataGrid 直接绑定。</summary>
    public string EventsText => Events.Count == 0
        ? ""
        : string.Join("; ", Events.Select(e => $"{e.Time} [{e.Ceid}] {e.Label}"));

    /// <summary>该命令是否已完成：Events 中存在 CEID=107（TransferCompleted）或 Label == TransferCompleted。</summary>
    public bool IsCompleted =>
        Events.Any(e => e.Ceid == "107"
                       || e.Label.Equals("TransferCompleted", StringComparison.OrdinalIgnoreCase));

    /// <summary>该命令是否需要高亮提醒（红色）：无关联事件，或未完成。</summary>
    public bool NeedsAttention => !HasEvents || !IsCompleted;
}

/// <summary>S6F11 事件上报</summary>
public sealed class EventRecord
{
    public string Time { get; set; } = "";
    public string Ceid { get; set; } = "";
    public string Label { get; set; } = "";
    public string RptId { get; set; } = "";
    public List<string> Vars { get; set; } = new();
    public int SysId { get; set; }
    public string Raw { get; set; } = "";
}

/// <summary>S5F1 告警</summary>
public sealed class AlarmRecord
{
    public string Time { get; set; } = "";
    public string Alcd { get; set; } = "";
    public string Alid { get; set; } = "";
    public string Altx { get; set; } = "";
    public int SysId { get; set; }
    public string Raw { get; set; } = "";
}

/// <summary>解析后三类记录的聚合</summary>
public sealed record LogRecords(
    ReadOnlyCollection<Message> Messages,
    ReadOnlyCollection<Command> Commands,
    ReadOnlyCollection<EventRecord> Events,
    ReadOnlyCollection<AlarmRecord> Alarms);