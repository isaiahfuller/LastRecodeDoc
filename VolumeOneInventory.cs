using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Linq;

namespace LastRecodeDoc;

/// <summary>A category-qualified inventory ID; IDs overlap between equipment types and items.</summary>
internal readonly record struct ItemKey(byte Category, ushort Id)
{
    public string Label => VolumeOneNames.Label(Category, Id);
    public override string ToString() => $"{Label} (ID {Id})";
}

/// <summary>Decodes the Volume 1 inventory arrays described by the Last Recode v5.6 CT.</summary>
internal static class VolumeOneInventory
{
    private const int SlotCount = 90;
    private const int ItemStride = 4;
    private const int EquipmentStride = 16;

    /// <summary>
    /// Decodes snapshots starting at main2+0x16A0 (items) and main2+0x4EE0 (equipment).
    /// Equipment instances count individually; enhancements and item positions do not affect identity.
    /// </summary>
    public static Dictionary<ItemKey, int> Decode(byte[] items, byte[] equipment)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(equipment);
        if (items.Length < SlotCount * ItemStride)
            throw new ArgumentException("The item snapshot must contain all 90 four-byte records.", nameof(items));
        if (equipment.Length < SlotCount * EquipmentStride)
            throw new ArgumentException("The equipment snapshot must contain all 90 sixteen-byte records.", nameof(equipment));

        var counts = new Dictionary<ItemKey, int>();
        for (int slot = 0; slot < SlotCount; slot++)
        {
            int offset = slot * ItemStride;
            ushort id = BinaryPrimitives.ReadUInt16LittleEndian(items.AsSpan(offset, 2));
            int quantity = items[offset + 2];
            if (id != ushort.MaxValue && quantity > 0)
                Add(counts, new ItemKey(3, id), quantity);
        }

        for (int slot = 0; slot < SlotCount; slot++)
        {
            int offset = slot * EquipmentStride;
            byte category = equipment[offset];
            ushort id = BinaryPrimitives.ReadUInt16LittleEndian(equipment.AsSpan(offset + 4, 2));
            // The CT marks ID 65535 as empty. ID zero is real equipment, not an empty slot.
            if (category <= 2 && id != ushort.MaxValue)
                Add(counts, new ItemKey(category, id), 1);
        }

        return counts;
    }

    /// <summary>Returns only positive net changes, in stable category/ID order.</summary>
    public static IEnumerable<(ItemKey Key, int Quantity)> Gains(
        Dictionary<ItemKey, int> previous, Dictionary<ItemKey, int> current)
    {
        ArgumentNullException.ThrowIfNull(previous);
        ArgumentNullException.ThrowIfNull(current);
        return current.OrderBy(entry => entry.Key.Category).ThenBy(entry => entry.Key.Id)
            .Select(entry => (Key: entry.Key, Quantity: entry.Value - previous.GetValueOrDefault(entry.Key)))
            .Where(entry => entry.Quantity > 0);
    }

    private static void Add(Dictionary<ItemKey, int> counts, ItemKey key, int quantity)
    {
        counts[key] = counts.GetValueOrDefault(key) + quantity;
    }
}
