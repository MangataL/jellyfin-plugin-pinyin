using System.Collections.Concurrent;
using MediaBrowser.Controller.Library;
using MediaBrowser.Model.Tasks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.Pinyin;

public sealed class Watcher(ILibraryManager library, Sorter sorter, ILogger<Watcher> log) : BackgroundService
{
    private readonly ConcurrentDictionary<Guid, long> _pending = new();

    private void OnChange(object? sender, ItemChangeEventArgs e)
    {
        if (Plugin.Instance?.Configuration is { Enabled: true, Automatic: true } && Sorter.Supported(e.Item))
            _pending[e.Item.Id] = Environment.TickCount64;
    }

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        library.ItemAdded += OnChange;
        library.ItemUpdated += OnChange;
        try
        {
            using var timer = new PeriodicTimer(TimeSpan.FromSeconds(2));
            while (await timer.WaitForNextTickAsync(ct).ConfigureAwait(false))
            {
                foreach (var entry in _pending)
                {
                    if (Environment.TickCount64 - entry.Value < 5000 || !_pending.TryRemove(entry)) continue;
                    try { await sorter.Run(Operation.Automatic, null, ct, entry.Key).ConfigureAwait(false); }
                    catch (Exception ex) when (ex is not OperationCanceledException)
                    {
                        log.LogError(ex, "Could not apply pinyin to {Id}", entry.Key);
                    }
                }
            }
        }
        finally
        {
            library.ItemAdded -= OnChange;
            library.ItemUpdated -= OnChange;
        }
    }
}

public abstract class LibraryTask(Sorter sorter, Operation operation, string name, string description) : IScheduledTask
{
    public string Category => "Pinyin";
    public string Key => "Pinyin" + operation;
    public string Name => name;
    public string Description => description;
    public IEnumerable<TaskTriggerInfo> GetDefaultTriggers() => [];
    public Task ExecuteAsync(IProgress<double> progress, CancellationToken cancellationToken) =>
        sorter.Run(operation, progress, cancellationToken);
}

public sealed class FillTask(Sorter sorter) : LibraryTask(sorter, Operation.Fill, "补全拼音排序", "仅补全选中媒体库中空白的排序标题。");
public sealed class RebuildTask(Sorter sorter) : LibraryTask(sorter, Operation.Rebuild, "重新生成拼音排序", "按当前规则重新计算选中媒体库的排序标题，遵守已有标题保护设置。");
public sealed class RestoreTask(Sorter sorter) : LibraryTask(sorter, Operation.Restore, "恢复原排序标题并暂停插件", "仅恢复选中媒体库中由本插件修改且之后未被改动的值。完成后需手动重新启用插件。");
