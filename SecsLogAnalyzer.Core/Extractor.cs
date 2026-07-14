using System.Collections.ObjectModel;

namespace SecsLogAnalyzer.Core;

/// <summary>从结构化 SECS-II 消息中提取命令、参数、应答、事件、告警。</summary>
public static class Extractor
{
    /// <summary>CEID → 语义。基于 EqpEvent 枚举，CEID 未在枚举内返回空。</summary>
    public static string LabelCeid(string ceid)
    {
        if (string.IsNullOrEmpty(ceid)) return "";
        if (!uint.TryParse(ceid, out var v)) return "";
        return Enum.IsDefined(typeof(EqpEvent), v) ? ((EqpEvent)v).ToString() : "";
    }

    /// <summary>S2F49 TRANSFER 命令参数</summary>
    public static Dictionary<string, string> ExtractTransferCmd(Item? root)
    {
        var result = new Dictionary<string, string>();
        if (root is not { IsList: true } || root.Children.Count < 4) return result;

        if (root.Children[2].Type == "A")
            result["CMD"] = root.Children[2].Value ?? "";

        var paramBlock = root.Children[3];
        if (!paramBlock.IsList) return result;

        foreach (var section in paramBlock.Children)
        {
            if (!section.IsList || section.Children.Count != 2) continue;
            var sectionName = section.Children[0].Value;
            var body = section.Children[1];
            if (sectionName == "COMMANDINFO")
            {
                foreach (var pair in body.Children)
                {
                    if (pair.IsList && pair.Children.Count == 2)
                    {
                        var k = pair.Children[0].Value;
                        var v = pair.Children[1].Value;
                        if (k != null && v != null) result[k] = v;
                    }
                }
            }
            else if (sectionName == "TRANSFERINFO")
            {
                foreach (var pair in body.Children)
                {
                    if (pair.IsList && pair.Children.Count == 2)
                    {
                        var k = pair.Children[0].Value;
                        var v = pair.Children[1].Value;
                        if (k != null && v != null) result[k] = v;
                    }
                }
            }
        }
        return result;
    }

    /// <summary>S2F41 Host 命令 (CANCEL 等)</summary>
    public static Dictionary<string, string> ExtractHostCmd(Item? root)
    {
        var result = new Dictionary<string, string>();
        if (root is not { IsList: true } || root.Children.Count < 2) return result;

        result["CMD"] = root.Children[0].Value ?? "";
        var args = root.Children[1];
        if (args.IsList)
        {
            foreach (var pair in args.Children)
            {
                if (pair.IsList && pair.Children.Count == 2)
                {
                    var k = pair.Children[0].Value;
                    var v = pair.Children[1].Value;
                    if (k != null && v != null) result[k] = v;
                }
            }
        }
        return result;
    }

    /// <summary>S6F11 事件上报: [U4, U2 CEID, L[1] [[U2 RPTID, L vars]]]</summary>
    public static (string Ceid, string RptId, List<string> Vars) ExtractEvent(Item? root)
    {
        if (root is not { IsList: true } || root.Children.Count < 3)
            return ("", "", new List<string>());

        var ceidItem = root.Children[1];
        var ceid = ceidItem.Type is "U2" or "U4" ? (ceidItem.Value ?? "") : "";

        var body = root.Children[2];
        if (body.IsList && body.Children.Count > 0)
        {
            var rpt = body.Children[0];
            if (rpt.IsList && rpt.Children.Count == 2)
            {
                var rptId = rpt.Children[0].Value ?? "";
                var vars = FlattenVars(rpt.Children[1]);
                return (ceid, rptId, vars);
            }
        }
        return (ceid, "", new List<string>());
    }

    /// <summary>把事件变量拍平成 ["name=val", ...] 或 ["val", ...]</summary>
    private static List<string> FlattenVars(Item item)
    {
        var flat = new List<string>();
        if (!item.IsList)
        {
            if (item.Value != null) flat.Add(item.Value);
            return flat;
        }
        foreach (var child in item.Children)
        {
            if (child.IsList && child.Children.Count == 2 && child.Children[0].Type == "A")
            {
                var k = child.Children[0].Value;
                var v = child.Children[1].Value;
                if (v == null && child.Children[1].IsList)
                {
                    var inner = FlattenVars(child.Children[1]);
                    v = string.Join("; ", inner);
                }
                flat.Add(k is null ? (v ?? "") : $"{k}={v}");
            }
            else
            {
                if (child.Value != null) flat.Add(child.Value);
                else if (child.IsList) flat.AddRange(FlattenVars(child));
            }
        }
        return flat;
    }

    /// <summary>S5F1 告警: [B ALCD, U4 ALID, A ALTX]</summary>
    public static (string Alcd, string Alid, string Altx) ExtractAlarm(Item? root)
    {
        if (root is not { IsList: true } || root.Children.Count < 3)
            return ("", "", "");
        return (
            root.Children[0].Value ?? "",
            root.Children[1].Value ?? "",
            root.Children[2].Value ?? ""
        );
    }

    /// <summary>S2F50/S2F42 应答返回码: L[2] [B code, L[0]]</summary>
    public static string? ExtractReturnCode(Item? root)
    {
        if (root is not { IsList: true } || root.Children.Count == 0) return null;
        var first = root.Children[0];
        return first.Type is "B" or "U1" or "U2" or "U4" ? first.Value : null;
    }

