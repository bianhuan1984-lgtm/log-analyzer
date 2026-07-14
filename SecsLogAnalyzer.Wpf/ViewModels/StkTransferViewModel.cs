using SecsLogAnalyzer.Core;

namespace SecsLogAnalyzer.Wpf.ViewModels;

public sealed class StkTransferViewModel : StkTabViewModelBase<StkTransferRecord>
{
    public StkTransferViewModel() : base("transfer", "Transfer")
    {
        Columns.Add(new TabColumn("时间", "Time"));
        Columns.Add(new TabColumn("类型", "Kind"));
        Columns.Add(new TabColumn("CmdID", "CmdId"));
        Columns.Add(new TabColumn("Carrier", "CarrierId"));
        Columns.Add(new TabColumn("搬送类型", "TransferType"));
        Columns.Add(new TabColumn("源位置", "SrcLoc"));
        Columns.Add(new TabColumn("目的位置", "DestLoc"));
        Columns.Add(new TabColumn("CmdState", "CmdState"));
        Columns.Add(new TabColumn("DelayReason", "DelayReason"));
        Columns.Add(new TabColumn("CraneID", "CraneId"));
        Columns.Add(new TabColumn("First/Second", "FirstSecond"));
        Columns.Add(new TabColumn("优先级", "CmdPriority"));
        Columns.Add(new TabColumn("命令源", "CmdSrc"));
        Columns.Add(new TabColumn("Comment", "Comment"));
        Columns.Add(new TabColumn("创建时间", "CmdCreateTime"));
        Columns.Add(new TabColumn("来源文件", "File"));
    }

    protected override List<StkTransferRecord> Parse(string dir) => StkTransferParser.Parse(dir);
}