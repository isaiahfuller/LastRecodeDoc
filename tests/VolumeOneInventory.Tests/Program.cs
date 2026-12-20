using System.Buffers.Binary;
using LastRecodeDoc;

var tests = new (string Name, Action Run)[]
{
    ("Logging requires a focused F8 press and stops on demand", ManualStart),
    ("F9 requires a new focused press", SnapshotKey),
    ("Party reads validate S and decode all three masks", PartyReads),
    ("F9 clears Busy and sets Extra and Online only for named slots", PartyWrites),
    ("Party dump includes every bit and leaves change tracking intact", PartyLogging),
    ("Story reads dereference S and reject pointer changes", StoryReads),
    ("Story monitor reports baselines, changes and recovery", StoryChanges),
    ("Story names respect stack boundaries and skipped event IDs", StoryNames),
    ("Bookmarks stop at the first blank or 160 records", BookmarkReads),
    ("Bookmark grants ignore shifts, status changes and new baselines", BookmarkChanges),
    ("Unchanged baseline has no gains", Baseline),
    ("New keys and positive quantity deltas are gains", PositiveGains),
    ("Gains sort by category then numeric ID", SortedGains),
    ("Removals and decreases never produce gains", Removals),
    ("Equipment category is part of item identity", CategoryIdentity),
    ("Empty entries and zero-count stacks are ignored", EmptyEntries),
    ("Split item stacks and duplicate equipment aggregate", SplitStacks),
    ("Equipment reads category +0 and little-endian ID +4", EquipmentLayout),
    ("ID zero remains valid in every category", ZeroIds),
    ("Stack rearrangement has no gains; added stack counts its delta", StackDiff),
    ("Known labels depend on category", KnownLabels),
    ("Unknown labels preserve category and numeric ID", UnknownLabels),
};

var failures = 0;
foreach (var (name, run) in tests)
{
    try
    {
        run();
        Console.WriteLine($"PASS {name}");
    }
    catch (Exception exception)
    {
        failures++;
        Console.Error.WriteLine($"FAIL {name}: {exception.Message}");
    }
}
Console.WriteLine($"{tests.Length - failures}/{tests.Length} tests passed.");
return failures == 0 ? 0 : 1;

static void SnapshotKey()
{
    var key = new FocusedKey();
    Equal(false, key.Pressed(true, false));
    Equal(false, key.Pressed(false, true));
    Equal(false, key.Pressed(true, true));
    Equal(false, key.Pressed(true, false));
    Equal(true, key.Pressed(true, true));
    Equal(false, key.Pressed(true, true));
    Equal(false, key.Pressed(true, false));
    Equal(true, key.Pressed(true, true));
}

static void PartyReads()
{
    const int module = 0x100000, campaign = 0x200000;
    int pointerReads = 0;
    bool Read(nint address, byte[] bytes, int length)
    {
        if (address == module + 0xF7BCB0)
        {
            BinaryPrimitives.WriteInt64LittleEndian(bytes, ++pointerReads == 4 ? 0 : campaign);
            return true;
        }
        Equal((nint)(campaign + 0x16FA8), address);
        Equal(24, length);
        bytes[0] = 1;
        bytes[9] = 2;
        bytes[23] = 0x80;
        return true;
    }
    Equal<PartySnapshot?>(new PartySnapshot(campaign, 1, 512, 1UL << 63),
        PartyMonitor.Read(module, 0xF7BCB8, Read));
    Equal<PartySnapshot?>(null, PartyMonitor.Read(module, 0xF7BCB8, Read));
}

