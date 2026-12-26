using MediaBrowser.Common.Configuration;
using MediaBrowser.Common.Plugins;
using MediaBrowser.Model.Plugins;
using MediaBrowser.Model.Serialization;

namespace Jellyfin.Plugin.LibraryPin;

public class Plugin : BasePlugin<PinConfiguration>, IHasWebPages
{
    public Plugin(IApplicationPaths paths, IXmlSerializer serializer) : base(paths, serializer) { Instance = this; }
    public static Plugin? Instance { get; private set; }
    public override string Name => "Library PIN";
    public override Guid Id => Guid.Parse("4dd235ea-243b-481e-b0c8-85ac0732e747");
    public IEnumerable<PluginPageInfo> GetPages() => [new PluginPageInfo { Name = "LibraryPin", EmbeddedResourcePath = "Jellyfin.Plugin.LibraryPin.config.html" }];
}
public class PinConfiguration : BasePluginConfiguration
{
    public string Salt { get; set; } = "";
    public string Hash { get; set; } = "";
    public string[] LibraryIds { get; set; } = [];
    public bool Locked { get; set; }
    public List<UserAccessSnapshot> Snapshots { get; set; } = [];
}
public class UserAccessSnapshot
{
    public Guid UserId { get; set; }
    public bool AllFolders { get; set; }
    public Guid[] Folders { get; set; } = [];
}
