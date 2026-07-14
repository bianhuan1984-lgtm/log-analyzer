using SecsLogAnalyzer.Core;

namespace SecsLogAnalyzer.Wpf.ViewModels;

public sealed class StkOperationViewModel : StkTabViewModelBase<StkOperationRecord>
{
    public StkOperationViewModel() : base("operation", "Operation")
    {
        Columns.Add(new TabColumn("时间", "Time"));
        Columns.Add(new TabColumn("功能", "FunctionName"));
        Columns.Add(new TabColumn("数据", "FunctionData"));
        Columns.Add(new TabColumn("UI", "UiName"));
        Columns.Add(new TabColumn("用户", "User"));
        Columns.Add(new TabColumn("客户端", "Client"));
        Columns.Add(new TabColumn("来源文件", "File"));
    }

    protected override List<StkOperationRecord> Parse(string dir) => StkOperationParser.Parse(dir);
}