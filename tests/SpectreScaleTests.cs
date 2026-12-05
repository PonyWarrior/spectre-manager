using System.Diagnostics;
using System.Text;
using System.Text.Json;
using LocalExile.Mods.SpectreManager;

/// <summary>Big libraries, many characters on one account, damaged saves, odd names, long messages and slow filters.</summary>
internal static class SpectreScaleTests
{
    const string Items = "spectremanager.items", Owned = "spectremanager.items.by.", Library = "spectremanager.spectres";

    public static void Run()
    {
        BigLibraryStaysFast();
        HundredCharactersShareOneAccount();
        ManyCharactersKeepTheirItemsThroughRandomPlay();
        LongStateSplitsIntoParts();
        PartsArriveOutOfOrderOrInterleaved();
        ChatListIsCapped();
        DamagedSavesAreTolerated();
        OddCharacterNames();
        SlowFilterFallsBackToText();
    }

    static string Variety(int i) => $"Metadata/Monsters/Scale/Type{i:D5}";
    static string ItemVariety(int i) => $"Metadata/Monsters/LeagueAzmeri/SpecialCorpses/Scale/Item{i:D3}";
    static bool IsItem(string v) => v.Contains("/SpecialCorpses/", StringComparison.Ordinal);

    static void Within(int ms, string what, Action action)
    {
        var watch = Stopwatch.StartNew();
        action();
        Assert.True(watch.ElapsedMilliseconds <= ms, $"{what} took {watch.ElapsedMilliseconds} ms (budget {ms} ms)");
    }

    static void BigLibraryStaysFast()
    {
        var all = Enumerable.Range(0, 5000).Select(Variety).ToList();
        string json = "[]";
        Within(1500, "merging a 5000-type game bank twice", () =>
        {
            json = SpectreBook.Merge(json, all);
            json = SpectreBook.Merge(json, all.AsEnumerable().Reverse());
        });
        Assert.Equal(5000, SpectreBook.Read(json).Count, "no duplicates after merging twice");

        Within(2000, "200 raises re-ordering a 5000-type library", () =>
        {
            for (int i = 0; i < 200; i++) json = SpectreBook.Remember(json, Variety(i * 17 % 5000)) ?? json;
        });
        var library = SpectreBook.Read(json);
        Assert.Equal(Variety(199 * 17 % 5000), library[0], "the last raised is first");
        Assert.Equal(5000, library.Count, "raising known types adds none");

        var favorites = all.Where((_, i) => i % 10 == 0).ToHashSet(StringComparer.Ordinal);
        List<string> ordered = [];
        Within(500, "ordering 5000 types with 500 favorites", () => ordered = SpectreBook.Ordered(library, favorites));
        Assert.True(ordered.Take(500).All(favorites.Contains) && !ordered.Skip(500).Any(favorites.Contains), "favorites first");

        // 100 display names shared by 50 types each: every name tells its type apart
        List<string> names = [];
        Within(1000, "naming 5000 types", () => names = SpectreBook.Names(ordered, v => $"Monster {int.Parse(v[^5..]) % 100}"));
        Assert.Equal(5000, names.Distinct().Count(), "5000 distinct display names");

        Within(1000, "forgetting 100 types", () =>
        {
            for (int i = 0; i < 100; i++) json = SpectreBook.Without(json, Variety(i));
        });
        Assert.Equal(4900, SpectreBook.Read(json).Count, "100 forgotten");
    }

