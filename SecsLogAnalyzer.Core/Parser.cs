using System.Text;
using System.Text.RegularExpressions;

namespace SecsLogAnalyzer.Core;

/// <summary>SECS-II 日志解析器。把每条消息解析成 Message（头 + 数据树）。</summary>
public static class LogParser
{
    // HH:MM:SS.mmm SxFy [E->H, sysid]
    private static readonly Regex HeaderRe = new(
        @"^(\d{2}:\d{2}:\d{2}\.\d{3})\s+S(\d+)F(\d+)\s+\[([EH])->([EH]),\s+(\d+)\]",
        RegexOptions.Compiled);

    // 闭合列表行:  `   >`
    private static readonly Regex CloseRe = new(@"^(\s*)>\s*$", RegexOptions.Compiled);

    // 开放列表行:  `   <L[3] `
    private static readonly Regex OpenRe = new(@"^(\s*)<([A-Z0-9]+)\[(\d+)\]\s*$", RegexOptions.Compiled);

    // 叶子项:       `   <A[8] CFE00937 >`
    private static readonly Regex LeafRe = new(
        @"^(\s*)<([A-Z0-9]+)\[(\d+)\]\s*(.*?)\s*>\s*$", RegexOptions.Compiled);

    /// <summary>解析日志文件，返回所有消息。</summary>
    public static List<Message> Parse(string path, string encodingName = "utf-8")
    {
        Encoding encoding;
        try { encoding = Encoding.GetEncoding(encodingName); }
        catch { encoding = Encoding.UTF8; }

        var messages = new List<Message>();
        Message? current = null;
        var stack = new Stack<Item>();

        using var reader = new StreamReader(path, encoding);
        string? line;
        while ((line = reader.ReadLine()) != null)
        {
            if (string.IsNullOrWhiteSpace(line)) continue;

            var headerMatch = HeaderRe.Match(line);
            if (headerMatch.Success)
            {
                if (current != null) messages.Add(current);
                current = new Message
                {
                    Timestamp = headerMatch.Groups[1].Value,
                    Stream = int.Parse(headerMatch.Groups[2].Value),
                    Function = int.Parse(headerMatch.Groups[3].Value),
                    Direction = $"{headerMatch.Groups[4].Value}->{headerMatch.Groups[5].Value}",
                    SysId = int.Parse(headerMatch.Groups[6].Value),
                };
                stack.Clear();
                current.RawLines.Add(line);
                continue;
            }

            if (current == null) continue;
            current.RawLines.Add(line);

            if (CloseRe.Match(line).Success)
            {
                if (stack.Count > 0) stack.Pop();
                continue;
            }

            var openMatch = OpenRe.Match(line);
            if (openMatch.Success)
            {
                var item = new Item
                {
                    Type = openMatch.Groups[2].Value,
                    Count = int.Parse(openMatch.Groups[3].Value),
                };
                if (stack.Count > 0) stack.Peek().Children.Add(item);
                else if (current.Root == null) current.Root = item;
                stack.Push(item);
                continue;
            }

            var leafMatch = LeafRe.Match(line);
            if (leafMatch.Success)
            {
                var item = new Item
                {
                    Type = leafMatch.Groups[2].Value,
                    Count = int.Parse(leafMatch.Groups[3].Value),
                    Value = leafMatch.Groups[4].Value,
                };
                if (stack.Count > 0) stack.Peek().Children.Add(item);
                else if (current.Root == null) current.Root = item;
                continue;
            }
            // 其它无法识别的行，忽略
        }

        if (current != null) messages.Add(current);
        return messages;
    }
}