namespace SecsLogAnalyzer.Core;

/// <summary>EQP 事件 CEID 枚举（与设备端 event_def.cs 一致）。</summary>
public enum EqpEvent : uint
{
    // *** Predefined Event ***
    EquipmentOFFLINE = 1,
    ControlStateLOCAL = 2,
    ControlStateREMOTE = 3,

    // SC Event
    SCAutoCompleted = 53,
    SCAutoInitiated = 54,
    SCPauseCompleted = 55,
    SCPaused = 56,
    SCPausedInitiated = 57,

    // Transfer Event
    TransferAbortCompleted = 101,
    TransferAbortFailed = 102,
    TransferAbortInitiated = 103,
    TransferCancelCompleted = 104,
    TransferCancelFailed = 105,
    TransferCancelInitiated = 106,
    TransferCompleted = 107,
    TransferInitiated = 108,

    // Carrier Event
    CarrierInstallCompleted = 151,
    CarrierRemoveCompleted = 152,
    CarrierRemoved = 153,
    CarrierResumed = 154,
    CarrierStored = 155,
    CarrierStoredAlt = 156,
    CarrierTransferring = 157,
    CarrierWaitIn = 158,
    CarrierWaitOut = 159,
    ZoneCapacityChange = 160,
    ShelfStateChange = 700,

    // Crane Event
    CraneActive = 201,
    CraneIdle = 202,
    CraneAcquireCompleted = 3120,

    // Port Event
    PortInService = 301,
    PortOutOfService = 302,

    CarrierIDRead = 251,
    CarrierLocateCompleted = 252,

    RenameCompleted = 270,

    InquiryCarrierInfo = 351,
    OperatorInitiatedAction = 3260,
    CarrierRemained = 3280,

    // UnitAlarm Event
    UnitAlarmCleared = 2390000,
    UnitAlarmSet = 1390000,

    StockerAvailChanged = 502,
}