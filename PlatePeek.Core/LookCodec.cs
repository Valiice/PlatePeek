namespace PlatePeek.Core;

public sealed record LookGear(IReadOnlyList<GearPiece> Pieces, ushort Glasses0, ushort Glasses1, byte ClassJobId);

public static class LookCodec
{
    private const int PortraitLength = 58;

    // The gear rides behind the portrait bytes, where releases without gear support ignore it.
    public static string Encode(PlateSnapshot s)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write(Convert.FromBase64String(PortraitPresetCodec.Encode(s.Portrait)));
        writer.Write((byte)s.Gear.Count);
        foreach (var piece in s.Gear)
        {
            writer.Write(piece.ItemId);
            writer.Write(piece.Stain0);
            writer.Write(piece.Stain1);
        }
        writer.Write(s.Glasses0);
        writer.Write(s.Glasses1);
        writer.Write(s.GearClassJobId);
        writer.Flush();

        return PlateDesignCodec.Encode(DesignSnapshot.FromPlate(s)) + "." + Convert.ToBase64String(stream.ToArray());
    }

    private static LookGear? DecodeGear(string portraitPart)
    {
        var raw = Convert.FromBase64String(portraitPart);
        if (raw.Length <= PortraitLength || raw.Length != PortraitLength + 1 + (raw[PortraitLength] * 6) + 5)
            return null;

        using var reader = new BinaryReader(new MemoryStream(raw, PortraitLength, raw.Length - PortraitLength));
        var pieces = new GearPiece[reader.ReadByte()];
        for (var i = 0; i < pieces.Length; i++)
            pieces[i] = new GearPiece { ItemId = reader.ReadUInt32(), Stain0 = reader.ReadByte(), Stain1 = reader.ReadByte() };
        return new LookGear(pieces, reader.ReadUInt16(), reader.ReadUInt16(), reader.ReadByte());
    }

    public static (DesignSnapshot? Design, PortraitSnapshot? Portrait, LookGear? Gear)? Decode(string? input)
    {
        if (string.IsNullOrWhiteSpace(input))
            return null;

        var parts = input.Trim().Split('.', 2);
        var design = PlateDesignCodec.Decode(parts[0]);
        var portrait = PortraitPresetCodec.Decode(parts.Length > 1 ? parts[1] : parts[0]);
        var gear = portrait != null && parts.Length > 1 ? DecodeGear(parts[1]) : null;
        return design == null && portrait == null ? null : (design, portrait, gear);
    }

    public static PlateSnapshot ToSnapshot(DesignSnapshot? design, PortraitSnapshot? portrait, LookGear? gear = null) => new()
    {
        Name = "Pasted look",
        ContentId = ulong.MaxValue,
        BasePlate = design?.BasePlate ?? 0,
        TopBorder = design?.TopBorder ?? 0,
        BottomBorder = design?.BottomBorder ?? 0,
        InvertPortraitPlacement = design?.InvertPortraitPlacement ?? false,
        Decorations = design?.Decorations ?? [],
        Portrait = portrait ?? new PortraitSnapshot(),
        Gear = gear?.Pieces ?? [],
        Glasses0 = gear?.Glasses0 ?? 0,
        Glasses1 = gear?.Glasses1 ?? 0,
        GearClassJobId = gear?.ClassJobId ?? 0,
        CapturedAt = DateTimeOffset.UtcNow,
    };
}
