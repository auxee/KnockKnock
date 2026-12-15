using Dalamud.Game.Chat;
using Dalamud.Game.Text;
using Dalamud.Game.Text.SeStringHandling.Payloads;
using Dalamud.Plugin.Services;
using KnockKnock.Core;

namespace KnockKnock.Services;

public sealed class TellListener : IDisposable
{
    private readonly IChatGui chatGui;
    private readonly IPlayerState playerState;
    private readonly Doorbell doorbell;
    private readonly IPluginLog log;

    public TellListener(IChatGui chatGui, IPlayerState playerState, Doorbell doorbell, IPluginLog log)
    {
        this.chatGui = chatGui;
        this.playerState = playerState;
        this.doorbell = doorbell;
        this.log = log;
        chatGui.ChatMessage += OnChatMessage;
    }

    public void Dispose()
    {
        chatGui.ChatMessage -= OnChatMessage;
    }

    private void OnChatMessage(IHandleableChatMessage message)
    {
        if (message.LogKind != XivChatType.TellIncoming)
        {
            return;
        }

        try
        {
            var player = message.Sender.Payloads.OfType<PlayerPayload>().FirstOrDefault();
            var tell = new TellInfo(
                player?.PlayerName ?? string.Empty,
                player?.World.RowId ?? 0,
                playerState.IsLoaded ? playerState.CurrentWorld.RowId : 0,
                message.Message.TextValue);
            doorbell.HandleTell(tell, DateTime.UtcNow);
        }
        catch (Exception exception)
        {
            log.Error(exception, "Reading a tell failed");
        }
    }
}
