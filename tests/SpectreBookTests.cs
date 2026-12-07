using GameServer.Modding;
using LocalExile.Mods.SpectreManager;

internal static class SpectreManagerTestRunner
{
    static int Main()
    {
        try
        {
            SpectreBookTests.Run();
            SpectreFilterTests.Run();
            SpectreScaleTests.Run();
            StatWordingTests.Run();
            Console.WriteLine("Spectre Manager library, stored items, favorites, messages, filter and stat wording checks passed.");
            return 0;
        }
        catch (Exception error)
        {
            Console.Error.WriteLine(error);
            return 1;
        }
    }
}

internal static class Assert
{
    public static void Equal<T>(T expected, T actual, string what)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
            throw new InvalidOperationException($"{what}: expected <{expected}>, got <{actual}>");
    }

    public static void True(bool condition, string what)
    {
        if (!condition) throw new InvalidOperationException(what);
    }
}

/// <summary>Saved text in memory, as the Gateway's module data behaves (a null change writes nothing).</summary>
internal sealed class MemoryData : ISavedData
{
    public readonly SortedDictionary<string, string> Values = new(StringComparer.Ordinal);

    public string? Get(string key) => Values.GetValueOrDefault(key);

    public bool Change(string key, Func<string?, string?> change)
    {
        if (change(Get(key)) is not { } value) return false;
        Values[key] = value;
        return true;
    }

    public bool Remove(string key) => Values.Remove(key);

    public IReadOnlyList<string> Keys(string? prefix = null) => [.. Values.Keys.Where(k => prefix is null || k.StartsWith(prefix, StringComparison.Ordinal))];
}

internal static class SpectreBookTests
{
    const string Crab = "Metadata/Monsters/Crabs/CrabParasiteSmallCoast_";
    const string BigCrab = "Metadata/Monsters/Crabs/CrabParasiteMediumCoast";
    const string Hydra = "Metadata/Monsters/LeagueAzmeri/SpecialCorpses/Hydra/HydraHigh_";

    public static void Run()
    {
        CarryOverMovesOldSavesOnce();
        ReadToleratesMissingAndBadText();
        MergeAppendsOnlyUnknownTypes();
        RememberPutsTheNewestFirst();
        FavoritesToggleAndComeFirst();
        StoredItemsNeverGoNegative();
        SameNamedTypesShowTheirType();
        MessagesAndRefusals();
        ScopeChoiceWinsOverTheSetting();
        JoiningTheAccountMovesTheCharactersItems();
    }

    static void CarryOverMovesOldSavesOnce()
    {
        var data = new MemoryData();
        data.Values["spectrelibrary.spectres"] = "[\"a\"]";
        data.Values["spectrelibrary.favorites"] = "[\"a\"]";
        data.Values["spectremanager.favorites"] = "[\"b\"]"; // newer save wins
        data.Values["other.key"] = "x";
        SpectreBook.CarryOver(data);
        Assert.Equal("[\"a\"]", data.Get("spectremanager.spectres"), "library carried over");
        Assert.Equal("[\"b\"]", data.Get("spectremanager.favorites"), "an existing new key is kept");
        Assert.Equal(0, data.Keys("spectrelibrary.").Count, "old keys removed");
        Assert.Equal("x", data.Get("other.key"), "other mods' keys untouched");
        SpectreBook.CarryOver(data);
        Assert.Equal(3, data.Values.Count, "a second carry-over changes nothing");
    }

    static void ReadToleratesMissingAndBadText()
    {
        Assert.Equal(0, SpectreBook.Read(null).Count, "missing list");
        Assert.Equal(0, SpectreBook.Read("not json").Count, "bad list");
        Assert.Equal(null, SpectreBook.ReadStored(null), "stored never written");
        Assert.Equal(0, SpectreBook.ReadStored("{oops")!.Count, "bad stored");
    }

    static void MergeAppendsOnlyUnknownTypes()
    {
        string merged = SpectreBook.Merge("[\"a\",\"b\"]", ["b", "c", "a", "d"]);
        Assert.Equal("a,b,c,d", string.Join(',', SpectreBook.Read(merged)), "game bank merged after the library");
        Assert.Equal("x", string.Join(',', SpectreBook.Read(SpectreBook.Merge(null, ["x"]))), "merge into an empty library");
    }

