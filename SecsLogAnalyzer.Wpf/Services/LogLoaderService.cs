using System.Collections;
using System.Collections.ObjectModel;
using System.IO;
using SecsLogAnalyzer.Core;

namespace SecsLogAnalyzer.Wpf.Services;

/// <summary>后台加载服务：在 Task 上解析日志文件，结果回填到 UI 线程的集合。</summary>
public static class LogLoaderService
{
    /// <summary>异步加载一类日志，结果直接填充到目标 ObservableCollection。</summary>
    public static async Task LoadAsync<T>(
        string dir,
        Func<string, IEnumerable<T>> parser,
        ObservableCollection<T> target,
        IProgress<LoadProgress>? progress = null,
        CancellationToken ct = default)
    {
        if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir))
        {
            target.Clear();
            return;
        }

        progress?.Report(new LoadProgress("", 0, 0, 0, null));

        var result = await Task.Run(() =>
        {
            try
            {
                var list = new List<T>();
                foreach (var item in parser(dir))
                {
                    ct.ThrowIfCancellationRequested();
                    list.Add(item);
                }
                return list;
            }
            catch (OperationCanceledException)
            {
                return new List<T>();
            }
        }, ct).ConfigureAwait(true);

        if (ct.IsCancellationRequested)
        {
            target.Clear();
            return;
        }

        target.Clear();
        foreach (var item in result)
        {
            if (ct.IsCancellationRequested)
            {
                target.Clear();
                return;
            }
            target.Add(item);
        }

        progress?.Report(new LoadProgress("", 1, 1, target.Count, null));
    }
}