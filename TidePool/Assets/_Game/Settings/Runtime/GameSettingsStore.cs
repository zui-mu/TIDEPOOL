using System;

namespace TidePool.Settings
{
    public enum DisplayPreference
    {
        ProjectDefault,
        Windowed,
        Borderless
    }

    public struct GameSettingsData
    {
        public float MasterVolume;
        public float MusicVolume;
        public float EffectsVolume;
        public float Brightness;
        public bool Muted;
        public int FrameRate;
        public DisplayPreference DisplayMode;
        public int WindowWidth;
        public int WindowHeight;
    }

    public interface IGameSettingsPreferences
    {
        float GetFloat(string key, float fallback);
        int GetInt(string key, int fallback);
        void SetFloat(string key, float value);
        void SetInt(string key, int value);
        void Save();
    }

    public sealed class GameSettingsStore
    {
        public const float DefaultMasterVolume = 0.8f;
        public const float DefaultMusicVolume = 0.6f;
        public const float DefaultEffectsVolume = 0.8f;
        public const float MinimumBrightness = -0.75f;
        public const float MaximumBrightness = 0.75f;

        private const string Prefix = "TidePool.Settings.";
        private readonly IGameSettingsPreferences preferences;

        public GameSettingsStore(IGameSettingsPreferences preferences)
        {
            this.preferences = preferences;
        }

        public GameSettingsData Load()
        {
            return Validated(new GameSettingsData
            {
                MasterVolume = preferences.GetFloat(Prefix + "MasterVolume", DefaultMasterVolume),
                MusicVolume = preferences.GetFloat(Prefix + "MusicVolume", DefaultMusicVolume),
                EffectsVolume = preferences.GetFloat(Prefix + "EffectsVolume", DefaultEffectsVolume),
                Brightness = preferences.GetFloat(Prefix + "Brightness", 0f),
                Muted = preferences.GetInt(Prefix + "Muted", 0) == 1,
                FrameRate = preferences.GetInt(Prefix + "FrameRate", 0),
                DisplayMode = (DisplayPreference)preferences.GetInt(Prefix + "DisplayMode", 0),
                WindowWidth = preferences.GetInt(Prefix + "WindowWidth", 0),
                WindowHeight = preferences.GetInt(Prefix + "WindowHeight", 0)
            });
        }

        public void Save(GameSettingsData values)
        {
            values = Validated(values);
            preferences.SetFloat(Prefix + "MasterVolume", values.MasterVolume);
            preferences.SetFloat(Prefix + "MusicVolume", values.MusicVolume);
            preferences.SetFloat(Prefix + "EffectsVolume", values.EffectsVolume);
            preferences.SetFloat(Prefix + "Brightness", values.Brightness);
            preferences.SetInt(Prefix + "Muted", values.Muted ? 1 : 0);
            preferences.SetInt(Prefix + "FrameRate", values.FrameRate);
            preferences.SetInt(Prefix + "DisplayMode", (int)values.DisplayMode);
            preferences.SetInt(Prefix + "WindowWidth", values.WindowWidth);
            preferences.SetInt(Prefix + "WindowHeight", values.WindowHeight);
            preferences.Save();
        }

        public static float ToDecibels(float gain)
        {
            float validated = ClampFinite(gain, 0f, 1f, 0f);
            return validated <= 0f ? -80f : Math.Max(-80f, 20f * (float)Math.Log10(validated));
        }

        public static GameSettingsData Validated(GameSettingsData values)
        {
            values.MasterVolume = ClampFinite(values.MasterVolume, 0f, 1f, DefaultMasterVolume);
            values.MusicVolume = ClampFinite(values.MusicVolume, 0f, 1f, DefaultMusicVolume);
            values.EffectsVolume = ClampFinite(values.EffectsVolume, 0f, 1f, DefaultEffectsVolume);
            values.Brightness = ClampFinite(values.Brightness, MinimumBrightness, MaximumBrightness, 0f);
            if (values.FrameRate != 30 && values.FrameRate != 60 && values.FrameRate != 120)
                values.FrameRate = 0;
            if (values.DisplayMode != DisplayPreference.Windowed && values.DisplayMode != DisplayPreference.Borderless)
                values.DisplayMode = DisplayPreference.ProjectDefault;
            if (values.WindowWidth < 320 || values.WindowHeight < 240 ||
                values.WindowWidth > 32768 || values.WindowHeight > 32768)
                values.WindowWidth = values.WindowHeight = 0;
            return values;
        }

        private static float ClampFinite(float value, float minimum, float maximum, float fallback)
        {
            return float.IsNaN(value) || float.IsInfinity(value)
                ? fallback
                : Math.Min(maximum, Math.Max(minimum, value));
        }
    }

    public readonly struct DisplayConfiguration
    {
        public readonly int Mode;
        public readonly int Width;
        public readonly int Height;

        public DisplayConfiguration(int mode, int width, int height)
        {
            Mode = mode;
            Width = width;
            Height = height;
        }
    }

    public sealed class DisplayModePreview
    {
        private const double ConfirmDuration = 10.0;
        private double deadline;
        private int targetMode;

        public bool Active { get; private set; }
        public DisplayConfiguration Previous { get; private set; }

        public void Begin(DisplayConfiguration previous, int mode, double now)
        {
            Previous = previous;
            targetMode = mode;
            deadline = now + ConfirmDuration;
            Active = true;
        }

        public bool CanConfirm(DisplayConfiguration observed)
        {
            return Active && observed.Mode == targetMode && observed.Width > 0 && observed.Height > 0;
        }

        public float SecondsRemaining(double now)
        {
            return Active ? (float)Math.Max(0.0, deadline - now) : 0f;
        }

        public bool IsExpired(double now) { return Active && now >= deadline; }
        public void End() { Active = false; }
    }
}
