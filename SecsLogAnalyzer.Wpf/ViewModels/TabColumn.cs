namespace SecsLogAnalyzer.Wpf.ViewModels;

/// <summary>Tab 列定义：表头 + 绑定字段路径。用于在通用视图里程序化构建 DataGrid 列。</summary>
public sealed record TabColumn(string Header, string Path, string? Format = null);