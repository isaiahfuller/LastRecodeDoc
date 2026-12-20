using System;
using System.Buffers.Binary;
using System.Runtime.InteropServices;

namespace LastRecodeDoc;

/// <summary>
/// Windows x64 Volume 1 memory access. Only F9 writes the three party masks.
/// No process handle needs to be opened, and no native memory is directly dereferenced.
/// </summary>
public sealed class VolumeOneMemory
{
    public const int SlotCount = 90;
    public const int ItemsOffset = 0x16A0;
    public const int EquipmentOffset = 0x4EE0;
    public const int ItemsLength = SlotCount * 4;
    public const int EquipmentLength = SlotCount * 16;

    private const string ModuleName = "hackGU_vol1.dll";
    private const int SignatureLength = 15;
    private const int ChunkSize = 64 * 1024;
    private const long ScanRetryMilliseconds = 30_000;
    private static readonly nint CurrentProcess = new(-1); // Windows pseudo-handle; never close.
    private readonly object _gate = new();
    private nint _moduleBase;
    private uint _moduleSize;
    private nint _instruction;
    private nint _pointerSlot;
    private byte[]? _resolvedInstruction;
    private long _nextScan;
    private string _scanStatus = "Volume 1 signature has not been resolved.";

    /// <summary>
    /// Returns the dereferenced CT main2 base (not the address of the first item),
    /// 90 four-byte item records and 90 sixteen-byte equipment records.
    /// Equipment class is at record+0; its ID is at record+4.
    /// On failure the base is zero and both arrays are empty. Status strings are
    /// stable for log deduplication. Call again to retry after loading/unloading.
    /// A snapshot is best-effort, not atomic with respect to the game's own writes.
    /// </summary>
    public bool TryRead(out nint inventoryBase, out byte[] items, out byte[] equipment, out string status)
    {
        inventoryBase = 0;
        items = Array.Empty<byte>();
        equipment = Array.Empty<byte>();
        if (!OperatingSystem.IsWindows() || IntPtr.Size != 8)
        {
            status = "Volume 1 inventory requires Windows x64.";
            return false;
        }

        lock (_gate)
        {
            // Borrow the handle; only the game should control the volume's lifetime.
            nint module = GetModuleHandle(ModuleName);
            if (module == 0)
            {
                Reset();
                status = "Volume 1 module is not loaded.";
                return false;
            }

            if (!GetModuleInformation(CurrentProcess, module, out ModuleInformation info,
                    (uint)Marshal.SizeOf<ModuleInformation>()) || info.SizeOfImage < SignatureLength)
            {
                status = "Volume 1 module information is unavailable.";
                return false;
            }

            if (_moduleBase != info.BaseOfDll || _moduleSize != info.SizeOfImage)
            {
                Reset();
                _moduleBase = info.BaseOfDll;
                _moduleSize = info.SizeOfImage;
            }

            // Only validate the cached 15-byte instruction, not the full image.
            // A failed inventory/pointer read does not trigger another scan.
            if (_instruction != 0)
            {
                byte[] instruction = new byte[SignatureLength];
                if (!Read(_instruction, instruction, instruction.Length))
                {
                    status = "Volume 1 cached instruction is unreadable.";
                    return false;
                }
                if (!instruction.AsSpan().SequenceEqual(_resolvedInstruction))
                {
                    _instruction = 0;
                    _pointerSlot = 0;
                    _resolvedInstruction = null;
                    _nextScan = 0;
                }
            }

            if (_instruction == 0)
            {
                long now = Environment.TickCount64;
                if (now < _nextScan)
                {
                    status = _scanStatus;
                    return false;
                }
                // Negative results are throttled too, so unsupported builds
                // never cause a full-module scan on every polling tick. Periodic
                // retry also handles an unload/reload at the same base between calls.
                _nextScan = now + ScanRetryMilliseconds;
                if (!Resolve(info, out _scanStatus))
                {
                    status = _scanStatus;
                    return false;
                }
            }

            byte[] pointer = new byte[8];
            if (!Read(_pointerSlot, pointer, pointer.Length))
            {
                status = "Volume 1 inventory pointer is unreadable.";
                return false;
            }
            long address = BinaryPrimitives.ReadInt64LittleEndian(pointer);
            if (address <= 0)
            {
                status = "Volume 1 inventory is not initialized.";
                return false;
            }
            if (address > long.MaxValue - EquipmentOffset - EquipmentLength)
            {
                status = "Volume 1 inventory address is invalid.";
                return false;
            }

            byte[] itemSnapshot = new byte[ItemsLength];
            byte[] equipmentSnapshot = new byte[EquipmentLength];
            if (!Read((nint)(address + ItemsOffset), itemSnapshot, itemSnapshot.Length) ||
                !Read((nint)(address + EquipmentOffset), equipmentSnapshot, equipmentSnapshot.Length))
            {
                status = "Volume 1 inventory blocks are unreadable.";
                return false;
            }

            // Reject a snapshot if the game switched volumes or changed the pointer.
            if (GetModuleHandle(ModuleName) != module || !Read(_pointerSlot, pointer, pointer.Length) ||
                BinaryPrimitives.ReadInt64LittleEndian(pointer) != address)
            {
                status = "Volume 1 inventory changed during the read.";
                return false;
            }

            // Initialized empty slots use ID FFFF, not zero (a valid weapon ID).
            if (!itemSnapshot.AsSpan().ContainsAnyExcept((byte)0) &&
                !equipmentSnapshot.AsSpan().ContainsAnyExcept((byte)0))
            {
                status = "Volume 1 inventory is not initialized.";
                return false;
            }

            inventoryBase = (nint)address;
            items = itemSnapshot;
            equipment = equipmentSnapshot;
            status = "Volume 1 inventory ready.";
            return true;
        }
    }

