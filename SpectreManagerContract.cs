namespace LocalExile.Mods.SpectreManager;

/// <summary>Shared constants and wire records for <c>spectremanager</c>, compiled into both the server and the client DLL.</summary>
public static class SpectreManagerProtocol
{
    public const string ModId = "spectremanager";
    public const string ChannelName = "spectremanager";
    public const string PanelUiPath = "Metadata/UI/Mods/SpectreManager/SpectreManager.ui";
    public const string PanelWindowId = "spectremanager_panel";
    public const string ToggleKeybindId = "spectremanager.toggle_panel";
    public const string StateType = nameof(SpectreManagerState);

    public const string List = "list";
    public const string Lay = "lay";
    public const string Raise = "raise";
    public const string Unsummon = "unsummon";
    public const string Forget = "forget";
    public const string Favorite = "favorite";
}

/// <summary>Client-to-server: <see cref="SpectreManagerProtocol.List"/>; lay, raise, forget or (un)favorite the spectre
/// numbered <see cref="Number"/> (as /spectres numbers them); raise in place of the summoned spectre <see cref="Replace"/>
/// (0: none); unsummon the summoned spectre <see cref="Id"/>.</summary>
public sealed record SpectreManagerRequest(string Action, int Number = 0, uint Id = 0, uint Replace = 0);

/// <summary>One library entry: its /spectres number and display name; for a corpse-item spectre, its stored items and
/// how many of them are free to lay; favorites come first.</summary>
public sealed record SpectreManagerEntry(int Number, string Name, bool Item = false, int Stored = 0, int Available = 0, string Model = "", bool Favorite = false);

/// <summary>A spectre summoned now: its object id, name, model, and its library number (0: not in the library).</summary>
public sealed record SpectreManagerSummon(uint Id, string Name, string Model = "", int Number = 0, bool Favorite = false);

/// <summary>Server-to-client: the whole library, newest first, whose it is, and the result of the last action; the
/// spectres summoned now, whether Raise Spectre can be cast (socketed, usable, outside town) and how many it allows.</summary>
public sealed record SpectreManagerState(IReadOnlyList<SpectreManagerEntry> Entries, string Scope, string Message, bool OpenPanel = false,
    IReadOnlyList<SpectreManagerSummon>? Summoned = null, bool CanRaise = false, int Limit = 0);
