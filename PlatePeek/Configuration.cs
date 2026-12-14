using Dalamud.Configuration;

namespace PlatePeek;

public class Configuration : IPluginConfiguration
{
    public int Version { get; set; } = 1;

    public bool AutoOpen { get; set; } = true;
    public bool DockToPlate { get; set; } = true;
    public bool IgnoreOwnPlate { get; set; } = false;
    public bool DebugDumps { get; set; } = false;
    public string? LastSeenVersion { get; set; }
    public bool DiscordNoticeDismissed { get; set; }
    public bool ShowHeaderLinks { get; set; } = true;

    public void Save() => Services.PluginInterface.SavePluginConfig(this);
}
