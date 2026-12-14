using System.Linq;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;

//全局设置、跨场景音频与显示模式预览
namespace TidePool.Settings
{
    [DisallowMultipleComponent]
    public sealed class GameSettingsRuntime : MonoBehaviour
    {
        public const string MixerResource = "TidePoolSettings/GameAudio";
        public const string LocalMusicResource = "TidePoolSettings/LocalSoundtrack/能指链条";
        public const string MasterParameter = "MasterVolume";
        public const string MusicParameter = "MusicVolume";
        public const string EffectsParameter = "EffectsVolume";

        private static GameSettingsRuntime instance;
        private GameSettingsStore store;
        private GameSettingsData values;
        private readonly DisplayModePreview displayPreview = new DisplayModePreview();
        private bool pendingFullscreen;
        private int lastWindowWidth;
        private int lastWindowHeight;
        private int defaultFrameRate;
        private int defaultVSync;
        private bool started;
        private bool dirty;
        private AudioMixer mixer;
        private AudioMixerGroup effectsGroup;
        private AudioSource music;
        private AudioSource ui;
        private AudioClip click;
        private AudioClip generatedAmbience;

        //首次访问时创建全局设置对象
        public static GameSettingsRuntime Instance
        {
            get
            {
                if (!instance)
                    instance = new GameObject("TidePool Game Settings").AddComponent<GameSettingsRuntime>();
                return instance;
            }
        }

        public float MasterVolume => values.MasterVolume;
        public float MusicVolume => values.MusicVolume;
        public float EffectsVolume => values.EffectsVolume;
        public float Brightness => values.Brightness;
        public bool Muted => values.Muted;
        public int FrameRate => values.FrameRate;
        public bool IsFullscreen => Screen.fullScreenMode != FullScreenMode.Windowed;
        public bool DisplayChangePending => displayPreview.Active;
        public bool CanConfirmDisplayMode => !displayPreview.IsExpired(Time.realtimeSinceStartupAsDouble)
            && displayPreview.CanConfirm(ReadDisplay());
        public float DisplaySecondsRemaining => displayPreview.SecondsRemaining(Time.realtimeSinceStartupAsDouble);

