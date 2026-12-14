using System.Globalization;
using LocalExile.Mods.SpectreManager;

/// <summary>Hardening re-pass of #127: saved counts within bounds, garbled values kept, culture-free numbers.</summary>
internal static class HardeningTests
{
    const string X = "Metadata/Monsters/X";

    public static void Run()
    {
        // #15: negative counts drop, a count never overflows.
        Assert.Equal(0, SpectreBook.ReadStored("{\"" + X + "\":-3}")!.GetValueOrDefault(X), "negative count");
        Assert.Equal(int.MaxValue,
            SpectreBook.ReadStored(SpectreBook.ChangeStored(new Dictionary<string, int> { [X] = 9999 }, X, int.MaxValue))![X], "no overflow");
        var data = new MemoryData();
        data.Change("spectremanager.items.by.A", _ => "{garbled");
        SpectreBook.ChangeSharedStored(data, "A", X, -1);
        Assert.Equal("{garbled", data.Get("spectremanager.items.by.A"), "shared garbled kept");

        // Review 169ccc4 #2: unowned account items are not lost when the joiner's own key is garbled.
        var old = new MemoryData();
        old.Change("spectremanager.items", _ => "{\"" + X + "\":2}");
        old.Change("spectremanager.items.by.A", _ => "{garbled");
        SpectreBook.Join(new MemoryData(), old, "A", _ => true);
        Assert.Equal(2, SpectreBook.ReadStored(old.Get("spectremanager.items"))!.GetValueOrDefault(X), "unowned items kept");
        Assert.Equal("{garbled", old.Get("spectremanager.items.by.A"), "garbled owner key kept");
        var character = new MemoryData();
        var account = new MemoryData();
        SpectreBook.Join(character, account, "A", _ => true);
        SpectreBook.ChangeSharedStored(account, "A", X, 1);
        SpectreBook.Leave(character, account, "A");
        Assert.True(SpectreBook.Read(character.Get("spectremanager.spectres")).Contains(X), "shared-only item returns with its card");

        // #8: stat conditions parse the same whatever the culture.
        var culture = CultureInfo.CurrentCulture;
        try
        {
            var odd = (CultureInfo)CultureInfo.GetCultureInfo("sv-SE").Clone();
            odd.NumberFormat.NegativeSign = "−";
            CultureInfo.CurrentCulture = odd;
            Assert.True(StatWording.Meets("#|-1", -5), "#|-1 under an odd minus");
            Assert.True(!StatWording.Meets("#|-1", 3), "#|-1 refuses 3");
            Assert.True(StatWording.Meets("-2", -2), "-2 exactly");
            Assert.True(StatWording.Meets("!-1", 0), "!-1");
        }
        finally { CultureInfo.CurrentCulture = culture; }
    }
}
