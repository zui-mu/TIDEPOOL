using System;
using System.Collections;
using AbstractOcclusion.WebGpuWater;
using TidePool.Core;
using TidePool.MainMenu;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace TidePool.Settings
{
    [DefaultExecutionOrder(-250)]
    [DisallowMultipleComponent]
    public sealed class SettingsHost : MonoBehaviour
    {
        public const string LoginScene = GameScenes.Login;
        public const string PoolScene = GameScenes.Pool;
        public const string BathhouseScene = GameScenes.Bathhouse;

        [SerializeField] private SettingsPanel panel;
        [SerializeField] private Button entry;
        [SerializeField] private CanvasGroup fade;
        [SerializeField] private InputSystemUIInputModule input;
        [SerializeField] private MainMenuController loginMenu;
        [SerializeField] private PoolLetterPickup letter;
        private PoolLetterPickup[] bathhouseLetters;
        [SerializeField] private PoolWaterCycle pool;
        [SerializeField] private BathhouseEntrance bathhouseDoor;
        [SerializeField] private bool ownsEventSystem;

        private static SettingsHost modalHost;
        private static int blockThroughFrame = -1;
        private GameSettingsRuntime settings;
        private IAimMode aim;
        private EventSystem sceneEvents;
        private PoolOpeningSession opening;
        private GameObject lastLoginSelection;
        private GameObject previousSelection;
        private InputActionReference previousCancelAction;
        private bool ownsPause;
        private bool returning;
        private bool openingWasReady;
        private bool hideGameplayEntry;
        private float previousTimeScale;
        private bool previousAudioPause;
        private CursorLockMode previousCursorLock;
        private bool previousCursorVisibility;

        public bool IsOpen => modalHost == this;
        public bool IsReadingLetter => ReadingLetter;
        // An interface reference survives destruction of its native Unity component.
        private IAimMode SceneAim => (aim as UnityEngine.Object) != null ? aim : null;
        public static bool BlocksGameplayInput => modalHost != null || Time.frameCount <= blockThroughFrame;
        public static bool HandlesLetterEscape(Scene scene) =>
            FindInScene<SettingsHost>(scene) is { isActiveAndEnabled: true } host && host.ReadingLetter;

        private PoolLetterPickup ReadingLetter
        {
            get
            {
                if (letter && letter.IsReading) return letter;
                if (bathhouseLetters != null)
                    foreach (var note in bathhouseLetters)
                        if (note && note.IsReading) return note;
                return null;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetInputState()
        {
            modalHost = null;
            blockThroughFrame = -1;
            WaterVolume.SceneInputBlocked = () => BlocksGameplayInput;
        }

        public void Configure(SettingsPanel panel, Button entry, CanvasGroup fade,
            InputSystemUIInputModule input, MainMenuController loginMenu, PoolWaterCycle pool,
            BathhouseEntrance bathhouseDoor, bool ownsEventSystem)
        {
            this.panel = panel;
            this.entry = entry;
            this.fade = fade;
            this.input = input;
            this.loginMenu = loginMenu;
            this.pool = pool;
            letter = pool ? pool.letter : null;
            this.bathhouseDoor = bathhouseDoor;
            this.ownsEventSystem = ownsEventSystem;
        }

        private void Awake()
        {
            sceneEvents = input.GetComponent<EventSystem>();
            entry.onClick.AddListener(OpenFromButton);
            if (loginMenu && GameEdition.IsOffline)
                loginMenu.PrepareOfflineMenu(entry, sceneEvents);
        }

        private void Start()
        {
            if (!loginMenu && !pool)
            {
                var notes = new System.Collections.Generic.List<PoolLetterPickup>();
                foreach (var root in gameObject.scene.GetRootGameObjects())
                {
                    if (SceneAim == null) aim = root.GetComponentInChildren<IAimMode>(true);
                    notes.AddRange(root.GetComponentsInChildren<PoolLetterPickup>(true));
                }
                bathhouseLetters = notes.ToArray();
            }
            settings = GameSettingsRuntime.Instance;
            UpdateEntry();
        }

        private void Update()
        {
            UpdateEntry();
            if (returning) return;

            if (!IsOpen && loginMenu && EventSystem.current)
            {
                GameObject selected = EventSystem.current.currentSelectedGameObject;
                if (selected && selected != entry.gameObject)
                    lastLoginSelection = selected;
            }

            if (Keyboard.current?.escapeKey.wasPressedThisFrame != true) return;

            if (IsOpen)
            {
                if (!panel.HandleEscape()) Close();
                return;
            }

            if (!CanUseSettings()) return;
            if (SceneAim?.IsAiming == true) return;
            if (ReadingLetter is { } reading)
            {
                reading.CloseLetter();
                blockThroughFrame = Time.frameCount;
                return;
            }

            TryOpen();
        }

        private void OpenFromButton() => TryOpen();

        public void HideGameplayEntry()
        {
            hideGameplayEntry = true;
            UpdateEntry();
        }

        public bool TryOpen()
        {
            if (!settings || modalHost || !CanUseSettings() || ReadingLetter)
                return false;

            SceneAim?.EndAim();
            modalHost = this;
            previousSelection = EventSystem.current ? EventSystem.current.currentSelectedGameObject : null;
            if (loginMenu && previousSelection == entry.gameObject)
                previousSelection = lastLoginSelection;
            previousCancelAction = input.cancel;
            input.cancel = null;
            if (loginMenu)
                loginMenu.SetSettingsOpen(true);
            else
                AcquirePause();

            UpdateEntry();
            settings.PlayClick();
            panel.Open(settings, !loginMenu, Close, ReturnToLogin);
            return true;
        }

        public void Close()
        {
            if (!IsOpen || returning) return;
            panel.Close();
            ReleaseModal(true);
        }

        public void ReturnToLogin()
        {
            if (!IsOpen || returning || loginMenu || settings.DisplayChangePending) return;
            if (SceneUtility.GetBuildIndexByScenePath(LoginScene) != 0)
            {
                panel.SetReturning(false, GameEdition.IsOffline ? "The main menu is unavailable." : "The login scene is unavailable.");
                return;
            }

            returning = true;
            panel.SetReturning(true);
            settings.Save();
            StartCoroutine(ReturnAfterFade());
        }

        private IEnumerator ReturnAfterFade()
        {
            fade.gameObject.SetActive(true);
            float start = Time.unscaledTime;
            const float fadeSeconds = .32f;
            while (Time.unscaledTime < start + fadeSeconds)
            {
                fade.alpha = Mathf.Clamp01((Time.unscaledTime - start) / fadeSeconds);
                yield return null;
            }

            fade.alpha = 1f;
            AsyncOperation load = null;
            try
            {
                load = SceneManager.LoadSceneAsync(0, LoadSceneMode.Single);
            }
            catch (Exception error)
            {
                Debug.LogWarning("Could not return to the TidePool login scene. " + error.Message, this);
            }

            // The old scene owns the pause until teardown. The new menu owns its cursor.
            if (load != null) yield break;

            fade.gameObject.SetActive(false);
            fade.alpha = 0f;
            returning = false;
            panel.SetReturning(false, GameEdition.IsOffline ? "Could not return to the menu. Try again." : "Could not return to login. Try again.");
        }

        private bool CanUseSettings()
        {
            if (!isActiveAndEnabled || returning) return false;
            if (loginMenu) return loginMenu.CanOpenSettings;
            if (bathhouseDoor && bathhouseDoor.IsLoading) return false;
            if (!pool) return true;
            if (SceneManager.GetSceneByPath(LoginScene).isLoaded) return false;
            if (!openingWasReady)
            {
                if (!opening) opening = pool.GetComponent<PoolOpeningSession>();
                if (opening && !opening.Playing) return false;
                openingWasReady = true;
            }
            return true;
        }

        private void UpdateEntry()
        {
            bool available = CanUseSettings();
            if (ownsEventSystem)
            {
                sceneEvents.sendNavigationEvents = IsOpen && !returning;
                if (input.gameObject.activeSelf != available)
                    input.gameObject.SetActive(available);
            }
            bool show = available && !IsOpen && !ReadingLetter && !hideGameplayEntry;
            if (entry.gameObject.activeSelf != show)
                entry.gameObject.SetActive(show);
        }

        private void AcquirePause()
        {
            previousTimeScale = Time.timeScale;
            previousAudioPause = AudioListener.pause;
            previousCursorLock = Cursor.lockState;
            previousCursorVisibility = Cursor.visible;
            ownsPause = true;
            Time.timeScale = 0f;
            AudioListener.pause = true;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        private void ReleaseModal(bool restoreFocus)
        {
            if (!IsOpen) return;
            blockThroughFrame = Time.frameCount;
            modalHost = null;
            if (ownsPause)
            {
                ownsPause = false;
                Time.timeScale = previousTimeScale;
                AudioListener.pause = previousAudioPause;
                if (!returning)
                {
                    Cursor.lockState = previousCursorLock;
                    Cursor.visible = previousCursorVisibility;
                }
            }

            if (settings)
            {
                if (settings.DisplayChangePending) settings.RevertDisplayMode();
                settings.Save();
            }

            if (input) input.cancel = previousCancelAction;
            if (!restoreFocus) return;
            if (loginMenu) loginMenu.SetSettingsOpen(false);

            UpdateEntry();
            if (!EventSystem.current) return;
            GameObject selected = previousSelection && previousSelection.activeInHierarchy
                ? previousSelection : entry.gameObject;
            EventSystem.current.SetSelectedGameObject(selected);
            if (loginMenu && selected.TryGetComponent(out InputField field) && field.IsInteractable())
                field.ActivateInputField();
        }

        private void OnDisable()
        {
            if (!IsOpen) return;
            if (panel) panel.Close();
            ReleaseModal(false);
        }

        public static T FindInScene<T>(Scene scene) where T : Component
        {
            if (!scene.IsValid() || !scene.isLoaded) return null;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                T component = root.GetComponentInChildren<T>(true);
                if (component) return component;
            }
            return null;
        }
    }
}
