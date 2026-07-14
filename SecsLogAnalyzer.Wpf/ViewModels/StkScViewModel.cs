using SecsLogAnalyzer.Core;

namespace SecsLogAnalyzer.Wpf.ViewModels;

public sealed class StkScViewModel : StkTabViewModelBase<StkScRecord>
{
    public StkScViewModel() : base("sc", "SC")
    {
        Columns.Add(new TabColumn("时间", "Time"));
        Columns.Add(new TabColumn("消息", "Message"));
        Columns.Add(new TabColumn("来源文件", "File"));
    }

    protected override List<StkScRecord> Parse(string dir) => StkScParser.Parse(dir);
}