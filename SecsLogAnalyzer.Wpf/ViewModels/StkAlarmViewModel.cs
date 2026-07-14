using SecsLogAnalyzer.Core;

namespace SecsLogAnalyzer.Wpf.ViewModels;

public sealed class StkAlarmViewModel : StkTabViewModelBase<StkAlarmRecord>
{
    public StkAlarmViewModel() : base("alarm", "Alarm")
    {
        Columns.Add(new TabColumn("时间", "Time"));
        Columns.Add(new TabColumn("告警码", "AlarmCode"));
        Columns.Add(new TabColumn("单元", "AlarmUnit"));
        Columns.Add(new TabColumn("开始时间", "AlarmStartTime"));
        Columns.Add(new TabColumn("描述", "Comment"));
        Columns.Add(new TabColumn("来源文件", "File"));
    }

    protected override List<StkAlarmRecord> Parse(string dir) => StkAlarmParser.Parse(dir);
}