static void PartyWrites()
{
    // Haseo through Pirosi (00–06), IYOTEN (13), Asta (14), in hex.
    const ulong named = 0x0018007FUL;
    var before = new PartySnapshot(0x200000, 0x8000000000020000UL, ulong.MaxValue, 0x110000000UL);
    var enabled = new PartySnapshot(before.Campaign, before.Extra | named, ~named, before.Online | named);
    var log = new List<string>();
    int writes = 0;
    bool Write(nint address, byte[] bytes)
    {
        Equal((nint)0x216FA8, address);
        Equal(24, bytes.Length);
        Equal(enabled.Extra, BinaryPrimitives.ReadUInt64LittleEndian(bytes));
        Equal(enabled.Busy, BinaryPrimitives.ReadUInt64LittleEndian(bytes.AsSpan(8)));
        Equal(enabled.Online, BinaryPrimitives.ReadUInt64LittleEndian(bytes.AsSpan(16)));
        writes++;
        return true;
    }
    PartyMonitor.EnableAll(() => null, Write, log.Add);
    Equal(0, writes);
    PartyMonitor.EnableAll(() => before, (_, _) => false, log.Add);
    True(log[^1].Contains("failed"), "Failed write not reported");
    PartyMonitor.EnableAll(() => before, Write, log.Add);
    True(log[2].Contains("unavailable on readback"), "Readback mismatch ignored");
    log.Clear();
    PartyMonitor.EnableAll(() => writes == 1 ? before : enabled, Write, log.Add);
    Equal(2, writes);
    True(log[0].Contains("(verified)"), "Missing verification");
    Equal(66, log.Count);
}

static void PartyLogging()
{
    var monitor = new PartyMonitor();
    var log = new List<string>();
    var first = new PartySnapshot(1, 0, 16, 0);
    var second = new PartySnapshot(1, 1, 0, 1UL << 63);
    monitor.Observe(first, log.Add);
    monitor.Observe(first, log.Add);
    Equal(1, log.Count);
    log.Clear();
    PartyMonitor.Dump(second, log.Add);
    Equal(65, log.Count);
    True(log[0].Contains("Online (+0x16FB8)=8000000000000000"), "Missing raw mask");
    Equal("Party bit 0x00 Haseo: Extra=1 Busy=0 Online=0", log[1]);
    Equal("Party bit 0x11: Extra=0 Busy=0 Online=0", log[18]);
    Equal("Party bit 0x3F: Extra=0 Busy=0 Online=1", log[64]);
    log.Clear();
    monitor.Observe(second, log.Add);
    Equal(3, log.Count);
    Equal("Party Busy bit 0x04 Silabus: 1 -> 0", log[1]);
    Equal("Party Online bit 0x3F: 0 -> 1", log[2]);
    monitor.Observe(first with { Campaign = 2 }, log.Add);
    Equal(4, log.Count);
    monitor.Observe(null, log.Add);
    monitor.Observe(null, log.Add);
    monitor.Observe(first, log.Add);
    Equal(6, log.Count);
}

static void BookmarkReads()
{
    const int module = 0x10000000, campaign = 0x279E96C0;
    var bytes = new byte[160 * 8];
    bool Read(nint address, byte[] buffer, int length)
    {
        if (address == module + 0xF7BCB0)
            BinaryPrimitives.WriteInt64LittleEndian(buffer, campaign);
        else
        {
            Equal((nint)0x27A047F0, address);
            Equal(0x500, length);
            bytes.CopyTo(buffer, 0);
        }
        return true;
    }
    var monitor = new BookmarkMonitor();
    var logs = new List<string>();
    void Poll() => monitor.Observe(BookmarkMonitor.Read(module, 0x1000000, Read), logs.Add);
    Array.Fill(bytes, byte.MaxValue);
    Poll();
    BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(8), 42);
    Poll();
    Equal(0, logs.Count);
    for (uint i = 0; i < 160; i++)
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan((int)i * 8), i);
    Poll();
    Equal(160, logs.Count);
    Equal(true, logs[^1].Contains("ID 159,"));
}

