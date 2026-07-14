using Microsoft.Win32;
using System.IO;
using SecsLogAnalyzer.Core;

namespace SecsLogAnalyzer.Wpf.ViewModels;

/// <summary>主 VM：持有 12 个 Tab VM、全局加载、目录管理。</summary>
public sealed class MainViewModel : ObservableObject
{
    public MainViewModel()
    {
        Secs = new SecsLogViewModel();
        Transfer = new StkTransferViewModel();
        Event = new StkEventViewModel();
        Alarm = new StkAlarmViewModel();
        Exception = new StkExceptionViewModel();
        Operation = new StkOperationViewModel();
        Pio = new StkPioViewModel();
        Plc = new StkPlcViewModel();
        Sc = new StkScViewModel();
        Wcf = new StkWcfViewModel();

        StkTabs = new List<LogTabViewModelBase>
        {
            Transfer, Event, Alarm, Exception, Operation, Pio, Plc, Sc, Wcf,
        };

        Timeline = new TimelineViewModel(Secs, Transfer, Event, Wcf, Operation, Alarm, Exception);
        Overview = new OverviewViewModel(StkTabs, Secs);

        Tabs = new List<TabVm>
        {
            new("SECS 通信", Secs),
            new("Transfer", Transfer),
            new("Event", Event),
            new("Alarm", Alarm),
            new("Exception", Exception),
            new("Operation", Operation),
            new("PIO", Pio),
            new("PLC", Plc),
            new("SC", Sc),
            new("WCF", Wcf),
            new("时间线", Timeline),
            new("概览", Overview),
        };

        OpenStkDirCommand = new RelayCommand(_ => OpenStkDir());
        OpenSecsFileCommand = new RelayCommand(_ => OpenSecsFile());
        LoadAllStkCommand = new RelayCommand(_ => _ = LoadAllStkAsync(), _ => !string.IsNullOrEmpty(StkRoot));
        LocationCodeResolver.LoadDefaultJson(Path.Combine(AppContext.BaseDirectory, "Resources", "locations.json"));
    }

    public SecsLogViewModel Secs { get; }
    public StkTransferViewModel Transfer { get; }
    public StkEventViewModel Event { get; }
    public StkAlarmViewModel Alarm { get; }
    public StkExceptionViewModel Exception { get; }
    public StkOperationViewModel Operation { get; }
    public StkPioViewModel Pio { get; }
    public StkPlcViewModel Plc { get; }
    public StkScViewModel Sc { get; }
    public StkWcfViewModel Wcf { get; }
    public TimelineViewModel Timeline { get; }
    public OverviewViewModel Overview { get; }
    public IReadOnlyList<LogTabViewModelBase> StkTabs { get; }

    public List<TabVm> Tabs { get; }

    private string? _stkRoot;
    public string? StkRoot
    {
        get => _stkRoot;
        set
        {
            if (SetProperty(ref _stkRoot, value))
            {
                OnPropertyChanged(nameof(StatusText));
                LoadAllStkCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public string StatusText
    {
        get
        {
            if (string.IsNullOrEmpty(StkRoot) && string.IsNullOrEmpty(Secs.LogFile))
                return "未选择日志";
            return $"STK 根目录：{StkRoot ?? "未选择"}  ·  SECS 日志：{Secs.LogFile ?? "未选择"}";
        }
    }

    public RelayCommand OpenStkDirCommand { get; }
    public RelayCommand OpenSecsFileCommand { get; }
    public RelayCommand LoadAllStkCommand { get; }

    private void OpenStkDir()
    {
        using var dlg = new System.Windows.Forms.FolderBrowserDialog
        {
            Description = "选择 STK 子目录（如 2026-07-10，其下应包含 Alarm/Event/.../WCF 子目录）",
            ShowNewFolderButton = false,
            UseDescriptionForTitle = true,
        };
        if (dlg.ShowDialog() != System.Windows.Forms.DialogResult.OK) return;
        StkRoot = dlg.SelectedPath;
        foreach (var tab in StkTabs)
            tab.LogDirectory = Path.Combine(dlg.SelectedPath, tab.DisplayName);
        var dir = new DirectoryInfo(dlg.SelectedPath);
        var stem = dir.Name;
        var secsFile = Path.Combine(dir.Parent!.FullName, stem + ".log");
        if (File.Exists(secsFile)) Secs.LogFile = secsFile;
        OnPropertyChanged(nameof(StatusText));
    }

    private void OpenSecsFile()
    {
        var dlg = new OpenFileDialog
        {
            Title = "选择 SECS 通信日志文件",
            Filter = "SECS 日志 (*.log)|*.log|所有文件|*.*",
        };
        if (dlg.ShowDialog() != true) return;
        Secs.LogFile = dlg.FileName;
        // 自动推断 STK 根目录：与 .log 同名（去掉 .log）的子目录
        var dir = Path.GetDirectoryName(dlg.FileName)!;
        var stem = Path.GetFileNameWithoutExtension(dlg.FileName);
        var stkDir = Path.Combine(dir, stem);
        if (Directory.Exists(stkDir))
        {
            StkRoot = stkDir;
            foreach (var tab in StkTabs)
                tab.LogDirectory = Path.Combine(stkDir, tab.DisplayName);
        }
        OnPropertyChanged(nameof(StatusText));
    }

    public async Task LoadAllStkAsync()
    {
        if (string.IsNullOrEmpty(StkRoot)) return;
        foreach (var tab in StkTabs)
        {
            await tab.LoadAsync().ConfigureAwait(true);
        }
        Overview.Refresh();
    }

    public sealed record TabVm(string Header, object Vm);
}