        //保持单例跨场景存活，读取本机设置并记录项目默认帧率
        private void Awake()
        {
            if (instance && instance != this)
            {
                Destroy(gameObject);
                return;
            }

            instance = this;
            DontDestroyOnLoad(gameObject);
            store = new GameSettingsStore(new LocalPreferences());
            values = store.Load();
            defaultFrameRate = Application.targetFrameRate;
            defaultVSync = QualitySettings.vSyncCount;
            lastWindowWidth = values.WindowWidth;
            lastWindowHeight = values.WindowHeight;
            if (lastWindowWidth == 0 && !IsFullscreen)
            {
                lastWindowWidth = Screen.width;
                lastWindowHeight = Screen.height;
            }
            mixer = Resources.Load<AudioMixer>(MixerResource);
            if (mixer)
                effectsGroup = mixer.FindMatchingGroups("Master/Effects").FirstOrDefault();
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        //应用已保存的设置，启动背景音乐并接入场景音效
        private void Start()
        {
            started = true;
            InstallAudio();
            ApplyAudio();
            if (music)
                music.Play();
            ApplyFrameRate();
            if (values.DisplayMode != DisplayPreference.ProjectDefault)
                RequestDisplay(values.DisplayMode == DisplayPreference.Borderless);

            for (int i = 0; i < SceneManager.sceneCount; i++)
                RouteSceneAudio(SceneManager.GetSceneAt(i));
        }

        //用真实时间检查显示预览是否超时
        private void Update()
        {
            if (displayPreview.IsExpired(Time.realtimeSinceStartupAsDouble))
                RevertDisplayMode();
        }

        //设置总音量、音乐、音效与静音，共用音频刷新流程
        public void SetMasterVolume(float value)
        {
            values.MasterVolume = value;
            ChangeAudio();
        }

        public void SetMusicVolume(float value)
        {
            values.MusicVolume = value;
            ChangeAudio();
        }

        public void SetEffectsVolume(float value)
        {
            values.EffectsVolume = value;
            ChangeAudio();
        }

        public void SetMuted(bool value)
        {
            values.Muted = value;
            ChangeAudio();
        }

        //校验亮度值并标记待保存
        public void SetBrightness(float value)
        {
            values.Brightness = value;
            values = GameSettingsStore.Validated(values);
            dirty = true;
        }

        //校验并立即应用帧率设置
        public void SetFrameRate(int value)
        {
            values.FrameRate = value;
            values = GameSettingsStore.Validated(values);
            dirty = true;
            ApplyFrameRate();
        }

        //仅在设置有变更时保存
        public void Save()
        {
            if (!dirty)
                return;
            store.Save(values);
            dirty = false;
        }

        //记录当前显示模式和分辨率，再临时切换到目标模式
        public bool BeginDisplayMode(bool fullscreen)
        {
            if (displayPreview.Active)
                return false;
            DisplayConfiguration previous = ReadDisplay();
            FullScreenMode target = RequestedMode(fullscreen);
            if (previous.Mode == (int)target)
                return false;
            if (previous.Mode == (int)FullScreenMode.Windowed)
            {
                lastWindowWidth = previous.Width;
                lastWindowHeight = previous.Height;
            }
            pendingFullscreen = fullscreen;
            displayPreview.Begin(previous, (int)target, Time.realtimeSinceStartupAsDouble);
            RequestDisplay(fullscreen);
            return true;
        }

        //在预览有效且系统已完成切换后保存设置
        public void ConfirmDisplayMode()
        {
            DisplayConfiguration observed = ReadDisplay();
            if (displayPreview.IsExpired(Time.realtimeSinceStartupAsDouble))
            {
                RevertDisplayMode();
                return;
            }
            if (!displayPreview.CanConfirm(observed))
                return;
            if (!pendingFullscreen)
            {
                lastWindowWidth = observed.Width;
                lastWindowHeight = observed.Height;
            }
            values.WindowWidth = lastWindowWidth;
            values.WindowHeight = lastWindowHeight;
            values.DisplayMode = pendingFullscreen ? DisplayPreference.Borderless : DisplayPreference.Windowed;
            displayPreview.End();
            dirty = true;
            Save();
        }

        //撤销预览，恢复原来的显示模式和分辨率
        public void RevertDisplayMode()
        {
            if (!displayPreview.Active)
                return;
            DisplayConfiguration previous = displayPreview.Previous;
            displayPreview.End();
            Screen.SetResolution(previous.Width, previous.Height, (FullScreenMode)previous.Mode);
        }

        //播放设置界面的点击音效
        public void PlayClick()
        {
            if (ui && click)
                ui.PlayOneShot(click);
        }

        //窗口失去焦点或退出游戏时保存待写入的设置
        private void OnApplicationFocus(bool focused)
        {
            if (!focused)
                Save();
        }

        private void OnApplicationQuit()
        {
            Save();
        }

        //解除场景加载监听，并清理运行时合成的音频
        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            if (instance != this)
                return;
            instance = null;
            if (click)
                Destroy(click);
            if (generatedAmbience)
                Destroy(generatedAmbience);
        }

        //校验音量设置，音频初始化后立即刷新混音器
        private void ChangeAudio()
        {
            values = GameSettingsStore.Validated(values);
            dirty = true;
            if (started)
                ApplyAudio();
        }

        //创建两个音源，音乐走 Music 分组，按钮声走 Effects 分组
        private void InstallAudio()
        {
            if (!mixer || !effectsGroup)
            {
                Debug.LogWarning("TidePool settings mixer is missing. Run the settings scene installer to generate the audio asset.", this);
                return;
            }
            AudioMixerGroup musicGroup = mixer.FindMatchingGroups("Master/Music").FirstOrDefault();
            if (!musicGroup)
            {
                Debug.LogWarning("TidePool settings mixer has no Music group.", this);
                return;
            }
            music = CreateSource("Session soundtrack", musicGroup);
            //优先加载本地配乐，缺失时用合成的环境底音，音源设为循环
            var clip = Resources.Load<AudioClip>(LocalMusicResource);
            if (!clip)
                clip = generatedAmbience = GameSettingsAudioSynth.CreateAmbience();
            music.clip = clip;
            music.loop = true;
            ui = CreateSource("Settings clicks", effectsGroup);
            click = GameSettingsAudioSynth.CreateClick();
        }

