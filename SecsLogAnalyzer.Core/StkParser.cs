using System.Text;
using System.Text.RegularExpressions;

namespace SecsLogAnalyzer.Core;

/// <summary>STK 详细处理日志解析器。每个静态类对应一种日志类型。</summary>
public static class StkLogReader
{
    /// <summary>滚动文件后缀解析：xxx.log → suffix=-1（最新），xxx.log.N → N 越大越老。</summary>
    private static readonly Regex RolledFileRe = new(@"^(.+)\.log(?:\.(\d+))?$", RegexOptions.Compiled);

    /// <summary>枚举目录下所有日志文件（含 .log / .log.1 / .log.2 滚动文件），按时间顺序排列：
    /// 同前缀组里 .log.N 先读（N 大的更老，先读），最后读 .log（最新）；
    /// 跨前缀按 base 名称升序（YYYYMMDDHH 是定宽，字符串序即时间序）。</summary>
    public static List<string> EnumerateLogFiles(string dir, string prefix)
    {
        if (!Directory.Exists(dir)) return new List<string>();
        return Directory.EnumerateFiles(dir, $"{prefix}*", SearchOption.TopDirectoryOnly)
            .Select(f =>
            {
                var name = Path.GetFileName(f);
                var m = RolledFileRe.Match(name);
                if (!m.Success) return (File: f, Base: name, Suffix: int.MinValue);
                var baseName = m.Groups[1].Value;
                var suffix = m.Groups[2].Success ? int.Parse(m.Groups[2].Value) : -1;
                return (File: f, Base: baseName, Suffix: suffix);
            })
            .OrderBy(x => x.Base, StringComparer.Ordinal)
            .ThenByDescending(x => x.Suffix)
            .Select(x => x.File)
            .ToList();
    }

    /// <summary>逐行读取所有文件，自动识别 BOM。</summary>
    public static IEnumerable<(string File, string Line)> ReadLines(IEnumerable<string> files)
    {
        foreach (var f in files)
        {
            using var reader = new StreamReader(f, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
            string? line;
            while ((line = reader.ReadLine()) != null)
                yield return (Path.GetFileName(f), line);
        }
    }

    /// <summary>提取 Carrier ID（3 字母 + 5 数字，如 CFE01046 / CBE00041）</summary>
    public static readonly Regex CarrierIdRe = new(@"\b[A-Z]{3}\d{5}\b", RegexOptions.Compiled);

    public static string ExtractCarrierId(params string[] sources)
    {
        foreach (var s in sources)
        {
            if (string.IsNullOrEmpty(s)) continue;
            var m = CarrierIdRe.Match(s);
            if (m.Success) return m.Value;
        }
        return "";
    }

    /// <summary>把 "k1: v1, k2: v2, ..." 拆成字典（用逗号切分，再按第一个冒号分键值，兼容值中含冒号）。</summary>
    public static Dictionary<string, string> ParseKvPairs(string text)
    {
        var dict = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var part in text.Split(','))
        {
            var ci = part.IndexOf(':');
            if (ci <= 0) continue;
            var k = part.Substring(0, ci).Trim();
            var v = part.Substring(ci + 1).Trim();
            if (k.Length > 0) dict[k] = v;
        }
        return dict;
    }

    /// <summary>通用日志头：YYYY-MM-DD HH:MM:SS,fff - ...</summary>
    public static readonly Regex TsRe = new(
        @"^(\d{4}-\d{2}-\d{2} \d{2}:\d{2}:\d{2},\d{3})\s+-\s+(.*)$",
        RegexOptions.Compiled);

    /// <summary>从一行里抽出 (时间戳, 余下内容)。无匹配返回空。</summary>
    public static bool TryParseTimestamp(string line, out string ts, out string rest)
    {
        var m = TsRe.Match(line);
        if (m.Success) { ts = m.Groups[1].Value; rest = m.Groups[2].Value; return true; }
        ts = rest = "";
        return false;
    }
}

// ============================================================
// Alarm: [Set Alarm] AlarmStartTime: ..., AlarmUnit: ..., AlarmCode: ..., Comment: ...
// ============================================================
public static class StkAlarmParser
{
    private static readonly Regex Re = new(
        @"^\[Set Alarm\]\s*AlarmStartTime:\s*([^,]*),\s*AlarmUnit:\s*([^,]*),\s*AlarmCode:\s*([^,]*),\s*Comment:\s*(.*)$",
        RegexOptions.Compiled);

