namespace SavePop.Core.Interfaces;

public interface IInputAndWindowMonitor : IDisposable
{
    void Start();

    event Action<nint>? SaveShortcutPressed;
    event Action? EscapePressed;
    event Action? TypingActivityDetected;
    event Action<nint>? ForegroundWindowChanged;
    event Action<nint>? WindowClosedOrMinimized;
}
