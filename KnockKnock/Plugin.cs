using Dalamud.Game.Command;
using Dalamud.Interface.Windowing;
using Dalamud.IoC;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using KnockKnock.Core;
using KnockKnock.Services;
using KnockKnock.UI;

namespace KnockKnock;

public sealed class Plugin : IDalamudPlugin
{
    private const string CommandName = "/knockknock";
    private const string Usage = "/knockknock [on | off | pause | resume | close | status]";

    [PluginService] internal static IDalamudPluginInterface PluginInterface { get; private set; } = null!;
    [PluginService] internal static ICommandManager CommandManager { get; private set; } = null!;
    [PluginService] internal static IChatGui ChatGui { get; private set; } = null!;
    [PluginService] internal static IClientState ClientState { get; private set; } = null!;
    [PluginService] internal static IPlayerState PlayerState { get; private set; } = null!;
    [PluginService] internal static IFramework Framework { get; private set; } = null!;
    [PluginService] internal static IObjectTable ObjectTable { get; private set; } = null!;
    [PluginService] internal static ITargetManager TargetManager { get; private set; } = null!;
    [PluginService] internal static IDataManager DataManager { get; private set; } = null!;
    [PluginService] internal static IPluginLog Log { get; private set; } = null!;

    private readonly WindowSystem windowSystem = new("KnockKnock");
    private readonly Configuration configuration;
    private readonly EstateGate gate;
    private readonly Doorbell doorbell;
    private readonly TellListener listener;
    private readonly MainWindow mainWindow;

    public Plugin()
    {
        configuration = PluginInterface.GetPluginConfig() as Configuration ?? new Configuration();
        configuration.Initialize(PluginInterface);

        gate = new EstateGate(ClientState, PlayerState, Log);
        doorbell = new Doorbell(configuration, gate);
        listener = new TellListener(ChatGui, PlayerState, doorbell, Log);
        mainWindow = new MainWindow(configuration, doorbell, gate, new PeopleFinder(ObjectTable, TargetManager, DataManager));
        windowSystem.AddWindow(mainWindow);

        Framework.Update += OnFrameworkUpdate;
        ClientState.Logout += OnLogout;
        PluginInterface.UiBuilder.Draw += windowSystem.Draw;
        PluginInterface.UiBuilder.OpenMainUi += ToggleWindow;
        PluginInterface.UiBuilder.OpenConfigUi += ToggleWindow;

        CommandManager.AddHandler(CommandName, new CommandInfo(OnCommand)
        {
            HelpMessage = $"Open Knock Knock!. {Usage}",
        });
    }

    public void Dispose()
    {
        CommandManager.RemoveHandler(CommandName);
        listener.Dispose();
        Framework.Update -= OnFrameworkUpdate;
        ClientState.Logout -= OnLogout;

        ShutdownDoorbell();

        PluginInterface.UiBuilder.Draw -= windowSystem.Draw;
        PluginInterface.UiBuilder.OpenMainUi -= ToggleWindow;
        PluginInterface.UiBuilder.OpenConfigUi -= ToggleWindow;
        windowSystem.RemoveAllWindows();
    }

    private void ShutdownDoorbell()
    {
        try
        {
            if (Framework.IsInFrameworkUpdateThread)
            {
                doorbell.Shutdown(DateTime.UtcNow);
            }
            else
            {
                Framework.RunOnFrameworkThread(() => doorbell.Shutdown(DateTime.UtcNow)).Wait(TimeSpan.FromSeconds(3));
            }
        }
        catch (Exception exception)
        {
            Log.Error(exception, "Closing the door on unload failed");
        }

        if (doorbell.State != DoorState.Closed)
        {
            Log.Warning("Knock Knock! stopped while the door may still be open. Check Private Estate Access in Estate Settings.");
        }
    }

    private void OnFrameworkUpdate(IFramework framework)
    {
        doorbell.Tick(DateTime.UtcNow);
    }

    private void OnLogout(int type, int code)
    {
        doorbell.CloseIfOpen(DateTime.UtcNow, "Closed on logout");
    }

    private void OnCommand(string command, string args)
    {
        var now = DateTime.UtcNow;
        switch (args.Trim().ToLowerInvariant())
        {
            case "":
                ToggleWindow();
                break;
            case "on":
                doorbell.SetArmed(true, now);
                Print("Doorbell on.");
                break;
            case "off":
                doorbell.SetArmed(false, now);
                Print("Doorbell off.");
                break;
            case "pause":
                doorbell.Pause(now);
                Print("Paused until you resume or reload.");
                break;
            case "resume":
                doorbell.Resume(now);
                Print("Resumed.");
                break;
            case "close":
                Print(doorbell.CloseNow(now, "Closed by command") ? "Close request sent." : $"Could not close: {doorbell.LastError}");
                break;
            case "status":
                Print(StatusLine(now));
                break;
            default:
                Print($"Usage: {Usage}");
                break;
        }
    }

    private string StatusLine(DateTime now)
    {
        var door = doorbell.State switch
        {
            DoorState.Open => $"open for {doorbell.OpenedFor}, {doorbell.Remaining(now).TotalSeconds:0}s left",
            DoorState.Closing => "closing, retrying",
            DoorState.Fault => "could not close, check Estate Settings",
            _ => "closed",
        };
        var mode = !configuration.Armed ? "off" : doorbell.Paused ? "paused" : "on";
        var estate = gate.Problem() ?? "estate found";
        return $"Door {door}. Doorbell {mode}. {configuration.Whitelist.Count} on the list. {estate}.";
    }

    private static void Print(string text)
    {
        ChatGui.Print(text, "Knock Knock!");
    }

    private void ToggleWindow()
    {
        mainWindow.Toggle();
    }
}