    public static List<StkAlarmRecord> Parse(string dir)
    {
        var list = new List<StkAlarmRecord>();
        foreach (var (file, line) in StkLogReader.ReadLines(StkLogReader.EnumerateLogFiles(dir, "Alarm_")))
        {
            if (string.IsNullOrWhiteSpace(line)) continue;
            if (!StkLogReader.TryParseTimestamp(line, out var ts, out var rest)) continue;
            var m = Re.Match(rest);
            if (m.Success)
            {
                list.Add(new StkAlarmRecord
                {
                    Time = ts,
                    AlarmStartTime = m.Groups[1].Value.Trim(),
                    AlarmUnit = m.Groups[2].Value.Trim(),
                    AlarmCode = m.Groups[3].Value.Trim(),
                    Comment = m.Groups[4].Value.Trim(),
                    File = file,
                    Raw = line,
                });
            }
            else
            {
                list.Add(new StkAlarmRecord { Time = ts, File = file, Raw = line });
            }
        }
        return list;
    }
}

// ============================================================
// Event: [CommandID]: cmdid, [EQP Event] Unit: ..., Event ID: ..., Event Name: ..., Event Text: ...
// ============================================================
public static class StkEventParser
{
    private static readonly Regex Re = new(
        @"^\[CommandID\]:\s*([^,]*),\s*\[EQP Event\]\s*(.*)$",
        RegexOptions.Compiled);

    private static readonly Regex PortStateRe = new(@"Port New State:\s*(\S+)", RegexOptions.Compiled);
    private static readonly Regex BoardStateRe = new(@"Board New State:\s*(\S+)", RegexOptions.Compiled);
    private static readonly Regex CarrierReadRe = new(@"CarrierIDRead Success:\s*(\S+)", RegexOptions.Compiled);
    private static readonly Regex UpdateCarrierRe = new(@"Update Carrier:\s*(\S+)\s+at\s+(\S+)", RegexOptions.Compiled);

    public static List<StkEventRecord> Parse(string dir)
    {
        var list = new List<StkEventRecord>();
        foreach (var (file, line) in StkLogReader.ReadLines(StkLogReader.EnumerateLogFiles(dir, "Event_")))
        {
            if (string.IsNullOrWhiteSpace(line)) continue;
            if (!StkLogReader.TryParseTimestamp(line, out var ts, out var rest)) continue;
            var m = Re.Match(rest);
            if (!m.Success)
            {
                list.Add(new StkEventRecord { Time = ts, File = file, Raw = line });
                continue;
            }
            var cmdId = m.Groups[1].Value.Trim();
            var kv = StkLogReader.ParseKvPairs(m.Groups[2].Value);
            var unit = kv.GetValueOrDefault("Unit", "");
            var eventId = kv.GetValueOrDefault("Event ID", "");
            var eventName = kv.GetValueOrDefault("Event Name", "");
            var eventText = kv.GetValueOrDefault("Event Text", "");
            var carrierId = StkLogReader.ExtractCarrierId(unit, eventText, eventName);

            // 提取摘要
            string keyInfo = "";
            var pm = PortStateRe.Match(eventText);
            var bm = BoardStateRe.Match(eventText);
            var cm = CarrierReadRe.Match(eventText);
            var um = UpdateCarrierRe.Match(eventText);
            if (pm.Success) keyInfo = $"Port→{pm.Groups[1].Value}";
            else if (bm.Success) keyInfo = $"Board→{bm.Groups[1].Value}";
            else if (cm.Success) keyInfo = $"Read:{cm.Groups[1].Value}";
            else if (um.Success) keyInfo = $"Loc:{um.Groups[2].Value}({um.Groups[1].Value})";
            else if (eventText.Length > 0) keyInfo = eventText.Length > 40 ? eventText[..40] + "…" : eventText;

            list.Add(new StkEventRecord
            {
                Time = ts,
                CommandId = cmdId,
                Unit = unit,
                EventId = eventId,
                EventName = eventName,
                EventText = eventText,
                CarrierId = carrierId,
                KeyInfo = keyInfo,
                File = file,
                Raw = line,
            });
        }
        return list;
    }
}

// ============================================================
// Exception: timestamp - message (单行文本)
// ============================================================
public static class StkExceptionParser
{
    public static List<StkExceptionRecord> Parse(string dir)
    {
        var list = new List<StkExceptionRecord>();
        foreach (var (file, line) in StkLogReader.ReadLines(StkLogReader.EnumerateLogFiles(dir, "Exception_")))
        {
            if (string.IsNullOrWhiteSpace(line)) continue;
            if (!StkLogReader.TryParseTimestamp(line, out var ts, out var rest)) continue;
            list.Add(new StkExceptionRecord
            {
                Time = ts,
                Message = rest.Trim(),
                File = file,
                Raw = line,
            });
        }
        return list;
    }
}

