using SecsLogAnalyzer.Core;

namespace SecsLogAnalyzer.Wpf.ViewModels;

public sealed class StkPlcViewModel : StkTabViewModelBase<StkPlcRecord>
{
    public StkPlcViewModel() : base("plc", "PLC")
    {
        Columns.Add(new TabColumn("时间", "Time"));
        Columns.Add(new TabColumn("单元", "Unit"));
        Columns.Add(new TabColumn("IO 类型", "IoType"));
        Columns.Add(new TabColumn("IO 名", "IoName"));
        Columns.Add(new TabColumn("IO 值", "IoValue"));
        Columns.Add(new TabColumn("来源文件", "File"));
    }

    protected override List<StkPlcRecord> Parse(string dir) => StkPlcParser.Parse(dir);
}