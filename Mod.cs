using System.Runtime.InteropServices;
using LastRecodeDoc.Configuration;
using LastRecodeDoc.Template;
using Reloaded.Mod.Interfaces;

namespace LastRecodeDoc;

public class Mod : ModBase
{
    private readonly VolumeOneMemory _memory = new();
    private readonly LoggingSwitch _logging = new();
    private readonly StoryMonitor _story = new();
    private readonly BookmarkMonitor _bookmarks = new();
    private readonly PartyMonitor _party = new();
    private readonly FocusedKey _enablePartyKey = new();
    private const int F9 = 0x78;
    private const int F8 = 0x77;

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int key);

    [DllImport("user32.dll")]
    private static extern nint GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(nint window, out uint processId);
    private readonly object _gate = new();
    private readonly ILogger? _logger;
    private readonly string _prefix = "[LastRecodeDoc]";
    private Timer? _timer;
    private int _intervalMs;
    private string? _status;
    private nint _inventoryBase;
    private Dictionary<ItemKey, int>? _previous;

    // Reloaded constructs a placeholder before StartEx supplies the real context.
    public Mod() { }

    public Mod(ModContext context)
    {
        _logger = context.Logger;
        _prefix = $"[{context.ModConfig.ModId}]";
        ConfigurationUpdated(context.Configuration);
        ReportStatus("Idle. After loading Volume 1, press F8 to log or F9 to enable named party members (writes memory).");
        _timer = new Timer(_ => Poll(), null, Timeout.Infinite, Timeout.Infinite);
        _timer.Change(0, Timeout.Infinite);
    }

    public override void ConfigurationUpdated(Config configuration)
    {
        lock (_gate)
            _intervalMs = Math.Clamp(configuration.PollIntervalMs, 50, 5000);
    }

    private void Poll()
    {
        lock (_gate)
        {
            if (_timer is null) return;
            try
            {
                bool focused = GetWindowThreadProcessId(GetForegroundWindow(), out uint pid) != 0
                    && pid == Environment.ProcessId;
                if (_enablePartyKey.Pressed(focused, focused && GetAsyncKeyState(F9) < 0))
                    _memory.EnableParty(LogVolume);
                bool wasActive = _logging.Active;
                if (!_logging.ShouldRead(focused, focused && GetAsyncKeyState(F8) < 0,
                        Environment.TickCount64, _intervalMs))
                {
                    if (wasActive && !_logging.Active)
                    {
                        _previous = null;
                        ReportStatus("Idle. Press F8 to restart logging.");
                    }
                    return;
                }
                if (!_memory.TryRead(out var inventoryBase, out var items, out var equipment, out var status))
                {
                    _previous = null;
                    _logging.Stop();
                    ReportStatus($"{status} Stopped. Press F8 after loading to retry.");
                    return;
                }

                if (_previous is null || _inventoryBase != inventoryBase)
                {
                    _story.Reset();
                    _bookmarks.Reset();
                    _party.Reset();
                }
                _story.Observe(_memory.ReadStory(), LogVolume);
                _bookmarks.Observe(_memory.ReadBookmarks(), LogVolume);
                _party.Observe(_memory.ReadParty(), LogVolume);
                var current = VolumeOneInventory.Decode(items, equipment);
                var previous = _previous;
                _previous = current;
                if (previous is null || _inventoryBase != inventoryBase)
                {
                    _inventoryBase = inventoryBase;
                    ReportStatus("Watching Volume 1 inventory.");
                    return;
                }

                foreach (var (key, quantity) in VolumeOneInventory.Gains(previous, current))
                    _logger!.WriteLine($"{_prefix} [Vol. 1] Acquired {key} x{quantity}");
            }
            catch (Exception ex)
            {
                _previous = null;
                _logging.Stop();
                ReportStatus($"Logging stopped: {ex.Message}. Press F8 to retry.");
            }
            finally
            {
                // A one-shot timer avoids overlapping reads even when signature lookup is slow.
                _timer?.Change(50, Timeout.Infinite);
            }
        }
    }

    private void LogVolume(string message) => _logger!.WriteLine($"{_prefix} [Vol. 1] {message}");

    private void ReportStatus(string status)
    {
        if (_status == status) return;
        _status = status;
        _logger!.WriteLine($"{_prefix} {status}");
    }

    public override bool CanUnload() => true;

    public override void Unload()
    {
        lock (_gate)
        {
            _timer?.Dispose();
            _timer = null;
            _previous = null;
        }
    }

    public override void Disposing() => Unload();
}
