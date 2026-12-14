using System;

//游戏设置的读写、数值校验与显示模式确认
namespace TidePool.Settings
{
    //可保存的显示模式，包含项目默认、窗口和无边框全屏
    public enum DisplayPreference
    {
        ProjectDefault,
        Windowed,
        Borderless
    }

    //集中保存音量、静音、亮度、帧率、显示模式和窗口尺寸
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

    //定义配置读写接口，具体存储由外部提供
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
        public const int DefaultFrameRate = 60;
        public const float MinimumBrightness = -0.75f;
        public const float MaximumBrightness = 0.75f;

        private const string Prefix = "TidePool.Settings.";
        private readonly IGameSettingsPreferences preferences;

        public GameSettingsStore(IGameSettingsPreferences preferences)
        {
            this.preferences = preferences;
        }

        //读取设置，缺失字段使用默认值，读取后统一校验
        public GameSettingsData Load()
        {
            return Validated(new GameSettingsData
            {
                MasterVolume = preferences.GetFloat(Prefix + "MasterVolume", DefaultMasterVolume),
                MusicVolume = preferences.GetFloat(Prefix + "MusicVolume", DefaultMusicVolume),
                EffectsVolume = preferences.GetFloat(Prefix + "EffectsVolume", DefaultEffectsVolume),
                Brightness = preferences.GetFloat(Prefix + "Brightness", 0f),
                Muted = preferences.GetInt(Prefix + "Muted", 0) == 1,
                FrameRate = preferences.GetInt(Prefix + "FrameRate", DefaultFrameRate),
                DisplayMode = (DisplayPreference)preferences.GetInt(Prefix + "DisplayMode", 0),
                WindowWidth = preferences.GetInt(Prefix + "WindowWidth", 0),
                WindowHeight = preferences.GetInt(Prefix + "WindowHeight", 0)
            });
        }

        //先校验数据，再写入并保存各项设置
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

        //将 0 到 1 的线性音量转换成分贝，最低取 -80 dB
        public static float ToDecibels(float gain)
        {
            float validated = ClampFinite(gain, 0f, 1f, 0f);
            return validated <= 0f ? -80f : Math.Max(-80f, 20f * (float)Math.Log10(validated));
        }

        //校验音量和亮度，并纠正不合法的显示设置
        public static GameSettingsData Validated(GameSettingsData values)
        {
            values.MasterVolume = ClampFinite(values.MasterVolume, 0f, 1f, DefaultMasterVolume);
            values.MusicVolume = ClampFinite(values.MusicVolume, 0f, 1f, DefaultMusicVolume);
            values.EffectsVolume = ClampFinite(values.EffectsVolume, 0f, 1f, DefaultEffectsVolume);
            values.Brightness = ClampFinite(values.Brightness, MinimumBrightness, MaximumBrightness, 0f);
            //保留 30、60、120 FPS 三档，其他值用 0 表示项目默认
            if (values.FrameRate != 30 && values.FrameRate != 60 && values.FrameRate != 120)
                values.FrameRate = 0;
            if (values.DisplayMode != DisplayPreference.Windowed && values.DisplayMode != DisplayPreference.Borderless)
                values.DisplayMode = DisplayPreference.ProjectDefault;
            //任一窗口尺寸越界时同时清空宽高记录
            if (values.WindowWidth < 320 || values.WindowHeight < 240 ||
                values.WindowWidth > 32768 || values.WindowHeight > 32768)
                values.WindowWidth = values.WindowHeight = 0;
            return values;
        }

        //遇到 NaN 或无穷大时使用默认值，其余数值限制在允许范围
        private static float ClampFinite(float value, float minimum, float maximum, float fallback)
        {
            return float.IsNaN(value) || float.IsInfinity(value)
                ? fallback
                : Math.Min(maximum, Math.Max(minimum, value));
        }
    }

    //记录显示模式和分辨率，供预览确认或回退使用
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

    //保存预览状态并管理 10 秒确认倒计时
    public sealed class DisplayModePreview
    {
        private const double ConfirmDuration = 10.0;
        private double deadline;
        private int targetMode;

        public bool Active { get; private set; }
        public DisplayConfiguration Previous { get; private set; }

        //保存切换前的显示配置、目标模式和确认截止时间
        public void Begin(DisplayConfiguration previous, int mode, double now)
        {
            Previous = previous;
            targetMode = mode;
            deadline = now + ConfirmDuration;
            Active = true;
        }

        //检查预览是否开启、目标模式是否生效且宽高有效
        public bool CanConfirm(DisplayConfiguration observed)
        {
            return Active && observed.Mode == targetMode && observed.Width > 0 && observed.Height > 0;
        }

        //计算剩余确认时间，最小为零
        public float SecondsRemaining(double now)
        {
            return Active ? (float)Math.Max(0.0, deadline - now) : 0f;
        }

        //判断预览是否到达截止时间
        public bool IsExpired(double now) { return Active && now >= deadline; }
        //结束当前预览
        public void End() { Active = false; }
    }
}