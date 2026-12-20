using System.Buffers.Binary;
using System.Numerics;

namespace LastRecodeDoc;

internal readonly record struct PartySnapshot(nint Campaign, ulong Extra, ulong Busy, ulong Online);

internal sealed class PartyMonitor
{
    // Confirmed in game: three contiguous 64-bit masks starting at PS2 0xA032D8.
    private const int Length = 3 * sizeof(ulong);
    private const int Offset = 0x16FA8;
    private PartySnapshot? _previous;
    private bool _unavailable;

    // RetroAchievements Party Member Slot 1 (0xA023F4), preserving the note's spellings.
    // IDs match bit indices. Entries marked "Crash" have no character name.
    private static readonly string?[] Names =
    [
        null, "Atoli", "Kuhn", "Pi", "Silabus", "Gaspard", "Piros the 3rd", null,
        null, null, null, null, null, null, null, null,
        null, null, null, "IYOTEN", "Asta", null, null, null,
        null, null, null, null, null, null, null, null
    ];

    internal static PartySnapshot? Read(nint module, uint size, Func<nint, byte[], int, bool> read)
    {
        if (CampaignBlock.Read(module, size, read, Offset, Length) is not { } block) return null;
        var bytes = block.Bytes.AsSpan();
        return new(block.Campaign, BinaryPrimitives.ReadUInt64LittleEndian(bytes),
            BinaryPrimitives.ReadUInt64LittleEndian(bytes[8..]),
            BinaryPrimitives.ReadUInt64LittleEndian(bytes[16..]));
    }

    private static string Label(int bit) => bit < Names.Length && Names[bit] is { } name
        ? $"0x{bit:X2} {name}" : $"0x{bit:X2}";

    private static string Masks(PartySnapshot s) =>
        $"Party masks: Extra (+0x{Offset:X})={s.Extra:X16} Busy (+0x{Offset + 8:X})={s.Busy:X16} Online (+0x{Offset + 16:X})={s.Online:X16}";

    internal static void EnableAll(Func<PartySnapshot?> read, Func<nint, byte[], bool> write, Action<string> log)
    {
        // ReadParty validates the module, address range and campaign pointer before returning.
        if (read() is not { } before)
        {
            log("F9: party unavailable; nothing written.");
            return;
        }
        // Preserve unnamed slots and bits beyond the known roster in each mask.
        ulong named = 0;
        for (int bit = 0; bit < Names.Length; bit++)
            if (Names[bit] is not null) named |= 1UL << bit;

        var masks = new byte[Length];
        BinaryPrimitives.WriteUInt64LittleEndian(masks, before.Extra | named);
        BinaryPrimitives.WriteUInt64LittleEndian(masks.AsSpan(8), before.Busy & ~named);
        BinaryPrimitives.WriteUInt64LittleEndian(masks.AsSpan(16), before.Online | named);
        if (!write(before.Campaign + Offset, masks))
        {
            log("F9: party write failed or was incomplete.");
            return;
        }
        if (read() is not { } after || after.Campaign != before.Campaign)
        {
            log("F9: wrote party masks but could not verify the same campaign.");
            return;
        }
        ulong available = after.Extra & ~after.Busy & after.Online;
        log((available & named) == named
            ? "F9: named party members enabled, not busy and online (verified)."
            : "F9: some named party members were unavailable on readback.");
        Dump(after, log);
    }

    public static void Dump(PartySnapshot? sample, Action<string> log)
    {
        if (sample is not { } s)
        {
            log("Party snapshot unavailable; load a Volume 1 save and retry F9.");
            return;
        }
        log(Masks(s));
        for (int bit = 0; bit < 64; bit++)
            log($"Party bit {Label(bit)}: Extra={s.Extra >> bit & 1} Busy={s.Busy >> bit & 1} Online={s.Online >> bit & 1}");
    }

    public void Reset()
    {
        _previous = null;
        _unavailable = false;
    }

    public void Observe(PartySnapshot? sample, Action<string> log)
    {
        if (sample is not { } current)
        {
            if (!_unavailable) log("Party masks unavailable; continuing other monitors.");
            _unavailable = true;
            _previous = null;
            return;
        }

        _unavailable = false;
        if (_previous is not { } previous || previous.Campaign != current.Campaign)
            log(Masks(current));
        else
        {
            Changes("Extra", previous.Extra, current.Extra, log);
            Changes("Busy", previous.Busy, current.Busy, log);
            Changes("Online", previous.Online, current.Online, log);
        }
        _previous = current;
    }

    private static void Changes(string candidate, ulong before, ulong after, Action<string> log)
    {
        for (ulong changed = before ^ after; changed != 0; changed &= changed - 1)
        {
            int bit = BitOperations.TrailingZeroCount(changed);
            log($"Party {candidate} bit {Label(bit)}: {before >> bit & 1} -> {after >> bit & 1}");
        }
    }
}
