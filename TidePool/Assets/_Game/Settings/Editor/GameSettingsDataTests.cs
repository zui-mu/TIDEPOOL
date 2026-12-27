using System;
using System.Collections.Generic;

namespace TidePool.Settings.Editor
{
    public static class GameSettingsDataTests
    {
        public static void Check()
        {
            var preferences = new MemoryPreferences();
            var store = new GameSettingsStore(preferences);
            GameSettingsData values = store.Load();
            Require(values.MasterVolume == 0.8f && values.MusicVolume == 0.6f &&
                values.EffectsVolume == 0.8f && !values.Muted &&
                values.Brightness == 0f && values.FrameRate == 60 &&
                values.DisplayMode == DisplayPreference.ProjectDefault, "Wrong first-run settings.");
            Require(preferences.Saves == 0, "Loading wrote preferences.");

            values.MasterVolume = float.NaN;
            values.MusicVolume = 1.9f;
            values.EffectsVolume = -0.1f;
            values.Brightness = float.PositiveInfinity;
            values.FrameRate = 144;
            values.DisplayMode = (DisplayPreference)8;
            values.Muted = true;
            store.Save(values);
            values = store.Load();
            Require(values.MasterVolume == 0.8f && values.MusicVolume == 1f &&
                values.EffectsVolume == 0f && values.Brightness == 0f &&
                values.FrameRate == 0 && values.DisplayMode == DisplayPreference.ProjectDefault &&
                values.Muted, "Invalid or out-of-range settings were not repaired.");

            values.Muted = false;
            values.Brightness = 0.4f;
            values.FrameRate = 120;
            values.DisplayMode = DisplayPreference.Windowed;
            values.WindowWidth = 1200;
            values.WindowHeight = 800;
            store.Save(values);
            values = store.Load();
            Require(!values.Muted && values.MasterVolume == 0.8f &&
                values.MusicVolume == 1f && values.EffectsVolume == 0f &&
                values.Brightness == 0.4f && values.FrameRate == 120 &&
                values.DisplayMode == DisplayPreference.Windowed &&
                values.WindowWidth == 1200 && values.WindowHeight == 800 &&
                preferences.Saves == 2, "Saved settings did not round-trip.");

            var preview = new DisplayModePreview();
            var priorWindow = new DisplayConfiguration(3, 1200, 800);
            preview.Begin(priorWindow, 1, 41.5);
            Require(!preview.CanConfirm(priorWindow) && preview.SecondsRemaining(42.5) == 9f,
                "Pending or unsupported OS change may be confirmed.");
            Require(preview.CanConfirm(new DisplayConfiguration(1, 1920, 1080)) &&
                !preview.IsExpired(51.49) && preview.IsExpired(51.5),
                "Preview did not expire using the real-time deadline.");
            Require(preview.Previous.Mode == 3 && preview.Previous.Width == 1200 &&
                preview.Previous.Height == 800 && store.Load().DisplayMode == DisplayPreference.Windowed,
                "Preview modified the saved configuration or lost the previous dimensions.");
            preview.End();
            Require(!preview.Active && preview.SecondsRemaining(42.5) == 0f, "Preview did not close.");

            Require(GameSettingsStore.ToDecibels(0f) == -80f &&
                GameSettingsStore.ToDecibels(1f) == 0f &&
                Math.Abs(GameSettingsStore.ToDecibels(0.5f) - -6.0206f) < 0.001f,
                "Incorrect audio gain calculation.");
        }

        private static void Require(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException(message);
        }

        private sealed class MemoryPreferences : IGameSettingsPreferences
        {
            private readonly Dictionary<string, float> floats = new Dictionary<string, float>();
            private readonly Dictionary<string, int> integers = new Dictionary<string, int>();

            public int Saves { get; private set; }

            public float GetFloat(string key, float fallback)
            {
                float value;
                return floats.TryGetValue(key, out value) ? value : fallback;
            }

            public int GetInt(string key, int fallback)
            {
                int value;
                return integers.TryGetValue(key, out value) ? value : fallback;
            }

            public void SetFloat(string key, float value) { floats[key] = value; }
            public void SetInt(string key, int value) { integers[key] = value; }
            public void Save() { Saves++; }
        }
    }
}
