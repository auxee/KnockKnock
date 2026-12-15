using System.Numerics;
using Dalamud.Game.ClientState.Objects.SubKinds;
using Dalamud.Plugin.Services;
using Dalamud.Utility;
using Lumina.Excel.Sheets;

namespace KnockKnock.Services;

public readonly record struct Person(string Name, uint WorldId, string WorldName, float Distance);

public sealed class PeopleFinder
{
    private const int MaxNearby = 16;

    private readonly IObjectTable objectTable;
    private readonly ITargetManager targetManager;
    private readonly Dictionary<string, (uint Id, string Name)> worldsByName = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<uint, string> worldNames = new();

    public PeopleFinder(IObjectTable objectTable, ITargetManager targetManager, IDataManager dataManager)
    {
        this.objectTable = objectTable;
        this.targetManager = targetManager;
        foreach (var world in dataManager.GetExcelSheet<World>())
        {
            var name = world.Name.ExtractText();
            if (!world.IsPublic || name.Length == 0)
            {
                continue;
            }

            worldsByName[name] = (world.RowId, name);
            worldNames[world.RowId] = name;
        }
    }

    public bool TryFindWorld(string? text, out uint worldId, out string worldName)
    {
        if (!string.IsNullOrWhiteSpace(text) && worldsByName.TryGetValue(text.Trim(), out var world))
        {
            worldId = world.Id;
            worldName = world.Name;
            return true;
        }

        worldId = 0;
        worldName = string.Empty;
        return false;
    }

    public IEnumerable<string> WorldsStartingWith(string prefix)
        => worldNames.Values.Where(name => name.StartsWith(prefix.Trim(), StringComparison.OrdinalIgnoreCase)).Order(StringComparer.OrdinalIgnoreCase);

    public Person? Target()
        => targetManager.Target is IPlayerCharacter character ? ToPerson(character, Vector3.Zero) : null;

    public List<Person> Nearby()
    {
        var self = objectTable.LocalPlayer;
        if (self is null)
        {
            return new List<Person>();
        }

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var people = new List<Person>();
        foreach (var candidate in objectTable.PlayerObjects)
        {
            if (candidate is not IPlayerCharacter character || character.Address == self.Address)
            {
                continue;
            }

            if (ToPerson(character, self.Position) is not { } person || !seen.Add($"{person.Name}@{person.WorldId}"))
            {
                continue;
            }

            people.Add(person);
        }

        return people.OrderBy(person => person.Distance).Take(MaxNearby).ToList();
    }

    private Person? ToPerson(IPlayerCharacter character, Vector3 from)
    {
        var name = character.Name.TextValue;
        var worldId = character.HomeWorld.RowId;
        if (name.Length == 0 || worldId == 0)
        {
            return null;
        }

        var worldName = worldNames.TryGetValue(worldId, out var known) ? known : string.Empty;
        var distance = from == Vector3.Zero ? 0f : Vector3.Distance(from, character.Position);
        return new Person(name, worldId, worldName, distance);
    }
}