static void BookmarkChanges()
{
    var monitor = new BookmarkMonitor();
    var logs = new List<string>();
    var bytes = new byte[160 * 8];
    Array.Fill(bytes, byte.MaxValue);
    void Poll(int campaign = 1) => monitor.Observe(new CampaignBlock(campaign, bytes), logs.Add);
    BinaryPrimitives.WriteUInt32LittleEndian(bytes, 4);
    Poll();
    BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(4), 1);
    Poll();
    Array.Copy(bytes, 0, bytes, 8, 8);
    BinaryPrimitives.WriteUInt32LittleEndian(bytes, 0x13);
    BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(4), 0);
    Poll();
    Equal(1, logs.Count);
    Equal("Acquired Bookmark: (ID 19, status 0x00000000)", logs[0]);
    bytes[0] = 20;
    Poll(2);
    monitor.Reset();
    bytes[0] = 21;
    Poll(2);
    monitor.Observe(null, logs.Add);
    monitor.Observe(null, logs.Add);
    bytes[0] = 22;
    Poll(2);
    Equal(2, logs.Count);
    Equal(true, logs[1].Contains("unavailable"));
}

static void Baseline()
{
    var baseline = new Dictionary<ItemKey, int> { [new(3, 7)] = 10, [new(0, 2)] = 1 };
    Equal(0, VolumeOneInventory.Gains(baseline, new(baseline)).Count());
    Equal(0, VolumeOneInventory.Gains(new(), new()).Count());
}

static void PositiveGains()
{
    var previous = new Dictionary<ItemKey, int> { [new(3, 7)] = 2, [new(0, 1)] = 1 };
    var current = new Dictionary<ItemKey, int> { [new(3, 7)] = 5, [new(0, 1)] = 1, [new(2, 9)] = 2 };
    var gains = VolumeOneInventory.Gains(previous, current).ToArray();
    Equal(2, gains.Length);
    Equal((new ItemKey(2, 9), 2), gains[0]);
    Equal((new ItemKey(3, 7), 3), gains[1]);
    Equal(2, previous[new(3, 7)]);
    Equal(5, current[new(3, 7)]);
}

static void SortedGains()
{
    var current = new Dictionary<ItemKey, int>
    {
        [new(3, 12)] = 1, [new(1, 9)] = 1, [new(0, 12)] = 1,
        [new(3, 2)] = 1, [new(2, 1)] = 1, [new(0, 2)] = 1,
    };
    var expected = new[] { new ItemKey(0, 2), new ItemKey(0, 12), new ItemKey(1, 9), new ItemKey(2, 1), new ItemKey(3, 2), new ItemKey(3, 12) };
    var actual = VolumeOneInventory.Gains(new(), current).Select(gain => gain.Key).ToArray();
    True(expected.SequenceEqual(actual), "Gains are not ordered by category then numeric ID.");
}

static void Removals()
{
    var previous = new Dictionary<ItemKey, int> { [new(0, 1)] = 1, [new(3, 7)] = 10 };
    Equal(0, VolumeOneInventory.Gains(previous, new()).Count());
    Equal(0, VolumeOneInventory.Gains(previous, new() { [new(3, 7)] = 4 }).Count());
}

static void CategoryIdentity()
{
    var keys = new[] { new ItemKey(0, 1), new ItemKey(1, 1), new ItemKey(2, 1), new ItemKey(3, 1) };
    Equal(4, keys.Distinct().Count());
    Equal(new ItemKey(0, 1), new ItemKey(0, 1));
}

static void EmptyEntries()
{
    var (items, equipment) = EmptyBlocks();
    Equal(0, VolumeOneInventory.Decode(items, equipment).Count);
    PutItem(items, 0, 42, 0);
    PutItem(items, 1, ushort.MaxValue, 99);
    PutEquipment(equipment, 0, 3, 42);
    PutEquipment(equipment, 1, byte.MaxValue, 42);
    Equal(0, VolumeOneInventory.Decode(items, equipment).Count);
}

static void SplitStacks()
{
    var (items, equipment) = EmptyBlocks();
    PutItem(items, 0, 0x1234, 3);
    PutItem(items, 17, 0x1234, 7);
    PutItem(items, 89, 0x2345, 255);
    PutEquipment(equipment, 1, 1, 42);
    PutEquipment(equipment, 89, 1, 42);
    var decoded = VolumeOneInventory.Decode(items, equipment);
    Equal(3, decoded.Count);
    Equal(10, decoded[new(3, 0x1234)]);
    Equal(255, decoded[new(3, 0x2345)]);
    Equal(2, decoded[new(1, 42)]);
}

