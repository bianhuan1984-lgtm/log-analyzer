using System.Text;
using System.Collections.ObjectModel;
using SecsLogAnalyzer.Core;

namespace SecsLogAnalyzer;

/// <summary>SECS-II 日志分析工具入口。</summary>
public static class Program
{
    public static int Main(string[] args)
    {
        // Windows 控制台默认 GBK，强制 UTF-8 让中文正常显示
        try { Console.OutputEncoding = Encoding.UTF8; } catch { }

        var opts = ParseArgs(args);
        if (opts == null) return 1;
        if (!File.Exists(opts.LogPath))
        {
            Console.Error.WriteLine($"错误: 文件不存在: {opts.LogPath}");
            return 1;
        }

        string outPath = opts.Out ?? Path.ChangeExtension(opts.LogPath, null) + "_report.html";
        string summaryPath = opts.Summary ?? Path.ChangeExtension(opts.LogPath, null) + "_summary.txt";

        Console.WriteLine($"解析日志: {opts.LogPath}");
        var messages = LogParser.Parse(opts.LogPath, opts.Encoding);
        Console.WriteLine($"解析完成: {messages.Count} 条消息");

        var records = Extractor.BuildRecords(messages);
        var summaryText = BuildSummary(records);
        Console.Write(summaryText);

        File.WriteAllText(summaryPath, summaryText, Encoding.UTF8);
        Console.WriteLine($"\n文本摘要已生成: {summaryPath}");

        HtmlReport.Render(opts.LogPath, records.Messages, records.Commands,
                          records.Events, records.Alarms, outPath);
        Console.WriteLine($"HTML 报告已生成: {outPath}");
        return 0;
    }

    private static Options? ParseArgs(string[] args)
    {
        string? log = null;
        string? outPath = null;
        string? summary = null;
        string encoding = "utf-8";

        for (int i = 0; i < args.Length; i++)
        {
            var a = args[i];
            switch (a)
            {
                case "--out": case "-o":
                    if (++i < args.Length) outPath = args[i];
                    break;
                case "--summary":
                    if (++i < args.Length) summary = args[i];
                    break;
                case "--encoding":
                    if (++i < args.Length) encoding = args[i];
                    break;
                case "-h": case "--help":
                    PrintUsage();
                    return null;
                default:
                    if (a.StartsWith("--"))
                    {
                        Console.Error.WriteLine($"未知参数: {a}");
                        PrintUsage();
                        return null;
                    }
                    if (log == null) log = a;
                    else
                    {
                        Console.Error.WriteLine($"多余的位置参数: {a}");
                        return null;
                    }
                    break;
            }
        }

        if (log == null)
        {
            Console.Error.WriteLine("错误: 缺少日志文件路径");
            PrintUsage();
            return null;
        }
        return new Options(log, outPath, summary, encoding);
    }

    private static void PrintUsage()
    {
        Console.WriteLine("""
用法: secslog <log_path> [--out <html>] [--summary <txt>] [--encoding <enc>]
示例: secslog 西安/2026-07-10.log
      secslog 西安/2026-07-10.log --out custom.html --summary custom.txt
      secslog 西安/2026-07-10.log --encoding gbk
""");
    }

    /// <summary>生成纯文本摘要（同时用于控制台输出和写文件）</summary>
    public static string BuildSummary(LogRecords records)
    {
        var messages = records.Messages;
        var commands = records.Commands;
        var events = records.Events;
        var alarms = records.Alarms;

        var sb = new StringBuilder();
        void Line(string s = "") => sb.AppendLine(s);

        Line(new string('=', 70));
        Line($"消息总数: {messages.Count}");

        var typeGroups = messages
            .GroupBy(m => (m.Sf, m.Direction))
            .Select(g => (Sf: g.Key.Sf, Dir: g.Key.Direction, N: g.Count()))
            .OrderByDescending(x => x.N)
            .Take(10)
            .ToList();
        Line();
        Line("消息类型分布 (Top 10):");
        foreach (var (sf, dir, n) in typeGroups)
            Line($"  {sf,-8} {dir,-6}  {n,6}");

        Line();
        Line($"命令总数: {commands.Count}");
        var cmdByType = commands.GroupBy(c => c.Type)
            .Select(g => (Type: g.Key, N: g.Count()))
            .OrderByDescending(x => x.N)
            .ToList();
        foreach (var (t, n) in cmdByType)
        {
            int ok = commands.Count(c => c.Type == t && c.Status == "OK");
            int nonOk = commands.Count(c => c.Type == t
                       && c.Status != "OK" && c.Status != "NO_reply");
            int norep = commands.Count(c => c.Type == t && c.Status == "NO_reply");
            Line($"  {t,-10} 总数={n,-5} OK={ok,-5} 非OK={nonOk,-5} 无应答={norep}");
        }

        var rcGroups = commands.GroupBy(c => c.Status)
            .Select(g => (Rc: g.Key, N: g.Count()))
            .OrderByDescending(x => x.N)
            .ToList();
        if (rcGroups.Count > 0)
        {
            Line();
            Line("命令返回码分布:");
            foreach (var (rc, n) in rcGroups)
                Line($"  {rc,-12} {n,5}次");
        }

        int noEvtCount = commands.Count(c => !c.HasEvents);
        Line();
        Line($"无关联事件命令: {noEvtCount} 条 (无任何 S6F11 事件提及该命令的 COMMANDID)");
        var noEvtCmds = commands.Where(c => !c.HasEvents).Take(10).ToList();
        if (noEvtCmds.Count > 0)
        {
            Line("  示例 (最多 10 条):");
            foreach (var c in noEvtCmds)
            {
                var line = $"  {c.Time} [{c.Type}] {c.CmdId}";
                if (c.Carrier.Length > 0) line += $" 载具={c.Carrier}";
                if (c.Source.Length > 0 || c.Dest.Length > 0)
                    line += $" {c.Source}->{c.Dest}";
                line += $"  -> {c.Status}";
                Line(line);
            }
        }

        Line();
        Line($"事件上报 (S6F11) 总数: {events.Count}");
        var ceidGroups = events.GroupBy(e => e.Ceid)
            .Select(g => (Ceid: g.Key, N: g.Count()))
            .OrderByDescending(x => x.N)
            .Take(10)
            .ToList();
        foreach (var (cid, n) in ceidGroups)
            Line($"  CEID={cid,-6} {n,5}次  {Extractor.LabelCeid(cid)}");

        Line();
        Line($"告警 (S5F1) 总数: {alarms.Count}");
        var almGroups = alarms.GroupBy(a => (a.Alid, a.Altx))
            .Select(g => (Alid: g.Key.Alid, Altx: g.Key.Altx, N: g.Count()))
            .OrderByDescending(x => x.N)
            .Take(10)
            .ToList();
        foreach (var (aid, atxt, n) in almGroups)
            Line($"  ALID={aid,-8} {n,4}次  {atxt}");

        Line(new string('=', 70));
        return sb.ToString();
    }

    private sealed record Options(
        string LogPath, string? Out, string? Summary, string Encoding);
}