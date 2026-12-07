using LocalExile.Mods.SpectreManager;

internal static class StatWordingTests
{
    static readonly StatDescriptions Sample = StatDescriptions.Parse("""
        description
        	1 maximum_life_+%
        	2
        		1|# "{0}% increased maximum Life"
        		#|-1 "{0}% reduced maximum Life" negate 1
        description
        	2 attack_minimum_added_fire_damage attack_maximum_added_fire_damage
        	1
        		# # "Adds {0} to {1} Fire Damage to Attacks"
        description
        	1 life_regeneration_rate_per_minute_%
        	1
        		# "Regenerate {0}% of Life per second" per_minute_to_per_second 1
        description
        	1 base_fire_damage_resistance_%
        	1
        		# "{0:+d}% to [Resistances|Fire Resistance]"
        description
        	1 hidden_thing
        	1
        		1 ""
        """.Split('\n').Select(l => l.TrimEnd('\r')));

    public static void Run()
    {
        Assert.True(StatWording.Meets("#", -5), "# meets anything");
        Assert.True(StatWording.Meets("5", 5) && !StatWording.Meets("5", 4), "exact");
        Assert.True(StatWording.Meets("1|#", 3) && !StatWording.Meets("1|#", 0), "at least");
        Assert.True(StatWording.Meets("#|-1", -2) && !StatWording.Meets("#|-1", 0), "at most");
        Assert.True(StatWording.Meets("!0", 2) && !StatWording.Meets("!0", 0), "not");

        var life = Sample.For("maximum_life_+%")!;
        Assert.Equal("30% increased maximum Life", StatWording.Word(life, [30]), "increased variant");
        Assert.Equal("20% reduced maximum Life", StatWording.Word(life, [-20]), "negate handler");
        Assert.Equal(null, StatWording.Word(life, [0]), "zero is not worded");

        var added = Sample.For("attack_maximum_added_fire_damage")!;
        Assert.Equal("Adds 4 to 9 Fire Damage to Attacks", StatWording.Word(added, [4, 9]), "two stats in order");
        Assert.Equal("Regenerate 1.5% of Life per second",
            StatWording.Word(Sample.For("life_regeneration_rate_per_minute_%")!, [90]), "per minute to per second");
        Assert.Equal("+40% to Fire Resistance", StatWording.Word(Sample.For("base_fire_damage_resistance_%")!, [40]), "signed and link markup");
        Assert.Equal("-10% to Fire Resistance", StatWording.Word(Sample.For("base_fire_damage_resistance_%")!, [-10]), "signed negative");

        var lines = StatWording.WordAll(
            [("maximum_life_+%", 30), ("attack_minimum_added_fire_damage", 4), ("attack_maximum_added_fire_damage", 9),
             ("unknown_stat", 7), ("hidden_thing", 1), ("base_fire_damage_resistance_%", 0), ("skipped", 3)],
            Sample.For, new HashSet<string> { "skipped" });
        Assert.Equal(string.Join(" / ", ["30% increased maximum Life", "Adds 4 to 9 Fire Damage to Attacks", "Unknown stat: 7", "Hidden thing: 1"]),
            string.Join(" / ", lines), "WordAll: one line per description, unworded last and readable, zeros and skipped left out");
        Assert.Equal("Blood Chieftain Summon Monkeys", StatWording.Spaced("BloodChieftainSummonMonkeys"), "camel case spaced");
        Assert.Equal("Triggered Monkey Bomb", StatWording.Spaced("TriggeredMonkeyBomb"), "camel case spaced 2");
        Assert.Equal("AI Fire Bolt", StatWording.Spaced("AIFireBolt"), "acronym kept");

        Assert.Equal("1.5", StatWording.Number(1.5), "number");
        Assert.Equal("2", StatWording.Number(2.0), "whole number");
        Assert.Equal("0.33", StatWording.Number(1 / 3.0), "two decimals at most");
        Assert.Equal("2.0", StatWording.Number(2, 1), "fixed decimals");
    }
}