    // Called after a successful inventory read has established the Volume 1 module.
    internal StorySnapshot? ReadStory()
    {
        lock (_gate)
        {
            if (_moduleBase == 0 || GetModuleHandle(ModuleName) != _moduleBase) return null;
            var snapshot = StoryMonitor.Read(_moduleBase, _moduleSize, Read);
            return GetModuleHandle(ModuleName) == _moduleBase ? snapshot : null;
        }
    }

    internal CampaignBlock? ReadBookmarks()
    {
        lock (_gate)
        {
            if (_moduleBase == 0 || GetModuleHandle(ModuleName) != _moduleBase) return null;
            var block = BookmarkMonitor.Read(_moduleBase, _moduleSize, Read);
            return GetModuleHandle(ModuleName) == _moduleBase ? block : null;
        }
    }

    // F9 also works before inventory logging starts, without a signature scan.
    internal PartySnapshot? ReadParty()
    {
        if (!OperatingSystem.IsWindows() || IntPtr.Size != 8) return null;
        nint module = GetModuleHandle(ModuleName);
        if (module == 0 || !GetModuleInformation(CurrentProcess, module, out ModuleInformation info,
                (uint)Marshal.SizeOf<ModuleInformation>())) return null;
        var snapshot = PartyMonitor.Read(module, info.SizeOfImage, Read);
        return GetModuleHandle(ModuleName) == module ? snapshot : null;
    }

    internal void EnableParty(Action<string> log)
    {
        PartyMonitor.EnableAll(ReadParty, (address, bytes) =>
            WriteProcessMemory(CurrentProcess, address, bytes, (nuint)bytes.Length, out nuint written)
            && written == (nuint)bytes.Length, log);
    }

