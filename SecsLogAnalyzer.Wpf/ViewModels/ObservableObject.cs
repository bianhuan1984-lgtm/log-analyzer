using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace SecsLogAnalyzer.Wpf.ViewModels;

/// <summary>INotifyPropertyChanged 实现基类。手写、零依赖。</summary>
public abstract class ObservableObject : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>设置字段并触发属性变更通知。返回是否发生了变更。</summary>
    protected bool SetProperty<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        OnPropertyChanged(name);
        return true;
    }

    protected void OnPropertyChanged([CallerMemberName] string? name = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}