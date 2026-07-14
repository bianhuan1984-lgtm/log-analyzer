using SecsLogAnalyzer.Core;

namespace SecsLogAnalyzer.Wpf.ViewModels;

public sealed class StkEventViewModel : StkTabViewModelBase<StkEventRecord>
{
    public StkEventViewModel() : base("event", "Event")
    {
        Columns.Add(new TabColumn("时间", "Time"));
        Columns.Add(new TabColumn("Carrier", "CarrierId"));
        Columns.Add(new TabColumn("单元", "Unit"));
        Columns.Add(new TabColumn("Event Name", "EventName"));
        Columns.Add(new TabColumn("Event ID", "EventId"));
        Columns.Add(new TabColumn("关键信息", "KeyInfo"));
        Columns.Add(new TabColumn("Event Text", "EventText"));
        Columns.Add(new TabColumn("来源文件", "File"));
    }

    protected override List<StkEventRecord> Parse(string dir) => StkEventParser.Parse(dir);
}