    static void HundredCharactersShareOneAccount()
    {
        var account = new MemoryData();
        var characters = new List<(string Name, MemoryData Data)>();
        int items = 0;
        var everyType = new HashSet<string>(StringComparer.Ordinal);
        for (int c = 0; c < 100; c++)
        {
            var data = new MemoryData();
            // each character knows 1000 types (overlapping) and a few corpse items
            var own = Enumerable.Range(c * 13, 1000).Select(i => Variety(i % 2400)).Append(ItemVariety(c % 20)).ToList();
            everyType.UnionWith(own);
            data.Values[Library] = JsonSerializer.Serialize(own);
            data.Values[Items] = JsonSerializer.Serialize(new Dictionary<string, int> { [ItemVariety(c % 20)] = c % 3 + 1 });
            items += c % 3 + 1;
            characters.Add(($"Character{c:D3}", data));
        }

        Within(5000, "100 characters joining the account library", () =>
        {
            foreach (var (name, data) in characters) SpectreBook.Join(data, account, name, IsItem);
        });
        Assert.Equal(everyType.Count, SpectreBook.Read(account.Get(Library)).Count, "the shared library holds every type once");
        Assert.Equal(items, SpectreBook.SharedStored(account).Values.Sum(), "every character's items are shared");
        Assert.Equal(100, account.Keys(Owned).Count, "one owner key per character");
        Assert.True(characters.All(c => c.Data.Get(Items) == "{}"), "items moved, not copied");

        Dictionary<string, int> shared = [];
        Within(1000, "summing 100 owners' items 50 times", () =>
        {
            for (int i = 0; i < 50; i++) shared = SpectreBook.SharedStored(account);
        });
        Assert.Equal(items, shared.Values.Sum(), "sum stays the same when read again");

        foreach (var (name, data) in characters) SpectreBook.Leave(data, account, name);
        Assert.Equal(0, SpectreBook.SharedStored(account).Values.Sum(), "everyone took their items back");
        Assert.Equal(0, account.Keys(Owned).Count, "no owner keys left");
        for (int c = 0; c < 100; c++)
            Assert.Equal(c % 3 + 1, SpectreBook.ReadStored(characters[c].Data.Get(Items))![ItemVariety(c % 20)], $"Character{c:D3} has its own items back");
    }

    /// <summary>Random joins, leaves, raises and forgets by 100 characters: no item is made or lost, none goes below 0.</summary>
    static void ManyCharactersKeepTheirItemsThroughRandomPlay()
    {
        foreach (int seed in new[] { 1, 7, 42, 1234 })
        {
            var random = new Random(seed);
            var account = new MemoryData();
            account.Values[Items] = JsonSerializer.Serialize(new Dictionary<string, int> { [ItemVariety(0)] = 2 });  // older version's unowned
            var characters = Enumerable.Range(0, 100).Select(c => (Name: $"P{c}", Data: new MemoryData(), Shared: false)).ToArray();
            long total = 2;   // items that should exist, wherever they are

            long Count(string variety) =>
                SpectreBook.SharedStored(account).GetValueOrDefault(variety)
                + characters.Sum(c => (long)(SpectreBook.ReadStored(c.Data.Get(Items)) ?? []).GetValueOrDefault(variety));
            long All() => Enumerable.Range(0, 20).Sum(i => Count(ItemVariety(i)));

            for (int step = 0; step < 3000; step++)
            {
                int c = random.Next(100);
                var (name, data, isShared) = characters[c];
                string variety = ItemVariety(random.Next(20));
                switch (random.Next(4))
                {
                    case 0:   // library choice flips
                        if (isShared) SpectreBook.Leave(data, account, name);
                        else
                        {
                            SpectreBook.CarryOver(data);
                            SpectreBook.Join(data, account, name, IsItem);
                        }
                        characters[c].Shared = !isShared;
                        break;
                    case 1:   // raised from a real item
                        int more = random.Next(1, 4);
                        if (isShared) SpectreBook.ChangeSharedStored(account, name, variety, more);
                        else
                        {
                            var own = SpectreBook.ReadStored(data.Get(Items)) ?? [];
                            string json = SpectreBook.ChangeStored(own, variety, more);
                            data.Change(Items, _ => json);
                        }
                        total += more;
                        break;
                    case 2:   // forgotten: all of that type the library holds
                        long had = isShared ? SpectreBook.SharedStored(account).GetValueOrDefault(variety)
                            : (SpectreBook.ReadStored(data.Get(Items)) ?? []).GetValueOrDefault(variety);
                        if (isShared) SpectreBook.ChangeSharedStored(account, name, variety, -(int)had);
                        else
                        {
                            string json = SpectreBook.ChangeStored(SpectreBook.ReadStored(data.Get(Items)) ?? [], variety, -(int)had);
                            data.Change(Items, _ => json);
                        }
                        total -= had;
                        break;
                    case 3:   // forgetting more than there is takes what there is
                        if (!isShared) break;
                        long before = SpectreBook.SharedStored(account).GetValueOrDefault(variety);
                        SpectreBook.ChangeSharedStored(account, name, variety, -1);
                        total -= Math.Min(1, before);
                        break;
                }
                if (step % 250 == 0) Assert.Equal(total, All(), $"seed {seed} step {step}: items conserved");
            }
            Assert.Equal(total, All(), $"seed {seed}: items conserved at the end");
            foreach (var key in account.Keys(Items))
                Assert.True((SpectreBook.ReadStored(account.Get(key)) ?? []).Values.All(n => n > 0), $"seed {seed}: {key} has no zero or negative count");

            // everyone goes back to their own library: only the unowned (old-version) items stay shared
            foreach (var (name, data, isShared) in characters) if (isShared) SpectreBook.Leave(data, account, name);
            Assert.Equal(0, account.Keys(Owned).Count, $"seed {seed}: no owner keys left after everyone left");
            Assert.Equal(total, All(), $"seed {seed}: items conserved after everyone left");
        }
    }

