using System.Linq;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;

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

        private void Update()
        {
            if (displayPreview.IsExpired(Time.realtimeSinceStartupAsDouble))
                RevertDisplayMode();
        }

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

        public void SetBrightness(float value)
        {
            values.Brightness = value;
            values = GameSettingsStore.Validated(values);
            dirty = true;
        }

        public void SetFrameRate(int value)
        {
            values.FrameRate = value;
            values = GameSettingsStore.Validated(values);
            dirty = true;
            ApplyFrameRate();
        }

        public void Save()
        {
            if (!dirty)
                return;
            store.Save(values);
            dirty = false;
        }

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

        public void RevertDisplayMode()
        {
            if (!displayPreview.Active)
                return;
            DisplayConfiguration previous = displayPreview.Previous;
            displayPreview.End();
            Screen.SetResolution(previous.Width, previous.Height, (FullScreenMode)previous.Mode);
        }

        public void PlayClick()
        {
            if (ui && click)
                ui.PlayOneShot(click);
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused)
                Save();
        }

        private void OnApplicationQuit()
        {
            Save();
        }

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

        private void ChangeAudio()
        {
            values = GameSettingsStore.Validated(values);
            dirty = true;
            if (started)
                ApplyAudio();
        }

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
            var clip = Resources.Load<AudioClip>(LocalMusicResource);
            if (!clip)
                clip = generatedAmbience = GameSettingsAudioSynth.CreateAmbience();
            music.clip = clip;
            music.loop = true;
            ui = CreateSource("Settings clicks", effectsGroup);
            click = GameSettingsAudioSynth.CreateClick();
        }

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

        private void ApplyFrameRate()
        {
            QualitySettings.vSyncCount = values.FrameRate == 0 ? defaultVSync : 0;
            Application.targetFrameRate = values.FrameRate == 0 ? defaultFrameRate : values.FrameRate;
        }

        private static FullScreenMode RequestedMode(bool fullscreen)
        {
            return fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
        }

        private static DisplayConfiguration ReadDisplay()
        {
            return new DisplayConfiguration((int)Screen.fullScreenMode, Screen.width, Screen.height);
        }

        private void RequestDisplay(bool fullscreen)
        {
            DisplayInfo display = Screen.mainWindowDisplayInfo;
            int desktopWidth = display.width > 0 ? display.width : Screen.currentResolution.width;
            int desktopHeight = display.height > 0 ? display.height : Screen.currentResolution.height;
            if (desktopWidth <= 0 || desktopHeight <= 0)
                return;
            int width = fullscreen ? desktopWidth : Mathf.Min(desktopWidth,
                lastWindowWidth > 0 ? lastWindowWidth : Mathf.RoundToInt(desktopWidth * 0.8f));
            int height = fullscreen ? desktopHeight : Mathf.Min(desktopHeight,
                lastWindowHeight > 0 ? lastWindowHeight : Mathf.RoundToInt(desktopHeight * 0.8f));
            Screen.SetResolution(width, height, RequestedMode(fullscreen));
        }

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
