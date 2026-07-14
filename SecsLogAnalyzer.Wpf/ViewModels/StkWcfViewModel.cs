using SecsLogAnalyzer.Core;

namespace SecsLogAnalyzer.Wpf.ViewModels;

public sealed class StkWcfViewModel : StkTabViewModelBase<StkWcfRecord>
{
    public StkWcfViewModel() : base("wcf", "WCF")
    {
        Columns.Add(new TabColumn("时间", "Time"));
        Columns.Add(new TabColumn("方向", "Direction"));
        Columns.Add(new TabColumn("对端", "Peer"));
        Columns.Add(new TabColumn("方法", "Method"));
        Columns.Add(new TabColumn("参数", "Parameters"));
        Columns.Add(new TabColumn("来源文件", "File"));
    }

    protected override List<StkWcfRecord> Parse(string dir) => StkWcfParser.Parse(dir);

    // WCF 大量是 GetAllState 轮询。按 Method 去重，保留每个方法首条出现。
    protected override string? DistinctKey(object item)
        => item is StkWcfRecord r ? r.Method : base.DistinctKey(item);

    protected override bool DistinctByDefault => true;
}