    static SpectreManagerState BigState(int count, int nameLength)
    {
        var entries = Enumerable.Range(1, count).Select(i => new SpectreManagerEntry(i,
            $"{i} " + new string('é', nameLength) + " \"quoted\" \\ back", i % 7 == 0, i % 5, i % 3,
            $"Metadata/Monsters/Some/Long/Path/Monster{i}.ao", i % 11 == 0)).ToList();
        var summoned = Enumerable.Range(1, 20).Select(i => new SpectreManagerSummon((uint)i, $"S{i}", "m.ao", i, false)).ToList();
        return new(entries, "this account's characters in this league", "A message", true, summoned, true, 20, true);
    }

    static void LongStateSplitsIntoParts()
    {
        foreach (int count in new[] { 0, 1, 12, 349, 1000, 1500, 5000, 10691 })
        {
            var state = BigState(count, 30);
            List<SpectreManagerState> parts = [];
            Within(3000, $"splitting {count} entries", () => parts = SpectreStateWire.Split(state, batch: 5));
            foreach (var p in parts)
            {
                int bytes = Encoding.UTF8.GetByteCount(SpectreStateWire.Json(p));
                Assert.True(bytes <= SpectreStateWire.MaxPartBytes, $"{count} entries: part {p.Part} is {bytes} bytes");
                Assert.Equal(parts.Count, p.Parts, $"{count} entries: parts counted");
                Assert.Equal(5L, p.Batch, "batch on every part");
            }
            Assert.True(count == 0 || parts.All(p => p.Entries.Count > 0), $"{count} entries: no empty part");
            Assert.True(count > 300 || parts.Count == 1, $"{count} entries: a short library is one message");

            var whole = Reassemble(new SpectreStateAssembler(), parts);
            Assert.True(whole is not null, $"{count} entries: reassembled");
            Assert.True(whole!.Entries.SequenceEqual(state.Entries), $"{count} entries: same entries in the same order");
            Assert.Equal(state.Scope, whole.Scope, "other fields kept");
            Assert.Equal(20, whole.Summoned!.Count, "summoned kept");

            // the JSON reads back as the client's deserializer would (camelCase, web defaults)
            var back = JsonSerializer.Deserialize<SpectreManagerState>(SpectreStateWire.Json(parts[^1]), JsonSerializerOptions.Web)!;
            Assert.True(back.Entries.SequenceEqual(parts[^1].Entries), $"{count} entries: JSON round trip");
            Assert.Equal(parts[^1].Part, back.Part, "part number round trip");
        }
        Assert.True(SpectreStateWire.Split(BigState(5000, 30), 1).Count >= 10, "5000 long entries need many parts");

        // the old one-message limit: about 350 entries already passed 64 KB
        int single = Encoding.UTF8.GetByteCount(SpectreStateWire.Json(BigState(1000, 30)));
        Assert.True(single > 65_535, $"1000 entries in one message would be {single} bytes (the reason for parts)");
    }

