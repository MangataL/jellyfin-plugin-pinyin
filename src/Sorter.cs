using System.Text.Json;
using Jellyfin.Data.Enums;
using Jellyfin.Database.Implementations.Enums;
using MediaBrowser.Common.Configuration;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.Movies;
using MediaBrowser.Controller.Entities.TV;
using MediaBrowser.Controller.Library;
using MediaBrowser.Model.Entities;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.Pinyin;

public sealed class Sorter(ILibraryManager library, IApplicationPaths paths, ILogger<Sorter> log)
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly string _history = Path.Combine(paths.DataPath, "pinyin-history");

    public static bool Supported(BaseItem item) =>
        item is Movie or Series && !item.IsVirtualItem && item.ExtraType == null;

    public async Task Run(Operation op, IProgress<double>? progress, CancellationToken ct, Guid? single = null)
    {
        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            var plugin = Plugin.Instance;
            var config = plugin.Configuration;
            if (config.Libraries.Length == 0 || (op != Operation.Restore && !config.Enabled) ||
                (op == Operation.Automatic && !config.Automatic)) return;

            if (op == Operation.Restore && config.Enabled)
            {
                // Do not allow queued library events to undo the rollback.
                config.Enabled = false;
                plugin.SaveConfiguration();
            }

            var converter = config.CreateConverter();
            IReadOnlyList<Guid> ids = single.HasValue ? [single.Value] :
                library.GetItemIds(new InternalItemsQuery
                {
                    IncludeItemTypes = [BaseItemKind.Movie, BaseItemKind.Series],
                    Recursive = true,
                    IsVirtualItem = false
                });
            int matched = 0, changed = 0, failed = 0;
            for (var i = 0; i < ids.Count; i++)
            {
                ct.ThrowIfCancellationRequested();
                if (plugin.Configuration != config) throw new InvalidOperationException("设置已更改，请重新运行任务");
                try
                {
                    var item = library.GetItemById(ids[i]);
                    if (item == null || !Supported(item) ||
                        !library.GetCollectionFolders(item).Any(f => config.Includes(f.Id))) continue;
                    matched++;
                    if (await Process(item, op, config, converter, ct).ConfigureAwait(false)) changed++;
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    failed++;
                    log.LogError(ex, "Pinyin failed for {Id}", ids[i]);
                }
                finally { progress?.Report(100.0 * (i + 1) / ids.Count); }
            }
            if (!single.HasValue || changed > 0)
                log.LogInformation("Pinyin {Operation}: matched {Matched}, changed {Changed}, failed {Failed}", op, matched, changed, failed);
            if (failed > 0) throw new InvalidOperationException($"有 {failed} 个条目处理失败，请查看日志");
        }
        finally { _gate.Release(); }
    }

    private async Task<bool> Process(BaseItem item, Operation op, Settings config, Transliterator converter, CancellationToken ct)
    {
        if (item.IsLocked || item.LockedFields.Contains(MetadataField.Name)) return false;
        var path = Path.Combine(_history, $"{item.Id:N}.json");
        var history = File.Exists(path) ? JsonSerializer.Deserialize<Change>(File.ReadAllText(path))
            ?? throw new InvalidDataException("Invalid history") : null;
        var current = item.ForcedSortName;
        if (!Policy.MayWrite(op, current, history, config.ProtectExisting)) return false;
        var restoring = op == Operation.Restore;
        var target = restoring ? history!.Original : converter.Convert(item.Name);
        if (!restoring && string.IsNullOrWhiteSpace(target)) return false;
        if (current == target)
        {
            if (restoring) File.Delete(path);
            else if (history?.Pending == true) Save(path, new Change(history.Original, current));
            return false;
        }

        var original = history?.Owns(current) == true ? history.Original : current;
        if (!restoring) Save(path, new Change(original, target!, current, true));
        ct.ThrowIfCancellationRequested();
        item.ForcedSortName = target!;
        try
        {
            await item.UpdateToRepositoryAsync(ItemUpdateType.MetadataEdit, CancellationToken.None).ConfigureAwait(false);
        }
        catch
        {
            item.ForcedSortName = current;
            throw;
        }
        if (restoring) File.Delete(path);
        else Save(path, new Change(original, target!));
        return true;
    }

    private void Save(string path, Change value)
    {
        Directory.CreateDirectory(_history);
        File.WriteAllText(path + ".tmp", JsonSerializer.Serialize(value));
        File.Move(path + ".tmp", path, true);
    }
}