        //创建跨场景设置对象的子音源，允许在监听器暂停时继续播放
        private AudioSource CreateSource(string label, AudioMixerGroup group)
        {
            var child = new GameObject(label);
            child.transform.SetParent(transform, false);
            var source = child.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.ignoreListenerPause = true;
            source.outputAudioMixerGroup = group;
            return source;
        }

        //将音量转为分贝写入混音器，静音时压低总音量并保留各滑杆的值
        private void ApplyAudio()
        {
            if (!mixer)
                return;
            mixer.SetFloat(MasterParameter, GameSettingsStore.ToDecibels(values.Muted ? 0f : values.MasterVolume));
            mixer.SetFloat(MusicParameter, GameSettingsStore.ToDecibels(values.MusicVolume));
            mixer.SetFloat(EffectsParameter, GameSettingsStore.ToDecibels(values.EffectsVolume));
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            RouteSceneAudio(scene);
        }

        //为三个正式场景中尚未分组的音源绑定 Effects 分组
        private void RouteSceneAudio(Scene scene)
        {
            if (!effectsGroup || !scene.isLoaded ||
                (scene.name != "MainMenu" && scene.name != "PoolHall_ArmLab_01" && scene.name != "Bathhouse_Spiral_03"))
                return;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (AudioSource source in root.GetComponentsInChildren<AudioSource>(true))
                {
                    if (!source.outputAudioMixerGroup)
                        source.outputAudioMixerGroup = effectsGroup;
                }
            }
        }

        //自定义帧率时关闭垂直同步，选回默认档时恢复项目设置
        private void ApplyFrameRate()
        {
            QualitySettings.vSyncCount = values.FrameRate == 0 ? defaultVSync : 0;
            Application.targetFrameRate = values.FrameRate == 0 ? defaultFrameRate : values.FrameRate;
        }

        private static FullScreenMode RequestedMode(bool fullscreen)
        {
            return fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
        }

        //读取系统当前生效的显示模式和分辨率
        private static DisplayConfiguration ReadDisplay()
        {
            return new DisplayConfiguration((int)Screen.fullScreenMode, Screen.width, Screen.height);
        }

        //无边框全屏使用桌面分辨率，窗口模式优先使用上次尺寸
        private void RequestDisplay(bool fullscreen)
        {
            DisplayInfo display = Screen.mainWindowDisplayInfo;
            int desktopWidth = display.width > 0 ? display.width : Screen.currentResolution.width;
            int desktopHeight = display.height > 0 ? display.height : Screen.currentResolution.height;
            if (desktopWidth <= 0 || desktopHeight <= 0)
                return;
            int width = fullscreen ? desktopWidth : Mathf.Min(desktopWidth,
                lastWindowWidth > 0 ? lastWindowWidth : 1280);
            int height = fullscreen ? desktopHeight : Mathf.Min(desktopHeight,
                lastWindowHeight > 0 ? lastWindowHeight : 720);
            Screen.SetResolution(width, height, RequestedMode(fullscreen));
        }

        //通过 PlayerPrefs 读写本机的设置数据
        private sealed class LocalPreferences : IGameSettingsPreferences
        {
            public float GetFloat(string key, float fallback) => PlayerPrefs.GetFloat(key, fallback);
            public int GetInt(string key, int fallback) => PlayerPrefs.GetInt(key, fallback);
            public void SetFloat(string key, float value) => PlayerPrefs.SetFloat(key, value);
            public void SetInt(string key, int value) => PlayerPrefs.SetInt(key, value);
            public void Save() => PlayerPrefs.Save();
        }
    }
}