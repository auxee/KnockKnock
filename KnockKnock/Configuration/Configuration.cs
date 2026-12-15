using Dalamud.Configuration;
using Dalamud.Plugin;
using KnockKnock.Core;
using KnockKnock.Data;

namespace KnockKnock;

[Serializable]
public sealed class Configuration : IPluginConfiguration, IDoorbellSettings
{
    [NonSerialized]
    private IDalamudPluginInterface? pluginInterface;

    public int Version { get; set; } = 1;
    public bool Armed { get; set; }
    public string Phrase { get; set; } = TextRules.DefaultPhrase;
    public int OpenSeconds { get; set; } = SettingBounds.DefaultOpenSeconds;
    public int CooldownSeconds { get; set; } = SettingBounds.DefaultCooldownSeconds;
    public bool AllowTeleport { get; set; } = true;
    public bool AcceptVisitorWorld { get; set; }
    public List<WhitelistEntry> Whitelist { get; set; } = new();

    IReadOnlyList<WhitelistEntry> IDoorbellSettings.Entries => Whitelist;

    public void Initialize(IDalamudPluginInterface plugin)
    {
        pluginInterface = plugin;
        Phrase = TextRules.CleanPhrase(Phrase);
        OpenSeconds = SettingBounds.ClampOpenSeconds(OpenSeconds);
        CooldownSeconds = SettingBounds.ClampCooldownSeconds(CooldownSeconds);
        Whitelist ??= new List<WhitelistEntry>();
        Whitelist.RemoveAll(entry => entry is null || entry.WorldId == 0 || !TextRules.IsCharacterName(entry.Name));
    }

    public void Save()
    {
        pluginInterface?.SavePluginConfig(this);
    }
}