static void EquipmentLayout()
{
    var (items, equipment) = EmptyBlocks();
    for (byte category = 0; category < 3; category++)
    {
        PutEquipment(equipment, category, category, 0x1234);
        equipment[category * 16 + 2] = 0x99;
        equipment[category * 16 + 3] = 0x88;
        equipment[category * 16 + 6] = 0x77;
    }
    var decoded = VolumeOneInventory.Decode(items, equipment);
    Equal(3, decoded.Count);
    for (byte category = 0; category < 3; category++)
        Equal(1, decoded[new(category, 0x1234)]);
}

static void ZeroIds()
{
    var (items, equipment) = EmptyBlocks();
    PutItem(items, 0, 0, 2);
    for (byte category = 0; category < 3; category++)
        PutEquipment(equipment, category, category, 0);
    var decoded = VolumeOneInventory.Decode(items, equipment);
    Equal(4, decoded.Count);
    Equal(2, decoded[new(3, 0)]);
    for (byte category = 0; category < 3; category++)
        Equal(1, decoded[new(category, 0)]);
}

static void StackDiff()
{
    var (items, equipment) = EmptyBlocks();
    PutItem(items, 0, 7, 10);
    var previous = VolumeOneInventory.Decode(items, equipment);
    PutItem(items, 0, 7, 4);
    PutItem(items, 89, 7, 6);
    var rearranged = VolumeOneInventory.Decode(items, equipment);
    Equal(0, VolumeOneInventory.Gains(previous, rearranged).Count());
    PutItem(items, 1, 7, 3);
    var gained = VolumeOneInventory.Gains(previous, VolumeOneInventory.Decode(items, equipment)).Single();
    Equal((new ItemKey(3, 7), 3), gained);
    PutItem(items, 89, ushort.MaxValue, 0);
    Equal(0, VolumeOneInventory.Gains(previous, VolumeOneInventory.Decode(items, equipment)).Count());
}

static void StoryReads()
{
    const int module = 0x100000, campaign = 0x200000;
    int pointerReads = 0;
    bool Read(nint address, byte[] bytes, int length)
    {
        if (address == module + 0xF7BCB0)
        {
            BinaryPrimitives.WriteInt64LittleEndian(bytes, ++pointerReads == 4 ? 0 : campaign);
            return true;
        }
        Equal(17, length);
        Equal((nint)(campaign + 0x1C1C8), address);
        bytes[0x10] = 8;
        return true;
    }
    var sample = StoryMonitor.Read(module, 0x1000000, Read);
    Equal(new StorySnapshot(campaign, new(0, 8)), sample!.Value);
    Equal(true, StoryMonitor.Read(module, 0x1000000, Read) is null);
    Equal(true, StoryMonitor.Read(module, 0x100, Read) is null);
    Equal(true, StoryMonitor.Read(module, 0x1000000, (_, _, _) => false) is null);
}

static void StoryNames()
{
    Equal("Stack 0x00 — Event 0x01: New Game cinematic", StoryEvents.Format(new(0, 1)));
    Equal("Stack 0x01 — Event 0x00: New Stack Loading", StoryEvents.Format(new(1, 0)));
    Equal("Stack 0x01 — Event 0x01: Terror of Death cinematic", StoryEvents.Format(new(1, 1)));
    Equal("Stack 0x02 — Event 0x05: Gaspard & Silabus cutscene", StoryEvents.Format(new(2, 5)));
    Equal("Stack 0x02 — Event 0x0D", StoryEvents.Format(new(2, 0x0D)));
    Equal("Stack 0x02 — Event 0x0F: Have you heard about Tri-Edge cutscene", StoryEvents.Format(new(2, 0x0F)));
    Equal("Stack 0x22 — Event 0x00: Game Beat", StoryEvents.Format(new(0x22, 0)));
    Equal("Stack 0xFF — Event 0x01", StoryEvents.Format(new(0xFF, 1)));
}

