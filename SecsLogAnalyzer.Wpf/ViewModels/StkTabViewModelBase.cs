using System.Reflection;
using SecsLogAnalyzer.Core;

namespace SecsLogAnalyzer.Wpf.ViewModels;

/// <summary>STK 9 类日志 Tab VM 公共基类：通过反射按字段名实现 MatchesFilter。</summary>
public abstract class StkTabViewModelBase<TRecord> : LogTabViewModelBase
{
    protected StkTabViewModelBase(string tabKey, string displayName)
        : base(tabKey, displayName)
    {
    }

    /// <summary>子类指定该 Tab 的解析器入口（如 StkAlarmParser.Parse）。</summary>
    protected abstract List<TRecord> Parse(string dir);

    protected sealed override IEnumerable<object> ParseDirectory(string dir)
        => Parse(dir).Cast<object>();

    /// <summary>按所有属性做反射匹配（不区分大小写、子串匹配）。</summary>
    protected sealed override bool MatchesFilter(object item, string text)
    {
        if (item == null) return false;
        var t = item.GetType();
        foreach (var p in t.GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            var v = p.GetValue(item)?.ToString();
            if (v != null && v.Contains(text, StringComparison.OrdinalIgnoreCase)) return true;
        }
        return false;
    }
}