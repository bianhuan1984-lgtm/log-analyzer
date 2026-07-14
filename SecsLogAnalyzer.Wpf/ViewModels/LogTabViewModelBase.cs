using System.Collections;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows.Data;
using SecsLogAnalyzer.Core;
using SecsLogAnalyzer.Wpf.Services;

namespace SecsLogAnalyzer.Wpf.ViewModels;

/// <summary>各 Tab VM 公共基类：管理日志目录、加载状态、进度、记录集合、筛选、列定义。</summary>
public abstract class LogTabViewModelBase : ObservableObject
{
    protected LogTabViewModelBase(string tabKey, string displayName)
    {
        TabKey = tabKey;
        DisplayName = displayName;
        Records = new ObservableCollection<object>();
        View = CollectionViewSource.GetDefaultView(Records);
        View.Filter = OnFilter;
        Columns = new List<TabColumn>();
        LoadCommand = new RelayCommand(_ => _ = LoadAsync(), _ => !IsLoading && !string.IsNullOrEmpty(LogDirectory));
        ClearFilterCommand = new RelayCommand(_ => { FilterText = string.Empty; }, _ => !string.IsNullOrEmpty(FilterText));
        DistinctOnly = DistinctByDefault;
    }

    public string TabKey { get; }
    public string DisplayName { get; }

    /// <summary>子类可覆盖：该 Tab 是否默认开启去重（如 WCF/Exception）。</summary>
    protected virtual bool DistinctByDefault => false;

    /// <summary>子类填好的列定义（在构造时一次性填好）。</summary>
    public List<TabColumn> Columns { get; }

    /// <summary>是否向前端 UI 暴露"去重"复选框。</summary>
    public virtual bool SupportsDistinct => true;

    private string? _logDirectory;
    public string? LogDirectory
    {
        get => _logDirectory;
        set
        {
            if (SetProperty(ref _logDirectory, value))
            {
                LoadCommand.RaiseCanExecuteChanged();
                OnPropertyChanged(nameof(StatusText));
            }
        }
    }

    private bool _isLoading;
    public bool IsLoading
    {
        get => _isLoading;
        private set
        {
            if (SetProperty(ref _isLoading, value))
            {
                LoadCommand.RaiseCanExecuteChanged();
                OnPropertyChanged(nameof(StatusText));
            }
        }
    }

    private LoadProgress _progress = new("", 0, 0, 0, null);
    public LoadProgress Progress
    {
        get => _progress;
        private set
        {
            if (SetProperty(ref _progress, value)) OnPropertyChanged(nameof(StatusText));
        }
    }

    public string StatusText
    {
        get
        {
            if (IsLoading) return $"加载中… 文件 {Progress.FilesDone}/{Progress.TotalFiles}，{Progress.LinesRead} 行";
            if (Records.Count == 0) return string.IsNullOrEmpty(LogDirectory) ? "未选择目录" : "未加载";
            return DistinctOnly ? $"{View.Cast<object>().Count()} / {Records.Count} 条（去重）" : $"{Records.Count} 条";
        }
    }

    private string _filterText = string.Empty;
    public string FilterText
    {
        get => _filterText;
        set
        {
            if (SetProperty(ref _filterText, value))
            {
                ClearFilterCommand.RaiseCanExecuteChanged();
                View.Refresh();
                OnPropertyChanged(nameof(StatusText));
            }
        }
    }

    private bool _distinctOnly;
    public bool DistinctOnly
    {
        get => _distinctOnly;
        set
        {
            if (SetProperty(ref _distinctOnly, value))
            {
                InvalidateDistinctSet();
                View.Refresh();
                OnPropertyChanged(nameof(StatusText));
            }
        }
    }

    private object? _selectedItem;
    public object? SelectedItem
    {
        get => _selectedItem;
        set => SetProperty(ref _selectedItem, value);
    }

    public ObservableCollection<object> Records { get; }
    public ICollectionView View { get; }

    public RelayCommand LoadCommand { get; }
    public RelayCommand ClearFilterCommand { get; }

    private CancellationTokenSource? _cts;
    private HashSet<object>? _distinctSet;
    private bool _distinctDirty = true;

    public async Task LoadAsync()
    {
        if (string.IsNullOrEmpty(LogDirectory)) return;
        _cts?.Cancel();
        _cts = new CancellationTokenSource();
        var ct = _cts.Token;

        IsLoading = true;
        Progress = new LoadProgress(TabKey, 0, 0, 0, null);
        try
        {
            var progress = new Progress<LoadProgress>(p => Progress = p);
            await LogLoaderService.LoadAsync<object>(
                LogDirectory!,
                ParseDirectory,
                Records,
                progress,
                ct).ConfigureAwait(true);
            _distinctDirty = true;
            View.Refresh();
        }
        finally
        {
            IsLoading = false;
            OnPropertyChanged(nameof(StatusText));
        }
    }

    /// <summary>子类实现：给定目录，解析出该 Tab 的记录列表。</summary>
    protected abstract IEnumerable<object> ParseDirectory(string dir);

    /// <summary>子类实现：决定 FilterText 如何匹配一条记录。空字符串应返回 true。</summary>
    protected abstract bool MatchesFilter(object item, string text);

    /// <summary>子类实现：去重键。null 表示该行不参与去重过滤。</summary>
    protected virtual string? DistinctKey(object item) => item?.ToString();

    private void InvalidateDistinctSet()
    {
        _distinctSet = null;
        _distinctDirty = true;
    }

    private HashSet<object> GetDistinctSet()
    {
        if (!_distinctDirty && _distinctSet != null) return _distinctSet;
        var set = new HashSet<object>();
        var seenKeys = new HashSet<string>();
        foreach (var item in Records)
        {
            var key = DistinctKey(item);
            if (key == null) { set.Add(item); continue; }
            if (seenKeys.Add(key)) set.Add(item);
        }
        _distinctSet = set;
        _distinctDirty = false;
        return set;
    }

    private bool OnFilter(object item)
    {
        if (DistinctOnly)
        {
            var set = GetDistinctSet();
            if (!set.Contains(item)) return false;
        }
        var text = FilterText ?? string.Empty;
        if (!string.IsNullOrEmpty(text) && !MatchesFilter(item, text)) return false;
        return true;
    }

    /// <summary>辅助：在记录对象里按属性名反射查值。供 MatchesFilter 默认实现用。</summary>
    protected static string? FieldValue(object item, string propertyName)
    {
        if (item == null) return null;
        var t = item.GetType();
        var p = t.GetProperty(propertyName);
        return p?.GetValue(item)?.ToString();
    }
}