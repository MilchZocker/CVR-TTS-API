using System;
using System.Threading;

namespace TTSAPI.Tts;

/// <summary>
/// Keeps a call to CVR's TTS handler out of TTSAPI's chat-message queue. The queue's
/// prefix checks <see cref="Suspended"/> and lets the call through untouched; nesting
/// lets the facade invoke the handler without clearing or reordering chat lines.
/// </summary>
internal static class RelayGate
{
    private static readonly object Sync = new();

    private static int _depth;

    public static bool Suspended
    {
        get
        {
            lock (Sync)
                return _depth > 0;
        }
    }

    public static IDisposable Suspend()
    {
        lock (Sync)
            _depth++;

        return new Scope();
    }

    private sealed class Scope : IDisposable
    {
        private int _disposed;

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) != 0)
                return;

            lock (Sync)
            {
                if (_depth > 0)
                    _depth--;
            }
        }
    }
}