// ============================================================
// Operation: [Operation] Client: ..., User: ..., UI Name: ..., Function Name: ..., Function Data: ...
// ============================================================
public static class StkOperationParser
{
    private static readonly Regex Re = new(@"^\[Operation\]\s*(.*)$", RegexOptions.Compiled);

    public static List<StkOperationRecord> Parse(string dir)
    {
        var list = new List<StkOperationRecord>();
        foreach (var (file, line) in StkLogReader.ReadLines(StkLogReader.EnumerateLogFiles(dir, "Operation_")))
        {
            if (string.IsNullOrWhiteSpace(line)) continue;
            if (!StkLogReader.TryParseTimestamp(line, out var ts, out var rest)) continue;
            var m = Re.Match(rest);
            if (!m.Success)
            {
                list.Add(new StkOperationRecord { Time = ts, File = file, Raw = line });
                continue;
            }
            var kv = StkLogReader.ParseKvPairs(m.Groups[1].Value);
            list.Add(new StkOperationRecord
            {
                Time = ts,
                Client = kv.GetValueOrDefault("Client", ""),
                User = kv.GetValueOrDefault("User", ""),
                UiName = kv.GetValueOrDefault("UI Name", ""),
                FunctionName = kv.GetValueOrDefault("Function Name", ""),
                FunctionData = kv.GetValueOrDefault("Function Data", ""),
                File = file,
                Raw = line,
            });
        }
        return list;
    }
}

// ============================================================
// PIO: [PIO] Port Name: ..., Direction: ..., Connect Module: ..., IO Name: ..., IO Value: ...
// ============================================================
public static class StkPioParser
{
    private static readonly Regex Re = new(@"^\[PIO\]\s*(.*)$", RegexOptions.Compiled);

    public static List<StkPioRecord> Parse(string dir)
    {
        var list = new List<StkPioRecord>();
        foreach (var (file, line) in StkLogReader.ReadLines(StkLogReader.EnumerateLogFiles(dir, "PIO_")))
        {
            if (string.IsNullOrWhiteSpace(line)) continue;
            if (!StkLogReader.TryParseTimestamp(line, out var ts, out var rest)) continue;
            var m = Re.Match(rest);
            if (!m.Success)
            {
                list.Add(new StkPioRecord { Time = ts, File = file, Raw = line });
                continue;
            }
            var kv = StkLogReader.ParseKvPairs(m.Groups[1].Value);
            list.Add(new StkPioRecord
            {
                Time = ts,
                PortName = kv.GetValueOrDefault("Port Name", ""),
                Direction = kv.GetValueOrDefault("Direction", ""),
                ConnectModule = kv.GetValueOrDefault("Connect Module", ""),
                IoName = kv.GetValueOrDefault("IO Name", ""),
                IoValue = kv.GetValueOrDefault("IO Value", ""),
                File = file,
                Raw = line,
            });
        }
        return list;
    }
}

// ============================================================
// PLC: [PLC] Unit: ..., IO Type: ..., IO Name: ..., IO Value: ...
// ============================================================
public static class StkPlcParser
{
    private static readonly Regex Re = new(@"^\[PLC\]\s*(.*)$", RegexOptions.Compiled);

    public static List<StkPlcRecord> Parse(string dir)
    {
        var list = new List<StkPlcRecord>();
        foreach (var (file, line) in StkLogReader.ReadLines(StkLogReader.EnumerateLogFiles(dir, "PLC_")))
        {
            if (string.IsNullOrWhiteSpace(line)) continue;
            if (!StkLogReader.TryParseTimestamp(line, out var ts, out var rest)) continue;
            var m = Re.Match(rest);
            if (!m.Success)
            {
                list.Add(new StkPlcRecord { Time = ts, File = file, Raw = line });
                continue;
            }
            var kv = StkLogReader.ParseKvPairs(m.Groups[1].Value);
            list.Add(new StkPlcRecord
            {
                Time = ts,
                Unit = kv.GetValueOrDefault("Unit", ""),
                IoType = kv.GetValueOrDefault("IO Type", ""),
                IoName = kv.GetValueOrDefault("IO Name", ""),
                IoValue = kv.GetValueOrDefault("IO Value", ""),
                File = file,
                Raw = line,
            });
        }
        return list;
    }
}