    static void RememberPutsTheNewestFirst()
    {
        Assert.Equal("[\"a\"]", SpectreBook.Remember(null, "a"), "first spectre");
        Assert.Equal("c,a,b", string.Join(',', SpectreBook.Read(SpectreBook.Remember("[\"a\",\"b\",\"c\"]", "c"))), "raised again moves to the front");
        Assert.Equal(null, SpectreBook.Remember("[\"a\",\"b\"]", "a"), "already first: nothing written");

        var data = new MemoryData();
        Assert.True(!data.Change("k", json => SpectreBook.Remember("[\"a\"]", "a")), "null change is not a write");
    }

    static void FavoritesToggleAndComeFirst()
    {
        string favorites = SpectreBook.ToggleFavorite(null, "c");
        Assert.Equal("[\"c\"]", favorites, "favorite added");
        Assert.Equal("[]", SpectreBook.ToggleFavorite(favorites, "c"), "favorite removed");
        var ordered = SpectreBook.Ordered(["a", "b", "c", "d"], ["d", "b"]);
        Assert.Equal("b,d,a,c", string.Join(',', ordered), "favorites first, each group in library order");
        Assert.Equal("a,c", string.Join(',', SpectreBook.Read(SpectreBook.Without("[\"a\",\"b\",\"c\"]", "b"))), "forget removes the type");
    }

    static void StoredItemsNeverGoNegative()
    {
        var stored = new Dictionary<string, int>(StringComparer.Ordinal);
        Assert.Equal($"{{\"{Hydra}\":1}}", SpectreBook.ChangeStored(stored, Hydra, +1), "raising from an item stores it");
        SpectreBook.ChangeStored(stored, Hydra, +1);
        Assert.Equal(2, stored[Hydra], "two items stored");
        Assert.Equal("{}", SpectreBook.ChangeStored(stored, Hydra, -5), "forgetting drops the type, never below 0");
    }

    static void SameNamedTypesShowTheirType()
    {
        string Plain(string v) => v == Hydra ? "Perfect Hydra" : v.Contains("Crab") ? "Savage Crab" : v;
        var names = SpectreBook.Names([Crab, Hydra, BigCrab], Plain);
        Assert.Equal("Savage Crab (CrabParasiteSmallCoast_)", names[0], "first crab");
        Assert.Equal("Perfect Hydra", names[1], "a unique name stays plain");
        Assert.Equal("Savage Crab (CrabParasiteMediumCoast)", names[2], "second crab");
        Assert.Equal("Savage Crab", SpectreBook.Names([Crab], Plain)[0], "one crab: plain name");
    }

    static void MessagesAndRefusals()
    {
        Assert.Equal("1. Savage Crab", SpectreBook.Describe(1, "Savage Crab", false, 0, 0, false), "plain entry");
        Assert.Equal("*2. Perfect Hydra (item, 1/2 free)", SpectreBook.Describe(2, "Perfect Hydra", true, 2, 1, true), "favorite item entry");

        Assert.Equal(null, SpectreBook.ItemRefusal("Perfect Hydra", 2, 1), "a free item can be spawned");
        Assert.Equal("No Perfect Hydra corpse item is stored: raise one from its item to store it.",
            SpectreBook.ItemRefusal("Perfect Hydra", 0, 0), "nothing stored");
        Assert.Equal("All 1 stored Perfect Hydra corpse item(s) are in use (raised, or spawned and not raised yet).",
            SpectreBook.ItemRefusal("Perfect Hydra", 1, 1), "one item, one spectre");

        Assert.Equal(null, SpectreBook.LimitRefusal(2, 3, 0), "below the limit");
        Assert.Equal("You have 3 of 3 spectres: choose one to replace in the Spectre Manager window.",
            SpectreBook.LimitRefusal(3, 3, 0), "at the limit the window asks");
        Assert.Equal(null, SpectreBook.LimitRefusal(3, 3, 42), "at the limit with a chosen spectre to replace");
    }

    static void ScopeChoiceWinsOverTheSetting()
    {
        Assert.Equal("character", SpectreBook.ParseScope(" Char "), "short and padded scope");
        Assert.Equal("account", SpectreBook.ParseScope("ACCOUNT"), "case-insensitive scope");
        Assert.Equal(null, SpectreBook.ParseScope("league"), "unknown scope");
        Assert.True(!SpectreBook.IsShared(null, "character"), "no choice: the setting (character)");
        Assert.True(SpectreBook.IsShared(null, "account"), "no choice: the setting (account)");
        Assert.True(SpectreBook.IsShared("account", "character"), "the character's choice wins");
        Assert.True(!SpectreBook.IsShared("character", "account"), "the character's choice wins (back)");
        Assert.True(!SpectreBook.IsShared("garbage", null), "bad saved choice and no setting: own library");
    }

