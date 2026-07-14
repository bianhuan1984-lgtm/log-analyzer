using System.Text.Json;

namespace SecsLogAnalyzer.Core;

/// <summary>
/// 把 STK 位置码翻译成可读名称。
/// 编码规则（基于用户提供的 3 例 + 前缀规则推断，可用 locations.json 覆盖）：
///   30xxxx     → OutPort 段（30101=OP, 3010101=OP Board, 3010202=LP）
///   40xxxx     → InPort 段（4010201=InPort1 Board）
///   20xxxx     → Shelf 货架
///   10xxxx     → OHT/MR 段
/// </summary>
public sealed class LocationCodeResolver
{
    /// <summary>全局默认实例（MainViewModel 启动时通过 LoadDefaultJson 覆盖默认表）。</summary>
    public static LocationCodeResolver Default { get; } = new();

    /// <summary>精确匹配表（原始码 → 可读名）。优先于前缀规则。</summary>
    private readonly Dictionary<string, string> _exact = new(StringComparer.Ordinal)
    {
        // 用户提供的 3 例
        ["30101"] = "OP",
        ["3010101"] = "OP Board",
        ["3010202"] = "LP",
        // 其它常见码（推断，可被 locations.json 覆盖）
        ["30102"] = "OutPort2",
        ["4010201"] = "InPort1 Board",
    };

    /// <summary>前缀规则（按长度降序匹配，先试 6 位前缀，再 5 位，再 2 位）</summary>
    private static readonly (string Prefix, string Name)[] PrefixRules =
    {
        ("30", "OutPort"),
        ("40", "InPort"),
        ("20", "Shelf"),
        ("10", "OHT/MR"),
    };

    /// <summary>从 JSON 文件加载用户自定义映射，覆盖默认表。返回新实例。</summary>
    public static LocationCodeResolver LoadFromJson(string? jsonPath)
    {
        var resolver = new LocationCodeResolver();
        LoadInto(resolver, jsonPath);
        return resolver;
    }

    /// <summary>把 JSON 里的覆盖项合并到全局 Default 实例。</summary>
    public static void LoadDefaultJson(string? jsonPath) => LoadInto(Default, jsonPath);

    private static void LoadInto(LocationCodeResolver r, string? jsonPath)
    {
        if (string.IsNullOrEmpty(jsonPath) || !File.Exists(jsonPath)) return;
        try
        {
            var json = File.ReadAllText(jsonPath);
            var map = JsonSerializer.Deserialize<Dictionary<string, string>>(json);
            if (map != null)
            {
                foreach (var (k, v) in map)
                    r._exact[k] = v;
            }
        }
        catch { /* 配置加载失败时回退到默认表 */ }
    }

    /// <summary>把位置码翻译成可读名。返回 "OP (30101)" 这种"可读名 (原始码)"格式。</summary>
    public string Resolve(string code)
    {
        if (string.IsNullOrEmpty(code)) return "";
        if (_exact.TryGetValue(code, out var exactName)) return $"{exactName} ({code})";

        foreach (var (prefix, prefixName) in PrefixRules)
        {
            if (code.StartsWith(prefix, StringComparison.Ordinal))
                return $"{prefixName} ({code})";
        }
        return code;  // 完全未知，原样返回
    }

    /// <summary>只返回可读名（不含原始码）</summary>
    public string NameOnly(string code)
    {
        if (string.IsNullOrEmpty(code)) return "";
        if (_exact.TryGetValue(code, out var exactName)) return exactName;
        foreach (var (prefix, prefixName) in PrefixRules)
        {
            if (code.StartsWith(prefix, StringComparison.Ordinal))
                return prefixName;
        }
        return code;
    }
}