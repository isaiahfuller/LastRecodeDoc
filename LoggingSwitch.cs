namespace LastRecodeDoc;

internal sealed class FocusedKey
{
    private bool _released;

    public bool Pressed(bool focused, bool down)
    {
        bool pressed = focused && down && _released;
        _released = focused && !down;
        return pressed;
    }

    public void Reset() => _released = false;
}

/// <summary>Only a new F8 press in the game can start a logging session.</summary>
internal sealed class LoggingSwitch
{
    private readonly FocusedKey _toggle = new();
    private long _nextRead;
    public bool Active { get; private set; }

    public bool ShouldRead(bool focused, bool down, long now, int intervalMs)
    {
        if (_toggle.Pressed(focused, down))
        {
            Active = !Active;
            _nextRead = now;
        }
        if (!Active || now < _nextRead) return false;
        _nextRead = now + intervalMs;
        return true;
    }

    public void Stop()
    {
        Active = false;
        _toggle.Reset();
    }
}