    static SpectreManagerState? Reassemble(SpectreStateAssembler assembler, IEnumerable<SpectreManagerState> parts)
    {
        SpectreManagerState? whole = null;
        foreach (var p in parts)
        {
            var done = assembler.Add(p);
            if (done is not null) { Assert.True(whole is null, "completed only once"); whole = done; }
        }
        return whole;
    }

    static void PartsArriveOutOfOrderOrInterleaved()
    {
        var a = SpectreStateWire.Split(BigState(1500, 30), batch: 10);
        var b = SpectreStateWire.Split(BigState(1400, 30) with { Message = "B" }, batch: 11);
        Assert.True(a.Count >= 3 && b.Count >= 3, "both several parts");

        var shuffled = Reassemble(new SpectreStateAssembler(), a.AsEnumerable().Reverse());
        Assert.True(shuffled!.Entries.SequenceEqual(BigState(1500, 30).Entries), "parts in reverse order still reassemble in order");

        // two pushes interleaved: each shown state is whole (nothing mixed), the newer is shown last
        var assembler = new SpectreStateAssembler();
        var shown = new List<SpectreManagerState>();
        foreach (var p in a.Zip(b).SelectMany(pair => new[] { pair.First, pair.Second }).Concat(a.Skip(b.Count)).Concat(b.Skip(a.Count)))
            if (assembler.Add(p) is { } s) shown.Add(s);
        Assert.True(shown.Count is 1 or 2, $"{shown.Count} states shown");
        Assert.Equal("B", shown[^1].Message, "the newer state last");
        Assert.True(shown.All(s => s.Entries.Count == (s.Message == "B" ? 1400 : 1500)), "no state mixes two pushes");
        // the newer finishing first: the older's last part comes after and is dropped
        assembler = new SpectreStateAssembler();
        foreach (var p in a.Take(a.Count - 1)) assembler.Add(p);
        Assert.True(Reassemble(assembler, b)!.Message == "B", "the newer completes");
        Assert.True(assembler.Add(a[^1]) is null, "the older one, finishing later, is not shown over it");

        // an older batch finishing after a newer one is not shown over it
        assembler = new SpectreStateAssembler();
        Assert.True(assembler.Add(a[0]) is null, "older batch starts");
        Assert.True(assembler.Add(BigState(5, 5) with { Batch = 12 }) is not null, "a newer one-part state is shown");
        foreach (var p in a.Skip(1)) Assert.True(assembler.Add(p) is null, "the older batch's rest is dropped");

        // a missing part shows nothing; a duplicate part does not complete early
        assembler = new SpectreStateAssembler();
        Assert.True(Reassemble(assembler, a.Take(a.Count - 1)) is null, "a missing part shows nothing");
        Assert.True(assembler.Add(a[0]) is null, "a duplicate part is not the missing one");
        Assert.True(assembler.Add(a[^1]) is not null, "the missing part completes it");

        // a bad part number is ignored; a new connection starts batches again
        Assert.True(new SpectreStateAssembler().Add(a[0] with { Part = 99 }) is null, "part number past the count");
        assembler.Reset();
        Assert.True(assembler.Add(BigState(1, 1) with { Batch = 1 }) is not null, "after Reset an early batch is shown");
        Assert.True(new SpectreStateAssembler().Add(BigState(1, 1)) is not null, "an old server's one-part state (batch 0)");
    }

    static void ChatListIsCapped()
    {
        var described = Enumerable.Range(1, 1200).Select(i => SpectreBook.Describe(i, $"Monster {i}", i % 2 == 0, 2, 1, false)).ToList();
        string reply = SpectreBook.ListReply("Spectre library: ", described);
        Assert.True(reply.Contains("30. Monster 30", StringComparison.Ordinal) && !reply.Contains("31. Monster 31", StringComparison.Ordinal), "30 entries listed");
        Assert.True(reply.Contains("and 1170 more", StringComparison.Ordinal), "the rest counted");
        Assert.True(reply.Length < 1500, $"reply is {reply.Length} characters");
        Assert.Equal("L: 1. A, 2. B", SpectreBook.ListReply("L: ", ["1. A", "2. B"]), "a short list is not cut");
        Assert.True(!SpectreBook.ListReply("L: ", [.. described.Take(30)]).Contains("more", StringComparison.Ordinal), "exactly 30: nothing more");
    }

