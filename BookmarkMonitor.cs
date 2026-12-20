using System.Buffers.Binary;

namespace LastRecodeDoc;

internal sealed class BookmarkMonitor
{
    private const int Offset = 0x1B130;
    private const int Capacity = 160;
    private const int Stride = 8;
    private readonly HashSet<uint> _previous = new();
    private nint? _campaign;
    private bool _unavailable;

    internal static CampaignBlock? Read(nint module, uint size, Func<nint, byte[], int, bool> read) =>
        CampaignBlock.Read(module, size, read, Offset, Capacity * Stride);

    internal void Reset()
    {
        _campaign = null;
        _previous.Clear();
        _unavailable = false;
    }

    internal void Observe(CampaignBlock? sample, Action<string> log)
    {
        if (sample is not { } block)
        {
            if (!_unavailable) log("Bookmarks unavailable; continuing inventory logging.");
            _unavailable = true;
            _campaign = null;
            return;
        }

        _unavailable = false;
        var current = new HashSet<uint>();
        for (int slot = 0; slot < Capacity; slot++)
        {
            var record = block.Bytes.AsSpan(slot * Stride, Stride);
            uint id = BinaryPrimitives.ReadUInt32LittleEndian(record);
            if (id == uint.MaxValue) break;
            // Insertion shifts existing records. Only a new ID represents a grant.
            if (current.Add(id) && _campaign == block.Campaign && !_previous.Contains(id))
            {
                uint status = BinaryPrimitives.ReadUInt32LittleEndian(record[4..]);
                string name = id == 4 ? "Peaceful Leading Freedom " : "";
                log($"Acquired Bookmark: {name}(ID {id}, status 0x{status:X8})");
            }
        }
        _previous.Clear();
        _previous.UnionWith(current);
        _campaign = block.Campaign;
    }
}
