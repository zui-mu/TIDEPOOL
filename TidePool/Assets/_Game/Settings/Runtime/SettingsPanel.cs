using System;
using System.Collections.Generic;
using System.Globalization;
using TidePool.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace TidePool.Settings
{
    [DisallowMultipleComponent]
    public sealed class SettingsPanel : MonoBehaviour
    {
        [Serializable]
        public struct Bindings
        {
            public RectTransform panel;
            public CanvasGroup settingsGroup;
            public Button close;
            public Button audioTab;
            public Button displayTab;
            public GameObject audioPage;
            public GameObject displayPage;
            public ScrollRect audioScroll;
            public ScrollRect displayScroll;
            public Slider master;
            public Slider music;
            public Slider effects;
            public Slider brightness;
            public Text masterValue;
            public Text musicValue;
            public Text effectsValue;
            public Text brightnessValue;
            public Button mute;
            public Text muteValue;
            public Button windowed;
            public Button fullscreen;
            public Button[] frameRates;
            public Button returnToLogin;
            public Button resume;
            public Text resumeLabel;
            public Text error;
            public GameObject dialog;
            public Text dialogTitle;
            public Text dialogMessage;
            public Button dialogCancel;
            public Button dialogConfirm;
            public Text dialogConfirmLabel;
        }

        [SerializeField] private Bindings view;
        private static readonly int[] FrameRateValues = { 0, 30, 60, 120 };

        private enum Dialog { None, Display, Return, Returning }

        private readonly List<Selectable> choices = new List<Selectable>();
        private GameSettingsRuntime runtime;
        private Action close;
        private Action returnToLogin;
        private bool displayTab;
        private bool displayedFullscreen;
        private Dialog dialog;
        private Selectable beforeDialog;
        private GameObject trackedSelection;
        private float nextEffectsPreview;

        public void ConfigureForPrefab(Bindings bindings) => view = bindings;

        private void Awake()
        {
            view.master.onValueChanged.AddListener(value =>
            {
                runtime.SetMasterVolume(value);
                view.masterValue.text = Percent(value);
            });
            view.music.onValueChanged.AddListener(value =>
            {
                runtime.SetMusicVolume(value);
                view.musicValue.text = Percent(value);
            });
            view.effects.onValueChanged.AddListener(value =>
            {
                runtime.SetEffectsVolume(value);
                view.effectsValue.text = Percent(value);
                if (Time.unscaledTime >= nextEffectsPreview)
                {
                    nextEffectsPreview = Time.unscaledTime + 0.16f;
                    runtime.PlayClick();
                }
            });
            view.brightness.onValueChanged.AddListener(value =>
            {
                runtime.SetBrightness(value);
                view.brightnessValue.text = Exposure(runtime.Brightness);
            });

            OnButton(view.close, () => close?.Invoke());
            OnButton(view.resume, () => close?.Invoke());
            OnButton(view.audioTab, () => SelectTab(false));
            OnButton(view.displayTab, () => SelectTab(true));
            OnButton(view.mute, () =>
            {
                runtime.SetMuted(!runtime.Muted);
                RefreshMute();
            });
            OnButton(view.windowed, () => BeginDisplayMode(false));
            OnButton(view.fullscreen, () => BeginDisplayMode(true));
            for (int index = 0; index < view.frameRates.Length; index++)
            {
                int frames = FrameRateValues[index];
                OnButton(view.frameRates[index], () =>
                {
                    runtime.SetFrameRate(frames);
                    RefreshDisplayChoices();
                });
            }
            if (GameEdition.IsOffline)
                view.returnToLogin.GetComponentInChildren<Text>(true).text = "Back to menu";
            OnButton(view.returnToLogin, () => ChangeDialog(Dialog.Return));
            OnButton(view.dialogCancel, CancelDialog);
            OnButton(view.dialogConfirm, ConfirmDialog);
        }

        public void Open(GameSettingsRuntime settings, bool canReturn, Action closePanel, Action returnAction)
        {
            runtime = settings;
            close = closePanel;
            returnToLogin = returnAction;
            nextEffectsPreview = 0f;
            dialog = Dialog.None;
            beforeDialog = null;
            trackedSelection = null;
            view.returnToLogin.gameObject.SetActive(canReturn);
            view.resumeLabel.text = canReturn ? "Resume" : "Close";
            SetError(null);
            gameObject.SetActive(true);
            FitPanel();
            RefreshValues();
            ChangeDialog(Dialog.None);
            SelectTab(false);
        }

        public void Close()
        {
            if (runtime)
            {
                if (runtime.DisplayChangePending)
                    runtime.RevertDisplayMode();
                runtime.Save();
            }
            gameObject.SetActive(false);
            runtime = null;
            close = null;
            returnToLogin = null;
        }

        public bool HandleEscape()
        {
            if (dialog == Dialog.None)
                return false;

            if (dialog != Dialog.Returning)
                CancelDialog();
            return true;
        }

        public void SetReturning(bool returning, string error = null)
        {
            ChangeDialog(returning ? Dialog.Returning : Dialog.None);
            SetError(error);
        }

        private void LateUpdate()
        {
            if (!runtime)
                return;

            FitPanel();
            if (displayTab && runtime.IsFullscreen != displayedFullscreen)
                RefreshDisplayChoices();
            if (dialog == Dialog.Display)
            {
                if (runtime.DisplayChangePending)
                {
                    view.dialogMessage.text = string.Format(CultureInfo.InvariantCulture,
                        "The previous mode returns in {0} seconds.", Mathf.CeilToInt(runtime.DisplaySecondsRemaining));
                    if (view.dialogConfirm.interactable != runtime.CanConfirmDisplayMode)
                    {
                        view.dialogConfirm.interactable = runtime.CanConfirmDisplayMode;
                        RebuildNavigation();
                    }
                }
                else
                {
                    ChangeDialog(Dialog.None);
                    RefreshDisplayChoices();
                }
            }

            if (Keyboard.current is { } keyboard && keyboard.tabKey.wasPressedThisFrame)
                Tab(keyboard.shiftKey.isPressed ? -1 : 1);

            RevealSelectedControl();
        }

        private void FitPanel()
        {
            var available = ((RectTransform)transform).rect.size;
            const float outerPadding = 16f;
            float width = Mathf.Min(460f, Mathf.Max(1f, available.x - 2f * outerPadding));
            float height = Mathf.Min(590f, Mathf.Max(1f, available.y - 2f * outerPadding));
            var size = new Vector2(width, height);
            var offset = new Vector2(available.x < 516f ? -outerPadding : -28f, 0f);
            if (view.panel.sizeDelta != size)
                view.panel.sizeDelta = size;
            if (view.panel.anchoredPosition != offset)
                view.panel.anchoredPosition = offset;
        }

        private void OnButton(Button button, Action action)
        {
            button.onClick.AddListener(() =>
            {
                if (!runtime)
                    return;
                runtime.PlayClick();
                action();
            });
        }

        private void RefreshValues()
        {
            view.master.SetValueWithoutNotify(runtime.MasterVolume);
            view.music.SetValueWithoutNotify(runtime.MusicVolume);
            view.effects.SetValueWithoutNotify(runtime.EffectsVolume);
            view.brightness.SetValueWithoutNotify(runtime.Brightness);
            view.masterValue.text = Percent(runtime.MasterVolume);
            view.musicValue.text = Percent(runtime.MusicVolume);
            view.effectsValue.text = Percent(runtime.EffectsVolume);
            view.brightnessValue.text = Exposure(runtime.Brightness);
            RefreshMute();
            RefreshDisplayChoices();
        }

        private void RefreshMute()
        {
            view.muteValue.text = runtime.Muted ? "On" : "Off";
            MarkChoice(view.mute, runtime.Muted);
        }

        private void RefreshDisplayChoices()
        {
            displayedFullscreen = runtime.IsFullscreen;
            MarkChoice(view.windowed, !displayedFullscreen);
            MarkChoice(view.fullscreen, displayedFullscreen);
            for (int index = 0; index < view.frameRates.Length; index++)
                MarkChoice(view.frameRates[index], runtime.FrameRate == FrameRateValues[index]);
        }

        private void SelectTab(bool showDisplay)
        {
            displayTab = showDisplay;
            view.audioPage.SetActive(!showDisplay);
            view.displayPage.SetActive(showDisplay);
            MarkChoice(view.audioTab, !showDisplay);
            MarkChoice(view.displayTab, showDisplay);
            RebuildNavigation();
            Focus(showDisplay ? view.displayTab : view.audioTab);
        }

        private void BeginDisplayMode(bool fullscreen)
        {
            SetError(null);
            if (runtime.BeginDisplayMode(fullscreen))
                ChangeDialog(Dialog.Display);
            RefreshDisplayChoices();
        }

        private void ChangeDialog(Dialog next)
        {
            if (dialog == Dialog.None && next != Dialog.None)
            {
                var selected = EventSystem.current?.currentSelectedGameObject;
                beforeDialog = selected ? selected.GetComponent<Selectable>() : null;
            }

            dialog = next;
            bool blocking = next != Dialog.None;
            bool canRespond = next == Dialog.Display || next == Dialog.Return;
            view.dialog.SetActive(blocking);
            view.settingsGroup.interactable = !blocking;
            view.settingsGroup.blocksRaycasts = !blocking;
            view.dialogCancel.gameObject.SetActive(canRespond);
            view.dialogConfirm.gameObject.SetActive(canRespond);
            view.dialogConfirm.interactable = next != Dialog.Display || runtime.CanConfirmDisplayMode;

            switch (next)
            {
                case Dialog.Display:
                    view.dialogTitle.text = "Keep this display mode?";
                    view.dialogMessage.text = "The previous mode returns in 10 seconds.";
                    view.dialogConfirmLabel.text = "Keep";
                    break;
                case Dialog.Return:
                    view.dialogTitle.text = GameEdition.IsOffline ? "Return to menu?" : "Return to login?";
                    view.dialogMessage.text = GameEdition.IsOffline ? "Play again to restart from the pool." : "Your next login starts again in the pool.";
                    view.dialogConfirmLabel.text = GameEdition.IsOffline ? "Back to menu" : "Back to login";
                    break;
                case Dialog.Returning:
                    view.dialogTitle.text = GameEdition.IsOffline ? "Returning to menu" : "Returning to login";
                    view.dialogMessage.text = string.Empty;
                    break;
            }

            RebuildNavigation();
            if (canRespond)
                Focus(view.dialogCancel);
            else if (next == Dialog.Returning)
                EventSystem.current?.SetSelectedGameObject(null);
            else
            {
                Focus(IsAvailable(beforeDialog) ? beforeDialog : displayTab ? view.displayTab : view.audioTab);
                beforeDialog = null;
            }
        }

        private void CancelDialog()
        {
            if (dialog == Dialog.Display)
                runtime.RevertDisplayMode();
            ChangeDialog(Dialog.None);
            RefreshDisplayChoices();
        }

        private void ConfirmDialog()
        {
            if (dialog == Dialog.Display)
            {
                runtime.ConfirmDisplayMode();
                if (runtime.DisplayChangePending)
                    return;
                ChangeDialog(Dialog.None);
                RefreshDisplayChoices();
            }
            else if (dialog == Dialog.Return)
            {
                SetReturning(true);
                returnToLogin?.Invoke();
            }
        }

        private void RebuildNavigation()
        {
            choices.Clear();
            if (dialog != Dialog.None)
            {
                if (dialog != Dialog.Returning)
                {
                    AddChoice(view.dialogCancel);
                    AddChoice(view.dialogConfirm);
                    LinkRows(new[] { view.dialogCancel, view.dialogConfirm });
                }
                return;
            }

            AddChoice(view.close);
            AddChoice(view.audioTab);
            AddChoice(view.displayTab);
            if (displayTab)
            {
                AddChoice(view.brightness);
                AddChoice(view.windowed);
                AddChoice(view.fullscreen);
                foreach (Button frameRate in view.frameRates)
                    AddChoice(frameRate);
            }
            else
            {
                AddChoice(view.master);
                AddChoice(view.music);
                AddChoice(view.effects);
                AddChoice(view.mute);
            }
            AddChoice(view.returnToLogin);
            AddChoice(view.resume);

            Selectable[] footer = view.returnToLogin.gameObject.activeSelf
                ? new[] { view.returnToLogin, view.resume }
                : new[] { view.resume };
            if (displayTab)
            {
                LinkRows(new[] { view.close }, new[] { view.audioTab, view.displayTab },
                    new[] { view.brightness }, new[] { view.windowed, view.fullscreen }, view.frameRates, footer);
            }
            else
            {
                LinkRows(new[] { view.close }, new[] { view.audioTab, view.displayTab },
                    new[] { view.master }, new[] { view.music }, new[] { view.effects }, new[] { view.mute }, footer);
            }
        }

        private void AddChoice(Selectable choice)
        {
            if (IsAvailable(choice))
                choices.Add(choice);
        }

        private static bool IsAvailable(Selectable value)
        {
            return value && value.gameObject.activeInHierarchy && value.IsInteractable();
        }

        private static void LinkRows(params Selectable[][] rows)
        {
            for (int row = 0; row < rows.Length; row++)
            {
                for (int column = 0; column < rows[row].Length; column++)
                {
                    Selectable[] current = rows[row];
                    Selectable[] above = rows[(row + rows.Length - 1) % rows.Length];
                    Selectable[] below = rows[(row + 1) % rows.Length];
                    current[column].navigation = new Navigation
                    {
                        mode = Navigation.Mode.Explicit,
                        selectOnLeft = column > 0 ? current[column - 1] : null,
                        selectOnRight = column + 1 < current.Length ? current[column + 1] : null,
                        selectOnUp = rows.Length > 1 ? above[Mathf.Min(column, above.Length - 1)] : null,
                        selectOnDown = rows.Length > 1 ? below[Mathf.Min(column, below.Length - 1)] : null
                    };
                }
            }
        }

        private void Tab(int direction)
        {
            var system = EventSystem.current;
            if (!system || choices.Count == 0)
                return;

            GameObject current = system.currentSelectedGameObject;
            int index = choices.FindIndex(choice => choice.gameObject == current);
            int next = index < 0 ? (direction > 0 ? 0 : choices.Count - 1)
                : (index + direction + choices.Count) % choices.Count;
            Focus(choices[next]);
        }

        private static void Focus(Selectable target)
        {
            if (IsAvailable(target))
                EventSystem.current?.SetSelectedGameObject(target.gameObject);
        }

        private void RevealSelectedControl()
        {
            var selected = EventSystem.current?.currentSelectedGameObject;
            if (trackedSelection == selected)
                return;
            trackedSelection = selected;
            if (!selected || dialog != Dialog.None)
                return;

            var scroll = displayTab ? view.displayScroll : view.audioScroll;
            if (!selected.transform.IsChildOf(scroll.content))
                return;

            Canvas.ForceUpdateCanvases();
            var visible = scroll.viewport.rect;
            var bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(scroll.viewport, selected.transform);
            float offset = 0f;
            if (bounds.min.y < visible.yMin)
                offset = visible.yMin - bounds.min.y;
            else if (bounds.max.y > visible.yMax)
                offset = visible.yMax - bounds.max.y;
            scroll.content.anchoredPosition += Vector2.up * offset;
        }

        private static void MarkChoice(Button button, bool selected)
        {
            var colors = button.colors;
            colors.normalColor = selected ? new Color32(149, 167, 174, 255) : new Color32(77, 87, 93, 255);
            colors.highlightedColor = selected ? new Color32(176, 190, 195, 255) : new Color32(108, 123, 131, 255);
            button.colors = colors;
        }

        private void SetError(string message)
        {
            view.error.text = message ?? string.Empty;
            view.error.gameObject.SetActive(!string.IsNullOrEmpty(message));
        }

        private static string Percent(float amount) => Mathf.RoundToInt(amount * 100f) + "%";

        private static string Exposure(float ev)
        {
            return ev.ToString("+0.00;-0.00;0.00", CultureInfo.InvariantCulture) + " EV";
        }
    }
}
