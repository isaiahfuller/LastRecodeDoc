namespace LastRecodeDoc;

internal readonly record struct StoryPair(byte Selector, byte Event);

internal readonly record struct StorySnapshot(nint Campaign, StoryPair Story);

internal sealed class StoryMonitor
{
    private StorySnapshot? _previous;
    private bool _unavailable;

    // See docs/volume-one-ps2-offset-comparison.md. S is independent of main2.
    internal static StorySnapshot? Read(nint module, uint size, Func<nint, byte[], int, bool> read)
    {
        const int stackOffset = 0x1C1C8;
        const int eventOffset = 0x10;
        if (CampaignBlock.Read(module, size, read, stackOffset, eventOffset + 1) is not { } block) return null;
        return new StorySnapshot(block.Campaign, new(block.Bytes[0], block.Bytes[eventOffset]));
    }

    public void Reset()
    {
        _previous = null;
        _unavailable = false;
    }

    public void Observe(StorySnapshot? sample, Action<string> log)
    {
        if (sample is not { } current)
        {
            if (!_unavailable) log("Story event unavailable; continuing inventory logging.");
            _unavailable = true;
            _previous = null;
            return;
        }

        _unavailable = false;
        if (_previous != current)
            log($"Story {StoryEvents.Format(current.Story)}");
        _previous = current;
    }
}
