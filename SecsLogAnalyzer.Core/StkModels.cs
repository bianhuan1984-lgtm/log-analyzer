using System.Text.RegularExpressions;

namespace SecsLogAnalyzer.Core;

// ============ STK 9 类日志记录 ============
// 注意：WPF DataGrid 绑定只认属性、不认字段。所有公共字段都用 { get; set; } 属性形式。

/// <summary>Alarm 日志记录</summary>
public sealed class StkAlarmRecord
{
    public string Time { get; set; } = "";           // 日志行时间戳 (yyyy-MM-dd HH:mm:ss,fff)
    public string AlarmStartTime { get; set; } = ""; // 告警开始时间
    public string AlarmUnit { get; set; } = "";      // 告警单元 (STKC 等)
    public string AlarmCode { get; set; } = "";      // 告警码 (9005 等)
    public string Comment { get; set; } = "";        // 告警描述
    public string File { get; set; } = "";          // 来源文件名
    public string Raw { get; set; } = "";           // 原始行
}

/// <summary>Event 日志记录（最丰富：Port/Board 状态变化、Carrier 移动）</summary>
public sealed class StkEventRecord
{
    public string Time { get; set; } = "";
    public string CommandId { get; set; } = "";     // [CommandID]: 字段（多为空）
    public string Unit { get; set; } = "";           // 端口名/Carrier ID/位置码/Crane
    public string EventId { get; set; } = "";        // Event ID
    public string EventName { get; set; } = "";     // Event Name
    public string EventText { get; set; } = "";     // Event Text (含子键值)
    public string CarrierId { get; set; } = "";      // 从 Unit/EventText 提取的 CarrierID（CFE01046 等）
    public string KeyInfo { get; set; } = "";       // 摘要：Port New State: WaitBoardPick 等
    public string File { get; set; } = "";
    public string Raw { get; set; } = "";
}

/// <summary>Exception 日志记录（单行文本）</summary>
public sealed class StkExceptionRecord
{
    public string Time { get; set; } = "";
    public string Message { get; set; } = "";
    public string File { get; set; } = "";
    public string Raw { get; set; } = "";
}

/// <summary>Operation 日志记录（用户 GUI 操作）</summary>
public sealed class StkOperationRecord
{
    public string Time { get; set; } = "";
    public string Client { get; set; } = "";
    public string User { get; set; } = "";
    public string UiName { get; set; } = "";
    public string FunctionName { get; set; } = "";   // Transfer/Pause/Resume 等
    public string FunctionData { get; set; } = "";
    public string File { get; set; } = "";
    public string Raw { get; set; } = "";
}

/// <summary>PIO 日志记录（Port IO 信号）</summary>
public sealed class StkPioRecord
{
    public string Time { get; set; } = "";
    public string PortName { get; set; } = "";
    public string Direction { get; set; } = "";
    public string ConnectModule { get; set; } = "";
    public string IoName { get; set; } = "";
    public string IoValue { get; set; } = "";        // 0/1
    public string File { get; set; } = "";
    public string Raw { get; set; } = "";
}

/// <summary>PLC 日志记录（PLC 写入）</summary>
public sealed class StkPlcRecord
{
    public string Time { get; set; } = "";
    public string Unit { get; set; } = "";           // FinsEthernet1 等
    public string IoType { get; set; } = "";        // WriteSuccess / WriteFailed:reason
    public string IoName { get; set; } = "";         // h2sIOPortSetMR1.ServoOn 等
    public string IoValue { get; set; } = "";
    public string File { get; set; } = "";
    public string Raw { get; set; } = "";
}

/// <summary>SC 日志记录（STK 内部处理）</summary>
public sealed class StkScRecord
{
    public string Time { get; set; } = "";
    public string Message { get; set; } = "";       // SCMode.Normal:添加任务 等
    public string File { get; set; } = "";
    public string Raw { get; set; } = "";
}

/// <summary>Transfer 日志记录（STK 实际搬送指令生命周期）</summary>
public sealed class StkTransferRecord
{
    public string Time { get; set; } = "";
    public string Kind { get; set; } = "";          // Create / Start / End
    public string CmdCreateTime { get; set; } = ""; // Create 子类型字段
    public string CmdId { get; set; } = "";
    public string CarrierId { get; set; } = "";
    public string CmdSrc { get; set; } = "";
    public string CmdType { get; set; } = "";       // TRANSFER
    public string TransferType { get; set; } = "";  // Shelf2OutPort / InPort2Shelf 等
    public string CmdPriority { get; set; } = "";
    public string SrcLoc { get; set; } = "";         // 原始位置码
    public string DestLoc { get; set; } = "";
    public string CalPriority { get; set; } = "";
    public string CraneId { get; set; } = "";       // Start 子类型字段
    public string FirstSecond { get; set; } = "";   // Start/End 子类型字段
    public string CmdState { get; set; } = "";      // End 子类型字段 (Success/Failed)
    public string DelayReason { get; set; } = "";    // End 子类型字段
    public string Comment { get; set; } = "";
    public string File { get; set; } = "";
    public string Raw { get; set; } = "";
}

/// <summary>WCF 日志记录（前后台交互）</summary>
public sealed class StkWcfRecord
{
    public string Time { get; set; } = "";
    public string Direction { get; set; } = "";     // Receive From / Send To
    public string Peer { get; set; } = "";          // 127.0.0.1 等
    public string Method { get; set; } = "";        // GetAllState / Transfer / Pause / Resume 等（仅方法名）
    public string Parameters { get; set; } = "";    // 方法参数原样（CARRIERID: ..., SOURCE: ..., ...）
    public string File { get; set; } = "";
    public string Raw { get; set; } = "";
}

// ============ 跨日志时间线条目 ============

/// <summary>跨日志时间线统一条目（按 CmdID/CarrierID 联动查询的结果）</summary>
public sealed class TimelineEntry
{
    public string Time { get; set; } = "";          // 显示用，统一为 yyyy-MM-dd HH:mm:ss.fff
    public DateTime TimeDt { get; set; }           // 排序键（解析后的 DateTime）
    public string Source { get; set; } = "";        // SECS / Transfer / Event / WCF / Operation / Alarm / Exception
    public string EventType { get; set; } = "";    // 各来源的子类型（S2F49 / Crane Transfer Start / PortStateChange 等）
    public string Detail { get; set; } = "";       // 摘要：可读描述
    public string Raw { get; set; } = "";           // 原始报文
}

/// <summary>解析进度报告（LogLoaderService 通过 IProgress<LoadProgress> 报告）</summary>
public sealed record LoadProgress(string TabKey, int FilesDone, int TotalFiles, int LinesRead, string? CurrentFile);