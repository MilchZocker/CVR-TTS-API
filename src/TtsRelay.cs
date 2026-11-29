using System;
using System.Reflection;
using System.Threading;
using ABI_RC.Systems.Communications.Audio.TTS;
using MelonLoader;
using TTSAPI.Tts;

namespace TTSAPI;

/// <summary>
/// Public facade for other mods. Other mods resolve this type by reflection, so the
/// names and signatures here are a contract: <see cref="IsAvailable"/>,
/// <see cref="SpeakNow(string)"/>, and <see cref="Stop"/>.
/// <para>
/// <see cref="SpeakNow"/> speaks a live phrase immediately through CVR's TTS handler
/// instead of joining TTSAPI's chat-message queue. <see cref="Stop"/> aborts the
/// current speech without dropping chat lines that are still queued.
/// </para>
/// <para>
/// Call both from the main thread; CVR's handler updates HUD and mute state.
/// </para>
/// </summary>
public static class TtsRelay
{
    private static readonly PropertyInfo CurrentModuleProperty = typeof(Comms_TTSHandler).GetProperty(
        "CurrentModule", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

    private static int _useLogged;

    /// <summary>
    /// True when CVR's TTS handler exists, exposes ProcessMessage, and has a module.
    /// False before the game finished creating the handler. Never throws.
    /// </summary>
    public static bool IsAvailable
    {
        get
        {
            try
            {
                Comms_TTSHandler handler = Comms_TTSHandler.Instance;
                return handler != null && TtsMessageQueue.CanProcess && HasModule(handler);
            }
            catch
            {
                return false;
            }
        }
    }

    /// <summary>
    /// Speaks <paramref name="text"/> now, bypassing TTSAPI's chat queue. Whitespace is
    /// ignored. Does nothing when the handler or its module is not ready.
    /// </summary>
    public static void SpeakNow(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return;

        Comms_TTSHandler handler;
        try
        {
            handler = Comms_TTSHandler.Instance;
        }
        catch
        {
            return;
        }

        if (handler == null || !TtsMessageQueue.CanProcess || !HasModule(handler))
            return;

        Invoke(handler, text);
    }

    /// <summary>
    /// Stops the current speech with CVR's documented empty-message abort path. TTSAPI's
    /// chat-message queue is left intact, so pending chat lines still play afterwards.
    /// </summary>
    public static void Stop()
    {
        Comms_TTSHandler handler;
        try
        {
            handler = Comms_TTSHandler.Instance;
        }
        catch
        {
            return;
        }

        if (handler == null || !TtsMessageQueue.CanProcess)
            return;

        Invoke(handler, string.Empty);
    }

    private static void Invoke(Comms_TTSHandler handler, string text)
    {
        LogFirstUse();

        using (RelayGate.Suspend())
        {
            try
            {
                TtsMessageQueue.InvokeProcessMessage(handler, text);
            }
            catch (Exception ex)
            {
                MelonLogger.Warning("[TTSAPI] TtsRelay could not call ProcessMessage: " + ex.Message);
            }
        }
    }

    private static void LogFirstUse()
    {
        if (Interlocked.Exchange(ref _useLogged, 1) == 0)
            MelonLogger.Msg("[TTSAPI] TtsRelay in use: live speech bypasses the chat-message queue.");
    }

    private static bool HasModule(Comms_TTSHandler handler)
    {
        if (CurrentModuleProperty == null)
            return true;

        try
        {
            return CurrentModuleProperty.GetValue(handler, null) != null;
        }
        catch
        {
            // If the internal property cannot be read, the instance is the best signal.
            return true;
        }
    }
}