// ============================================================
// SC: timestamp - message (单行文本，如 SCMode.Normal:添加任务)
// ============================================================
public static class StkScParser
{
    public static List<StkScRecord> Parse(string dir)
    {
        var list = new List<StkScRecord>();
        foreach (var (file, line) in StkLogReader.ReadLines(StkLogReader.EnumerateLogFiles(dir, "SC_")))
        {
            if (string.IsNullOrWhiteSpace(line)) continue;
            if (!StkLogReader.TryParseTimestamp(line, out var ts, out var rest)) continue;
            list.Add(new StkScRecord
            {
                Time = ts,
                Message = rest.Trim(),
                File = file,
                Raw = line,
            });
        }
        return list;
    }
}

// ============================================================
// Transfer: 3 子类型 [Create Transfer Command] / [Crane Transfer Start] / [Crane Transfer End]
// ============================================================
public static class StkTransferParser
{
    private static readonly Regex TagRe = new(
        @"^\[(Create Transfer Command|Crane Transfer Start|Crane Transfer End)\]\s*(.*)$",
        RegexOptions.Compiled);

    public static List<StkTransferRecord> Parse(string dir)
    {
        var list = new List<StkTransferRecord>();
        foreach (var (file, line) in StkLogReader.ReadLines(StkLogReader.EnumerateLogFiles(dir, "Transfer_")))
        {
            if (string.IsNullOrWhiteSpace(line)) continue;
            if (!StkLogReader.TryParseTimestamp(line, out var ts, out var rest)) continue;
            var m = TagRe.Match(rest);
            if (!m.Success)
            {
                list.Add(new StkTransferRecord { Time = ts, File = file, Raw = line });
                continue;
            }
            var kind = m.Groups[1].Value switch
            {
                "Create Transfer Command" => "Create",
                "Crane Transfer Start" => "Start",
                "Crane Transfer End" => "End",
                _ => "",
            };
            var kv = StkLogReader.ParseKvPairs(m.Groups[2].Value);
            list.Add(new StkTransferRecord
            {
                Time = ts,
                Kind = kind,
                CmdCreateTime = kv.GetValueOrDefault("CmdCreateTime", ""),
                CmdId = kv.GetValueOrDefault("CmdID", ""),
                CarrierId = kv.GetValueOrDefault("CarrierID", ""),
                CmdSrc = kv.GetValueOrDefault("CmdSrc", ""),
                CmdType = kv.GetValueOrDefault("CmdType", ""),
                TransferType = kv.GetValueOrDefault("TransferType", ""),
                CmdPriority = kv.GetValueOrDefault("CmdPriority", ""),
                SrcLoc = kv.GetValueOrDefault("strSrcLoc", ""),
                DestLoc = kv.GetValueOrDefault("DestLoc", ""),
                CalPriority = kv.GetValueOrDefault("CalPriority", ""),
                CraneId = kv.GetValueOrDefault("CraneID", ""),
                FirstSecond = kv.GetValueOrDefault("FirstSecond", ""),
                CmdState = kv.GetValueOrDefault("CmdState", ""),
                DelayReason = kv.GetValueOrDefault("DelayReason", ""),
                Comment = kv.GetValueOrDefault("Comment", ""),
                File = file,
                Raw = line,
            });
        }
        return list;
    }
}

// ============================================================
// WCF: timestamp - Receive From <ip>: <method>  /  Send To <ip>: <method>
// ============================================================
public static class StkWcfParser
{
    private static readonly Regex Re = new(
        @"^(Receive From|Send To)\s+([^:]+):\s*(.*)$",
        RegexOptions.Compiled);

    private static string ExtractMethodName(string rest)
    {
        if (string.IsNullOrEmpty(rest)) return "";
        var comma = rest.IndexOf(',');
        var space = rest.IndexOf(' ');
        var cut = comma < 0 ? space : (space < 0 ? comma : Math.Min(comma, space));
        return cut < 0 ? rest : rest.Substring(0, cut).Trim();
    }

    public static List<StkWcfRecord> Parse(string dir)
    {
        var list = new List<StkWcfRecord>();
        foreach (var (file, line) in StkLogReader.ReadLines(StkLogReader.EnumerateLogFiles(dir, "WCF_")))
        {
            if (string.IsNullOrWhiteSpace(line)) continue;
            if (!StkLogReader.TryParseTimestamp(line, out var ts, out var rest)) continue;
            var m = Re.Match(rest);
            if (!m.Success)
            {
                list.Add(new StkWcfRecord { Time = ts, File = file, Raw = line });
                continue;
            }
            list.Add(new StkWcfRecord
            {
                Time = ts,
                Direction = m.Groups[1].Value,       // Receive From / Send To
                Peer = m.Groups[2].Value.Trim(),
                Method = ExtractMethodName(m.Groups[3].Value.Trim()),
                Parameters = m.Groups[3].Value.Trim(),
                File = file,
                Raw = line,
            });
        }
        return list;
    }
}