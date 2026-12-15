namespace KnockKnock.Data;

[Serializable]
public sealed class WhitelistEntry
{
    public string Name { get; set; } = string.Empty;
    public uint WorldId { get; set; }
    public string WorldName { get; set; } = string.Empty;
    public DateTime AddedUtc { get; set; }

    public WhitelistEntry()
    {
    }

    public WhitelistEntry(string name, uint worldId, string worldName)
    {
        Name = name;
        WorldId = worldId;
        WorldName = worldName;
        AddedUtc = DateTime.UtcNow;
    }

    public string Display => WorldName.Length > 0 ? $"{Name} @ {WorldName}" : Name;
}