    private bool Resolve(ModuleInformation module, out string status)
    {
        // CT v5.6, Volume 1 main2:
        // 4C 8B 35 ?? ?? ?? ?? 8B B5 ?? ?? ?? ?? C6 85
        // followAddress(match, {{offset=3, rc=true}, 0}) means
        // readPointer(match + 7 + signedDisp32); there is only ONE dereference.
        long start = module.BaseOfDll.ToInt64();
        if (start <= 0 || start > long.MaxValue - module.SizeOfImage)
        {
            status = "Volume 1 module address range is invalid.";
            return false;
        }
        long end = start + module.SizeOfImage;
        long cursor = start;
        int tail = 0;
        int matches = 0;
        long match = 0;
        byte[] chunk = new byte[ChunkSize];
        byte[] window = new byte[ChunkSize + SignatureLength - 1];
        byte[]? matchedInstruction = null;
        while (cursor < end)
        {
            if (VirtualQuery((nint)cursor, out MemoryBasicInformation region,
                    (nuint)Marshal.SizeOf<MemoryBasicInformation>()) == 0 ||
                (ulong)region.RegionSize > long.MaxValue ||
                region.BaseAddress.ToInt64() > long.MaxValue - (long)region.RegionSize)
            {
                status = "Volume 1 signature scan could not query memory.";
                return false;
            }
            long regionEnd = Math.Min(end, region.BaseAddress.ToInt64() + (long)region.RegionSize);
            if (regionEnd <= cursor)
            {
                status = "Volume 1 signature scan found an invalid memory region.";
                return false;
            }
            if (region.State != 0x1000 || !IsReadable(region.Protect))
            {
                // Gaps, guards and execute-only pages must not be dereferenced.
                tail = 0;
                cursor = regionEnd;
                continue;
            }
            while (cursor < regionEnd)
            {
                int count = (int)Math.Min(ChunkSize, regionEnd - cursor);
                if (!Read((nint)cursor, chunk, count))
                {
                    // A partial scan cannot establish signature uniqueness.
                    status = "Volume 1 signature scan could not read memory.";
                    return false;
                }
                Buffer.BlockCopy(chunk, 0, window, tail, count);
                int length = tail + count;
                for (int i = 0; i <= length - SignatureLength; i++)
                {
                    if (window[i] != 0x4C || window[i + 1] != 0x8B || window[i + 2] != 0x35 ||
                        window[i + 7] != 0x8B || window[i + 8] != 0xB5 ||
                        window[i + 13] != 0xC6 || window[i + 14] != 0x85)
                        continue;
                    if (++matches > 1)
                    {
                        status = "Volume 1 main2 signature is ambiguous.";
                        return false;
                    }
                    match = cursor - tail + i;
                    matchedInstruction = window.AsSpan(i, SignatureLength).ToArray();
                }
                tail = Math.Min(SignatureLength - 1, length);
                Buffer.BlockCopy(window, length - tail, window, 0, tail);
                cursor += count;
            }
        }
        if (matches != 1 || matchedInstruction is null)
        {
            status = "Volume 1 main2 signature was not found.";
            return false;
        }
        int displacement = BinaryPrimitives.ReadInt32LittleEndian(matchedInstruction.AsSpan(3, 4));
        long slot = match + 7 + displacement;
        if (slot < start || slot > end - 8)
        {
            status = "Volume 1 main2 pointer slot is outside the module.";
            return false;
        }
        _instruction = (nint)match;
        _pointerSlot = (nint)slot;
        _resolvedInstruction = matchedInstruction;
        status = "Volume 1 main2 signature resolved.";
        return true;
    }

    private void Reset()
    {
        _moduleBase = 0;
        _moduleSize = 0;
        _instruction = 0;
        _pointerSlot = 0;
        _resolvedInstruction = null;
        _nextScan = 0;
    }

    private static bool IsReadable(uint protection) =>
        (protection & 0x100) == 0 && // PAGE_GUARD
        (protection & 0xFF) is 0x02 or 0x04 or 0x08 or 0x20 or 0x40 or 0x80;

    private static bool Read(nint address, byte[] destination, int length) =>
        address > 0 && ReadProcessMemory(CurrentProcess, address, destination, (nuint)length,
            out nuint bytesRead) && bytesRead == (nuint)length;

    [StructLayout(LayoutKind.Sequential)]
    private struct ModuleInformation
    {
        public nint BaseOfDll;
        public uint SizeOfImage;
        public nint EntryPoint;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryBasicInformation
    {
        public nint BaseAddress;
        public nint AllocationBase;
        public uint AllocationProtect;
        public nuint RegionSize;
        public uint State;
        public uint Protect;
        public uint Type;
    }

    [DllImport("kernel32.dll", EntryPoint = "GetModuleHandleW", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern nint GetModuleHandle(string moduleName);

    [DllImport("kernel32.dll", EntryPoint = "K32GetModuleInformation", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetModuleInformation(nint process, nint module,
        out ModuleInformation information, uint size);

    [DllImport("kernel32.dll", ExactSpelling = true)]
    private static extern nuint VirtualQuery(nint address, out MemoryBasicInformation information, nuint size);

    [DllImport("kernel32.dll", ExactSpelling = true, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ReadProcessMemory(nint process, nint address, [Out] byte[] buffer,
        nuint size, out nuint bytesRead);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool WriteProcessMemory(nint process, nint address, [In] byte[] buffer,
        nuint size, out nuint bytesWritten);

}