    static void DamagedSavesAreTolerated()
    {
        var account = new MemoryData();
        account.Values[Owned + "Broken"] = "{not json";
        account.Values[Owned + "Array"] = "[1,2]";
        account.Values[Owned + "Negative"] = $"{{\"{ItemVariety(1)}\":-4,\"{ItemVariety(2)}\":3}}";
        account.Values[Items] = "null";
        account.Values["spectremanager.itemsx"] = $"{{\"{ItemVariety(2)}\":50}}";   // not an items key
        Assert.Equal(3, SpectreBook.SharedStored(account).Values.Sum(), "bad, negative and look-alike keys count nothing");

        var character = new MemoryData();
        character.Values[Library] = "{\"oops\":1}";
        character.Values[Items] = "[\"not\",\"a map\"]";
        SpectreBook.Join(character, account, "Damaged", IsItem);
        Assert.Equal(3, SpectreBook.SharedStored(account).Values.Sum(), "joining with damaged saves adds nothing");
        SpectreBook.Leave(character, account, "Damaged");
        SpectreBook.ChangeSharedStored(account, "Damaged", ItemVariety(2), -10);
        Assert.Equal(0, SpectreBook.SharedStored(account).Values.Sum(), "forgetting past zero empties it, never negative");
        Assert.Equal(0, SpectreBook.Read("[1,2,3]").Count, "a list of numbers is not a library");
        Assert.Equal("a", string.Join(',', SpectreBook.Read("[\"a\",null]")), "a null entry is dropped");
    }

    static void OddCharacterNames()
    {
        var account = new MemoryData();
        string[] names = ["Ünïcödé_名前", "With Space", "dots.in.name", "by", "items", "UPPER", "upper", new string('x', 200)];
        foreach (var (name, i) in names.Select((n, i) => (n, i)))
        {
            var data = new MemoryData();
            data.Values[Items] = JsonSerializer.Serialize(new Dictionary<string, int> { [ItemVariety(i)] = i + 1 });
            SpectreBook.Join(data, account, name, IsItem);
        }
        Assert.Equal(names.Length, account.Keys(Owned).Count, "one key per name, case kept apart");
        Assert.Equal(names.Select((_, i) => i + 1).Sum(), SpectreBook.SharedStored(account).Values.Sum(), "all counted");
        var upper = new MemoryData();
        SpectreBook.Leave(upper, account, "UPPER");
        Assert.Equal(6, SpectreBook.ReadStored(upper.Get(Items))![ItemVariety(5)], "UPPER takes only its own");
        var unicode = new MemoryData();
        SpectreBook.Leave(unicode, account, names[0]);
        Assert.Equal(1, SpectreBook.ReadStored(unicode.Get(Items))![ItemVariety(0)], "a unicode name takes its own");
    }

    static void SlowFilterFallsBackToText()
    {
        // catastrophic backtracking: each name would take seconds; after one 50 ms timeout the filter is plain text
        var names = Enumerable.Range(0, 2000).Select(_ => new string('a', 40) + "!").ToList();
        var filter = new SpectreFilter("^(a+)+$");
        int matched = 0;
        Within(2000, "a pathological filter over 2000 names", () => matched = names.Count(filter.Matches));
        Assert.Equal(0, matched, "as plain text it matches none");

        var plain = new SpectreFilter("monster 4");
        var many = Enumerable.Range(0, 10000).Select(i => $"Monster {i}").ToList();
        Within(500, "a plain filter over 10000 names", () => matched = many.Count(plain.Matches));
        Assert.Equal(1111, matched, "Monster 4, 40-49, 400-499, 4000-4999");
    }
}
