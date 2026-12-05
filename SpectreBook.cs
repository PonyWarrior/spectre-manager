using System.Text.Json;
using GameServer.Modding;

namespace LocalExile.Mods.SpectreManager;

/// <summary>The library's saved text and its rules, apart from the game (tested in tools/spectremanager-tests).</summary>
internal static class SpectreBook
{
    // Saves from before the rename (the mod was Spectre Library, keys spectrelibrary.*) move to the new keys once.
    static readonly string[] OldKeys = ["spectres", "imported", "imported.account", "items", "favorites"];

    public static void CarryOver(ISavedData data)
    {
        foreach (string name in OldKeys)
        {
            string old = "spectrelibrary." + name;
            if (data.Get(old) is not { } value) continue;
            data.Change("spectremanager." + name, now => now ?? value);
            data.Remove(old);
        }
    }

    /// <summary>A saved list of monster types; empty when absent or not valid.</summary>
    public static List<string> Read(string? json)
    {
        if (json is null) return [];
        try { return JsonSerializer.Deserialize<List<string>>(json) ?? []; }
        catch (JsonException) { return []; }
    }

    /// <summary>The library with the types it does not know yet appended, in their order.</summary>
    public static string Merge(string? json, IEnumerable<string> known)
    {
        var library = Read(json);
        foreach (string variety in known)
            if (!library.Contains(variety, StringComparer.Ordinal)) library.Add(variety);
        return JsonSerializer.Serialize(library);
    }

    /// <summary>The library with <paramref name="variety"/> first; null when it already is (nothing to write).</summary>
    public static string? Remember(string? json, string variety)
    {
        var library = Read(json);
        if (library.Count > 0 && library[0] == variety) return null;
        library.Remove(variety);
        library.Insert(0, variety);
        return JsonSerializer.Serialize(library);
    }

    /// <summary>The list without <paramref name="variety"/>.</summary>
    public static string Without(string? json, string variety)
    {
        var list = Read(json);
        list.Remove(variety);
        return JsonSerializer.Serialize(list);
    }

    /// <summary>Favorites with <paramref name="variety"/> added, or removed when it is one.</summary>
    public static string ToggleFavorite(string? json, string variety)
    {
        var list = Read(json);
        if (!list.Remove(variety)) list.Add(variety);
        return JsonSerializer.Serialize(list);
    }

    /// <summary>Stored corpse items by type; null when never written (the caller counts the library's ones then).</summary>
    public static Dictionary<string, int>? ReadStored(string? json)
    {
        if (json is null) return null;
        try { return JsonSerializer.Deserialize<Dictionary<string, int>>(json) ?? []; }
        catch (JsonException) { return []; }
    }

    /// <summary>The stored items with <paramref name="delta"/> more of a type, never below 0; a type at 0 is dropped.</summary>
    public static string ChangeStored(Dictionary<string, int> stored, string variety, int delta)
    {
        int count = Math.Max(0, stored.GetValueOrDefault(variety) + delta);
        if (count == 0) stored.Remove(variety); else stored[variety] = count;
        return JsonSerializer.Serialize(stored);
    }

    /// <summary>The library as listed: favorites first, each group newest first.</summary>
    public static List<string> Ordered(List<string> library, HashSet<string> favorites) =>
        [.. library.Where(favorites.Contains), .. library.Where(v => !favorites.Contains(v))];

    /// <summary>Display names: two types with one name (a Savage Crab of the Coast and another) show their type's last path part.</summary>
    public static List<string> Names(List<string> library, Func<string, string> plain)
    {
        var named = library.GroupBy(plain).Where(g => g.Count() > 1).Select(g => g.Key).ToHashSet();
        return [.. library.Select(v => named.Contains(plain(v)) ? $"{plain(v)} ({v[(v.LastIndexOf('/') + 1)..]})" : plain(v))];
    }

    /// <summary>One /spectres list entry.</summary>
    public static string Describe(int number, string name, bool item, int stored, int available, bool favorite) =>
        (favorite ? "*" : "") + (item ? $"{number}. {name} (item, {available}/{stored} free)" : $"{number}. {name}");

    /// <summary>Why a corpse-item spectre cannot be laid now; null when one of its stored items is free.</summary>
    public static string? ItemRefusal(string name, int stored, int inUse) =>
        stored - inUse > 0 ? null
        : stored == 0 ? $"No {name} corpse item is stored: raise one from its item to store it."
        : $"All {stored} stored {name} corpse item(s) are in use (raised, or laid and not raised yet).";

    /// <summary>Why a raise without a spectre to replace must wait for the player's choice; null when below the limit.</summary>
    public static string? LimitRefusal(int summoned, int limit, uint replace) =>
        replace == 0 && summoned >= limit
            ? $"You have {summoned} of {limit} spectres: choose one to replace in the Spectre Manager window." : null;
}