static void StoryChanges()
{
    var monitor = new StoryMonitor();
    var lines = new List<string>();
    var initial = new StorySnapshot(1, new(0, 8));
    monitor.Observe(initial, lines.Add);
    monitor.Observe(initial, lines.Add);
    Equal(1, lines.Count);
    Equal("Story Stack 0x00 — Event 0x08: Temple PK scene plays out", lines[0]);
    var next = initial with { Story = new(1, 1) };
    monitor.Observe(next, lines.Add);
    Equal(2, lines.Count);
    Equal("Story Stack 0x01 — Event 0x01: Terror of Death cinematic", lines[1]);
    monitor.Observe(next with { Campaign = 2 }, lines.Add);
    Equal(3, lines.Count);
    monitor.Observe(null, lines.Add);
    monitor.Observe(null, lines.Add);
    Equal(4, lines.Count);
    monitor.Observe(next, lines.Add);
    Equal(5, lines.Count);
    monitor.Reset();
    monitor.Observe(next, lines.Add);
    Equal(6, lines.Count);
}

static void ManualStart()
{
    var toggle = new LoggingSwitch();
    bool Poll(long now, bool down, bool focused = true) => toggle.ShouldRead(focused, down, now, 250);
    Equal(false, Poll(0, true)); // Key held across startup.
    Equal(false, Poll(100, false));
    Equal(false, Poll(200, true, false));
    Equal(false, Poll(300, true)); // Returning to game with the key held.
    Equal(false, Poll(400, false));
    Equal(true, Poll(500, true));
    Equal(false, Poll(550, true));
    Equal(true, Poll(750, false));
    Equal(false, Poll(800, true));
    Equal(false, Poll(1100, false));
    Equal(true, Poll(1200, true));
    toggle.Stop(); // Failed read.
    Equal(false, Poll(1500, true));
    Equal(false, Poll(1600, false));
    Equal(true, Poll(1700, true));
}

static void KnownLabels()
{
    var expected = new[] { "Weapon: Gai Gu", "Armor: Gear", "Accessory: Bracelet", "Item: Health Drink" };
    for (byte category = 0; category < 4; category++)
        Equal(expected[category], new ItemKey(category, 0).Label);
}

static void UnknownLabels()
{
    var kinds = new[] { "Weapon", "Armor", "Accessory", "Item" };
    for (byte category = 0; category < 4; category++)
        Equal($"{kinds[category]}: Unknown (ID 65534)", new ItemKey(category, 0xFFFE).ToString());
    Equal("Category 7: Unknown (ID 500)", new ItemKey(7, 500).ToString());
}

static (byte[] Items, byte[] Equipment) EmptyBlocks()
{
    var items = new byte[90 * 4];
    var equipment = new byte[90 * 16];
    for (var slot = 0; slot < 90; slot++)
    {
        PutItem(items, slot, ushort.MaxValue, 0);
        PutEquipment(equipment, slot, 0, ushort.MaxValue);
    }
    return (items, equipment);
}

static void PutItem(byte[] items, int slot, ushort id, byte quantity)
{
    BinaryPrimitives.WriteUInt16LittleEndian(items.AsSpan(slot * 4, 2), id);
    items[slot * 4 + 2] = quantity;
    items[slot * 4 + 3] = 0xA5; // Position is deliberately unrelated to quantity.
}

static void PutEquipment(byte[] equipment, int slot, byte category, ushort id)
{
    equipment[slot * 16] = category;
    BinaryPrimitives.WriteUInt16LittleEndian(equipment.AsSpan(slot * 16 + 4, 2), id);
}

static void Equal<T>(T expected, T actual)
{
    if (!EqualityComparer<T>.Default.Equals(expected, actual))
        throw new InvalidOperationException($"Expected {expected}; actual {actual}.");
}

static void True(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException(message);
}
