using SecsLogAnalyzer.Core;

namespace SecsLogAnalyzer.Wpf.ViewModels;

public sealed class StkExceptionViewModel : StkTabViewModelBase<StkExceptionRecord>
{
    public StkExceptionViewModel() : base("exception", "Exception")
    {
        Columns.Add(new TabColumn("时间", "Time"));
        Columns.Add(new TabColumn("消息", "Message"));
        Columns.Add(new TabColumn("来源文件", "File"));
    }

    protected override List<StkExceptionRecord> Parse(string dir) => StkExceptionParser.Parse(dir);

    // Exception 日志大量重复（h2sWaterLevelAlarm），按 Message 去重。
    protected override string? DistinctKey(object item)
        => item is StkExceptionRecord r ? r.Message : base.DistinctKey(item);

    protected override bool DistinctByDefault => true;
}