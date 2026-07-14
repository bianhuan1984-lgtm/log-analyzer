using SecsLogAnalyzer.Core;

namespace SecsLogAnalyzer.Wpf.ViewModels;

public sealed class StkPioViewModel : StkTabViewModelBase<StkPioRecord>
{
    public StkPioViewModel() : base("pio", "PIO")
    {
        Columns.Add(new TabColumn("时间", "Time"));
        Columns.Add(new TabColumn("Port", "PortName"));
        Columns.Add(new TabColumn("方向", "Direction"));
        Columns.Add(new TabColumn("连接模块", "ConnectModule"));
        Columns.Add(new TabColumn("IO 名", "IoName"));
        Columns.Add(new TabColumn("IO 值", "IoValue"));
        Columns.Add(new TabColumn("来源文件", "File"));
    }

    protected override List<StkPioRecord> Parse(string dir) => StkPioParser.Parse(dir);
}