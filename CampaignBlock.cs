using System.Buffers.Binary;

namespace LastRecodeDoc;

// S is the static campaign pointer, independent of the inventory's main2 pointer.
internal readonly record struct CampaignBlock(nint Campaign, byte[] Bytes)
{
    internal static CampaignBlock? Read(nint module, uint size, Func<nint, byte[], int, bool> read,
        int offset, int length)
    {
        const int slot = 0xF7BCB0;
        if (module <= 0 || size < slot + 8) return null;

        var pointer = new byte[8];
        if (!read(module + slot, pointer, pointer.Length)) return null;
        long address = BinaryPrimitives.ReadInt64LittleEndian(pointer);
        if (address <= 0 || address > long.MaxValue - offset - (length - 1)) return null;

        var bytes = new byte[length];
        if (!read((nint)(address + offset), bytes, length) ||
            !read(module + slot, pointer, pointer.Length) ||
            BinaryPrimitives.ReadInt64LittleEndian(pointer) != address) return null;

        return new((nint)address, bytes);
    }
}
