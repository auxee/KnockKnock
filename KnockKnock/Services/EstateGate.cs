using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.Game;
using KnockKnock.Core;

namespace KnockKnock.Services;

public sealed class EstateGate : IEstateGate
{
    private readonly IClientState clientState;
    private readonly IPlayerState playerState;
    private readonly IPluginLog log;

    public EstateGate(IClientState clientState, IPlayerState playerState, IPluginLog log)
    {
        this.clientState = clientState;
        this.playerState = playerState;
        this.log = log;
    }

    public string? Problem()
    {
        try
        {
            return Resolve(out _);
        }
        catch (Exception exception)
        {
            log.Error(exception, "Reading the estate failed");
            return "Could not read your estate";
        }
    }

    public GateResult Write(bool entry, bool teleport)
    {
        try
        {
            var problem = Resolve(out var houseId);
            if (problem is not null)
            {
                return GateResult.Fail(problem);
            }

            var (high, low) = HouseIdParts.Split(houseId);
            var bits = AccessBits.Compose(entry, teleport);
            var sent = GameMain.ExecuteCommand(AccessBits.SetGuestAccessCommand, high, low, bits, 0);
            log.Information($"Guest access request sent: entry {entry}, teleport {teleport}, accepted by client {sent}");
            return sent ? GateResult.Success : GateResult.Fail("The game did not accept the request");
        }
        catch (Exception exception)
        {
            log.Error(exception, "Changing guest access failed");
            return GateResult.Fail("The request failed");
        }
    }

    private string? Resolve(out ulong houseId)
    {
        houseId = 0;
        if (!clientState.IsLoggedIn || !playerState.IsLoaded)
        {
            return "Not logged in";
        }

        houseId = HousingManager.GetOwnedHouseId(EstateType.PersonalEstate, -1).Id;
        return HouseIdParts.IsUsable(houseId) ? null : "No personal estate found on this character";
    }
}