    static void JoiningTheAccountMovesTheCharactersItems()
    {
        bool IsItem(string v) => v == Hydra;
        var account = new MemoryData();
        // one character never wrote its items (1 hydra in its library), the other stored 2
        var bot = new MemoryData();
        bot.Values["spectremanager.spectres"] = $"[\"{Hydra}\",\"{Crab}\"]";
        var campaign = new MemoryData();
        campaign.Values["spectremanager.spectres"] = $"[\"{BigCrab}\",\"{Hydra}\"]";
        campaign.Values["spectremanager.items"] = $"{{\"{Hydra}\":2}}";
        campaign.Values["spectremanager.favorites"] = $"[\"{BigCrab}\"]";

        int Shared(string v) => SpectreBook.SharedStored(account).GetValueOrDefault(v);
        SpectreBook.Join(bot, account, "Bot", IsItem);
        SpectreBook.Join(campaign, account, "Campaign", IsItem);
        Assert.Equal(3, Shared(Hydra), "1 + 2 hydras shared");
        Assert.Equal($"{Hydra},{Crab},{BigCrab}", string.Join(',', SpectreBook.Read(account.Get("spectremanager.spectres"))), "libraries merged");
        Assert.Equal(BigCrab, string.Join(',', SpectreBook.Read(account.Get("spectremanager.favorites"))), "favorites merged");
        Assert.Equal("{}", bot.Get("spectremanager.items"), "items moved, not copied");
        Assert.Equal("{}", campaign.Get("spectremanager.items"), "items moved, not copied (2)");
        SpectreBook.Join(campaign, account, "Campaign", IsItem);
        Assert.Equal(3, Shared(Hydra), "joining again adds nothing");

        // raising from an item while shared credits the raiser; going back takes exactly one's own items
        SpectreBook.ChangeSharedStored(account, "Campaign", Hydra, +1);
        Assert.Equal(4, Shared(Hydra), "raised while shared");
        SpectreBook.Leave(campaign, account, "Campaign");
        Assert.Equal(3, SpectreBook.ReadStored(campaign.Get("spectremanager.items"))![Hydra], "campaign takes its 3 back");
        Assert.Equal(1, Shared(Hydra), "bot's one stays shared");
        SpectreBook.Leave(campaign, account, "Campaign");
        Assert.Equal(3, SpectreBook.ReadStored(campaign.Get("spectremanager.items"))![Hydra], "leaving twice changes nothing");
        SpectreBook.Join(campaign, account, "Campaign", IsItem);
        Assert.Equal(4, Shared(Hydra), "and joining again brings them back");

        // forgetting while shared takes the forgetter's items first, then the others'
        account.Values["spectremanager.items"] = $"{{\"{Hydra}\":1}}"; // unowned items from an older version count too
        Assert.Equal(5, Shared(Hydra), "unowned items counted");
        SpectreBook.ChangeSharedStored(account, "Bot", Hydra, -2);
        Assert.Equal(3, Shared(Hydra), "two forgotten");
        Assert.Equal(null, account.Get("spectremanager.items.by.Bot") is { } b && b.Contains("Hydra") ? b : null, "bot's own went first");
        SpectreBook.ChangeSharedStored(account, "Bot", Hydra, -3);
        Assert.Equal(0, Shared(Hydra), "all forgotten");
    }
}

internal static class SpectreFilterTests
{
    public static void Run()
    {
        Assert.True(new SpectreFilter("  ").Matches("anything"), "empty filter shows all");
        Assert.True(new SpectreFilter("crab").Matches("Savage Crab"), "case-insensitive text");
        Assert.True(!new SpectreFilter("hydra").Matches("Savage Crab"), "non-match");
        Assert.True(new SpectreFilter("^sav.*b$").Matches("Savage Crab"), "regular expression");
        Assert.True(!new SpectreFilter("^crab").Matches("Savage Crab"), "anchored expression");
        Assert.True(new SpectreFilter("(item").Matches("Hydra (item"), "invalid pattern falls back to plain text");
        Assert.Equal("crab", new SpectreFilter(" crab ").Text, "text is trimmed");
    }
}