    /// <summary>S6F12 应答码: B[1] code</summary>
    public static string? ExtractAckCode(Item? root)
    {
        if (root == null) return null;
        return root.Type is "B" or "U1" or "U2" or "U4" ? root.Value : null;
    }

    /// <summary>对返回码做中性分类：00=OK，None=NO_reply，其它=RC=XX（不臆断失败）</summary>
    public static string RcStatus(string? rc)
    {
        if (rc == null) return "NO_reply";
        var trimmed = rc.Trim();
        if (trimmed is "00" or "0" or "") return "OK";
        return $"RC={trimmed}";
    }

    /// <summary>把所有消息整理成 命令 / 事件 / 告警 三类记录，并按 SysID 配对应答。</summary>
    public static LogRecords BuildRecords(List<Message> messages)
    {
        var bySysId = new Dictionary<int, List<Message>>();
        foreach (var m in messages)
        {
            if (!bySysId.TryGetValue(m.SysId, out var list))
                bySysId[m.SysId] = list = new List<Message>();
            list.Add(m);
        }

        Message? FindReply(int sysId, int stream, int function) =>
            bySysId.TryGetValue(sysId, out var list)
                ? list.FirstOrDefault(x => x.Stream == stream && x.Function == function)
                : null;

        var commands = new List<Command>();
        var events = new List<EventRecord>();
        var alarms = new List<AlarmRecord>();

        foreach (var m in messages)
        {
            // S2F49 TRANSFER
            if (m.Stream == 2 && m.Function == 49)
            {
                var p = ExtractTransferCmd(m.Root);
                var cmdId = p.GetValueOrDefault("COMMANDID", "");
                var reply = FindReply(m.SysId, 2, 50);
                var rc = ExtractReturnCode(reply?.Root);
                var related = new List<(string, string, string)>();
                if (cmdId.Length > 0)
                {
                    foreach (var e in messages)
                    {
                        if (e.Stream != 6 || e.Function != 11 || e.Root == null) continue;
                        var (ceid, _, vars) = ExtractEvent(e.Root);
                        if (string.Join(" | ", vars).Contains(cmdId))
                            related.Add((e.Timestamp, ceid, LabelCeid(ceid)));
                    }
                }
                commands.Add(new Command
                {
                    Time = m.Timestamp,
                    Type = "TRANSFER",
                    CmdId = cmdId,
                    Carrier = p.GetValueOrDefault("CARRIERID", ""),
                    Source = p.GetValueOrDefault("SOURCE", ""),
                    Dest = p.GetValueOrDefault("DEST", ""),
                    Priority = p.GetValueOrDefault("PRIORITY", ""),
                    Rc = rc,
                    AckTime = reply?.Timestamp ?? "",
                    SysId = m.SysId,
                    Status = RcStatus(rc),
                    Events = related,
                    Raw = string.Join("\n", m.RawLines)
                            + (reply != null ? "\n" + string.Join("\n", reply.RawLines) : ""),
                });
            }
            // S2F41 Host 命令
            else if (m.Stream == 2 && m.Function == 41)
            {
                var p = ExtractHostCmd(m.Root);
                var reply = FindReply(m.SysId, 2, 42);
                var rc = ExtractReturnCode(reply?.Root);
                commands.Add(new Command
                {
                    Time = m.Timestamp,
                    Type = p.GetValueOrDefault("CMD", "HOSTCMD"),
                    CmdId = p.GetValueOrDefault("COMMANDID", ""),
                    Rc = rc,
                    AckTime = reply?.Timestamp ?? "",
                    SysId = m.SysId,
                    Status = RcStatus(rc),
                    Raw = string.Join("\n", m.RawLines)
                            + (reply != null ? "\n" + string.Join("\n", reply.RawLines) : ""),
                });
            }
            // S6F11 事件
            else if (m.Stream == 6 && m.Function == 11 && m.Root != null)
            {
                var (ceid, rptId, vars) = ExtractEvent(m.Root);
                events.Add(new EventRecord
                {
                    Time = m.Timestamp,
                    Ceid = ceid,
                    Label = LabelCeid(ceid),
                    RptId = rptId,
                    Vars = vars,
                    SysId = m.SysId,
                    Raw = string.Join("\n", m.RawLines),
                });
            }
            // S5F1 告警
            else if (m.Stream == 5 && m.Function == 1 && m.Root != null)
            {
                var (alcd, alid, altx) = ExtractAlarm(m.Root);
                alarms.Add(new AlarmRecord
                {
                    Time = m.Timestamp,
                    Alcd = alcd,
                    Alid = alid,
                    Altx = altx,
                    SysId = m.SysId,
                    Raw = string.Join("\n", m.RawLines),
                });
            }
        }

        return new LogRecords(
            messages.AsReadOnly(),
            commands.AsReadOnly(),
            events.AsReadOnly(),
            alarms.AsReadOnly()
        );
    }
}

public static class DictExtensions
{
    public static string GetValueOrDefault(this Dictionary<string, string> d, string key, string def = "")
        => d.TryGetValue(key, out var v) ? v : def;
}