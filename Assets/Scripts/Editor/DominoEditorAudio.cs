#if UNITY_EDITOR_WIN
using System.Runtime.InteropServices;
using UnityEditor;
using UnityEngine;

// The Windows editor can keep a stale output after a Bluetooth device disappears.
[InitializeOnLoad]
internal static class DominoEditorAudio
{
    static double reconnectAt = double.PositiveInfinity;
    static bool retry;
    static double nextDeviceCheck;
    static uint outputs = waveOutGetNumDevs();

    [DllImport("winmm.dll")]
    static extern uint waveOutGetNumDevs();

    static DominoEditorAudio()
    {
        AudioSettings.OnAudioConfigurationChanged += OnConfigurationChanged;
        EditorApplication.playModeStateChanged += OnPlayModeChanged;
        EditorApplication.update += Update;
    }

    static void OnPlayModeChanged(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.EnteredPlayMode)
            OnConfigurationChanged(true);
    }

    static void OnConfigurationChanged(bool deviceChanged)
    {
        // Reset also raises this event, with deviceChanged set to false.
        if (!deviceChanged) return;
        retry = true;
        reconnectAt = EditorApplication.timeSinceStartup + 0.6;
    }

    static void Update()
    {
        // A disconnected Bluetooth headset can leave FMOD without any device
        // and no configuration event when a new endpoint appears.
        double now = EditorApplication.timeSinceStartup;
        if (now >= nextDeviceCheck)
        {
            nextDeviceCheck = now + 1;
            uint count = waveOutGetNumDevs();
            if (count != outputs)
            {
                outputs = count;
                OnConfigurationChanged(true);
            }
        }

        if (outputs == 0 || now < reconnectAt || EditorApplication.isCompiling) return;
        reconnectAt = double.PositiveInfinity;
        if (AudioSettings.Reset(AudioSettings.GetConfiguration())) return;
        if (retry)
        {
            retry = false;
            reconnectAt = EditorApplication.timeSinceStartup + 2;
        }
        else Debug.LogWarning("Unity could not reconnect the audio output.");
    }
}
#endif
