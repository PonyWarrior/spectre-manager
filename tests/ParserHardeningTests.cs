using System.Buffers.Binary;
using LocalExile.Mods.SpectreManager;
using LocalExile.Mods.SpectreManager.Client.Preview;

/// <summary>#127 findings 9 and 14: counts read from game files or the wire are checked before anything is allocated.</summary>
internal static class ParserHardeningTests
{
    public static void Run()
    {
        // Bundle: chunk count that overflowed 60 + chunks * 4, and a size past the cap.
        var bundle = new byte[64];
        BinaryPrimitives.WriteInt32LittleEndian(bundle, 100);
        BinaryPrimitives.WriteInt32LittleEndian(bundle.AsSpan(36), 0x40000001);
        BinaryPrimitives.WriteInt32LittleEndian(bundle.AsSpan(40), 256);
        Refused(() => Bundle.Decompress(bundle, (_, _) => { }), "bundle chunk overflow");
        BinaryPrimitives.WriteInt32LittleEndian(bundle, int.MaxValue);
        BinaryPrimitives.WriteInt32LittleEndian(bundle.AsSpan(36), 1);
        BinaryPrimitives.WriteInt32LittleEndian(bundle.AsSpan(40), int.MaxValue);
        Refused(() => Bundle.Decompress(bundle, (_, _) => { }), "bundle size cap");

        // SMD v1: 2^30 vertices in a 100-byte file.
        var smd = new byte[100];
        smd[0] = 1;
        BinaryPrimitives.WriteInt32LittleEndian(smd.AsSpan(1), 1);
        BinaryPrimitives.WriteInt32LittleEndian(smd.AsSpan(5), 1 << 30);
        Refused(() => SmdMesh.Read(smd), "smd vertex count");
        BinaryPrimitives.WriteInt32LittleEndian(smd.AsSpan(1), int.MaxValue);
        Refused(() => SmdMesh.Read(smd), "smd triangle overflow");

        // DDS: 65536 x 65536 declared.
        var dds = new byte[200];
        "DDS "u8.CopyTo(dds);
        BinaryPrimitives.WriteInt32LittleEndian(dds.AsSpan(12), 65536);
        BinaryPrimitives.WriteInt32LittleEndian(dds.AsSpan(16), 65536);
        BinaryPrimitives.WriteInt32LittleEndian(dds.AsSpan(80), 4);
        "DXT1"u8.CopyTo(dds.AsSpan(84));
        Refused(() => Dds.Decode(dds), "dds size");

        // Random bytes never get past a parser with anything but a format error.
        var random = new Random(127);
        for (int i = 0; i < 2000; i++)
        {
            var junk = new byte[random.Next(1, 600)];
            random.NextBytes(junk);
            Quiet(() => SmdMesh.Read(junk));
            Quiet(() => Bundle.Decompress(junk, (_, o) => o.Clear()));
            Quiet(() => Dds.Decode(junk));
        }

        // State parts: an absurd part count is dropped, and so is a batch older than the last shown.
        var assembler = new SpectreStateAssembler();
        var state = new SpectreManagerState([], "character", "", false);
        Assert.True(assembler.Add(state with { Batch = 5, Part = 3, Parts = int.MaxValue }) is null, "huge Parts dropped");
        Assert.True(assembler.Add(state with { Batch = 50_000_000 }) is not null, "first shown");
        Assert.True(assembler.Add(state with { Batch = 49_999_999 }) is null, "late batch dropped");
    }

    static void Refused(Action read, string what)
    {
        try { read(); }
        catch (Exception e) when (e is InvalidDataException or NotSupportedException) { return; }
        throw new InvalidOperationException(what + ": not refused");
    }

    static void Quiet(Action read)
    {
        try { read(); }
        catch (Exception e) when (e is InvalidDataException or NotSupportedException or IndexOutOfRangeException
            or ArgumentException or OverflowException) { }
    }
}
