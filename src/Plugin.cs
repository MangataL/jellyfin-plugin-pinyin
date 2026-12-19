using MediaBrowser.Common.Configuration;
using MediaBrowser.Common.Plugins;
using MediaBrowser.Controller;
using MediaBrowser.Controller.Plugins;
using MediaBrowser.Model.Plugins;
using MediaBrowser.Model.Serialization;
using Microsoft.Extensions.DependencyInjection;

namespace Jellyfin.Plugin.Pinyin;

public class Settings : BasePluginConfiguration
{
    public bool Enabled { get; set; } = true;
    public bool Automatic { get; set; } = true;
    public bool ProtectExisting { get; set; } = true;
    public bool SkipLatin { get; set; } = true;
    public bool Initials { get; set; }
    public string Dictionary { get; set; } = "";
    public string[] Libraries { get; set; } = [];

    public Transliterator CreateConverter() => new(Initials, SkipLatin, Dictionary);
    public bool Includes(Guid id) => Libraries.Any(s => Guid.TryParse(s, out var value) && id == value);
}

public sealed class Plugin : BasePlugin<Settings>, IHasWebPages
{
    public static Plugin Instance { get; private set; } = null!;
    public Plugin(IApplicationPaths paths, IXmlSerializer xml) : base(paths, xml) => Instance = this;
    public override Guid Id => new("dadb48a3-a8eb-4cde-a09c-e65cf16ef507");
    public override string Name => "Pinyin";
    public override string Description => "按中文拼音排列电影和剧集，保留显示标题。";

    public override void UpdateConfiguration(BasePluginConfiguration configuration)
    {
        ((Settings)configuration).CreateConverter();
        base.UpdateConfiguration(configuration);
    }

    public IEnumerable<PluginPageInfo> GetPages()
    {
        yield return new PluginPageInfo { Name = Name, EmbeddedResourcePath = "Jellyfin.Plugin.Pinyin.settings.html" };
    }
}

public sealed class Services : IPluginServiceRegistrator
{
    public void RegisterServices(IServiceCollection services, IServerApplicationHost host)
    {
        services.AddSingleton<Sorter>();
        services.AddHostedService<Watcher>();
    }
}
