using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class PoolLetterPickup : MonoBehaviour
{
    public PoolWaterCycle cycle;
    public GameObject envelopeVisual;
    public Light revealLight;
    public float pickupDistance = 2.1f;
    [TextArea(6,14)] public string letterText = "你还记得吗？\n\n你们说，只是没有人愿意和我一组。\n你们说，站在那里又不会怎么样。\n\n我所经历过的，这一次轮到你了。\n\n好好享受。";
    [SerializeField] private bool shortItalicNote;
    [SerializeField] private bool chineseShortNote;
    [SerializeField] private PlayerMovement standalonePlayer;
    public bool PickedUp { get; private set; }
    public bool IsReading { get; private set; }
    public bool IsRevealed => !PickedUp && (cycle ? cycle.CurrentPhase == PoolWaterCycle.Phase.Empty : standalonePlayer != null);
    public bool IsInRange
    {
        get
        {
            Transform player = Reader;
            return player && Vector3.Distance(player.position, transform.position + Vector3.up * .8f) < pickupDistance;
        }
    }
    private Transform Reader => cycle ? cycle.player : standalonePlayer ? standalonePlayer.transform : null;
    PlayerMovement movement;
    CameraFollow follow;
    bool movementWasEnabled, followWasEnabled;
    private Font letterFont;
    private GameObject readingPage;
    private Text readingBody;
    private GUIStyle hint;

    public void ConfigureStandalone(PlayerMovement player, GameObject envelope, Light glint, string text, bool useChineseFont = false)
    {
        cycle = null;
        standalonePlayer = player;
        envelopeVisual = envelope;
        revealLight = glint;
        letterText = text;
        shortItalicNote = true;
        chineseShortNote = useChineseFont;
        if (envelopeVisual) envelopeVisual.SetActive(true);
        if (revealLight) revealLight.enabled = true;
    }

    void Update()
    {
        if(envelopeVisual) envelopeVisual.SetActive(IsRevealed);
        if(revealLight) revealLight.enabled=IsRevealed;
        if(TidePool.Settings.SettingsHost.BlocksGameplayInput) return;
        var keyboard=Keyboard.current;
        if(keyboard==null) return;
        if(IsReading)
        {
            if(keyboard.eKey.wasPressedThisFrame ||
                (keyboard.escapeKey.wasPressedThisFrame &&
                 !TidePool.Settings.SettingsHost.HandlesLetterEscape(gameObject.scene)))
                CloseLetter();
            return;
        }
        if(keyboard.eKey.wasPressedThisFrame) TryPickUp();
    }
    public bool TryPickUp()
    {
        if (!IsRevealed || !IsInRange || TidePool.Settings.SettingsHost.BlocksGameplayInput) return false;
        var readerMovement = Reader.GetComponent<PlayerMovement>();
        if (!readerMovement || !readerMovement.isActiveAndEnabled || readerMovement.IsMovementLocked ||
            readerMovement.IsMovementInputSuppressed || (cycle && !cycle.BeginFloodFromLetter())) return false;
        PickedUp=true; IsReading=true;
        if(envelopeVisual) envelopeVisual.SetActive(false);
        if(revealLight) revealLight.enabled=false;
        movement=readerMovement; follow=Camera.main ? Camera.main.GetComponent<CameraFollow>() : null;
        movementWasEnabled=movement && movement.enabled; followWasEnabled=follow && follow.enabled;
        if(movement) movement.enabled=false;
        if(follow) follow.enabled=false;
        if (!readingPage) CreateReadingPage();
        readingBody.text = letterText;
        readingPage.SetActive(true);
        return true;
    }
    public void CloseLetter()
    {
        if(!IsReading) return;
        IsReading=false;
        if (readingPage) readingPage.SetActive(false);
        if(movement) movement.enabled=movementWasEnabled;
        if(follow) follow.enabled=followWasEnabled;
    }
    public void ResetLetter()
    {
        CloseLetter(); PickedUp=false;
        if(envelopeVisual) envelopeVisual.SetActive(false);
        if(revealLight) revealLight.enabled=false;
    }
    void OnDisable() { CloseLetter(); }

    private void OnDestroy()
    {
        if (readingPage) Destroy(readingPage);
        if (letterFont) Destroy(letterFont);
    }

    private void CreateReadingPage()
    {
        bool englishShort = shortItalicNote && !chineseShortNote;
        string[] families = englishShort ? new[] { "Georgia", "Times New Roman", "Arial" }
            : new[] { "Microsoft YaHei", "SimHei", "Arial" };
        letterFont = Font.CreateDynamicFontFromOSFont(families, 32);
        readingPage = new GameObject("Letter reading - " + name, typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        SceneManager.MoveGameObjectToScene(readingPage, gameObject.scene);
        var canvas = readingPage.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;
        var scaler = readingPage.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(720f, 850f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

        var backdrop = AddGraphic<Image>(canvas.transform, "Reading input shield", Vector2.zero, Vector2.zero);
        backdrop.rectTransform.anchorMin = Vector2.zero;
        backdrop.rectTransform.anchorMax = Vector2.one;
        backdrop.color = Color.clear;
        var paperSize = shortItalicNote ? new Vector2(640f, 265f) : new Vector2(570f, 650f);
        var paper = AddGraphic<Image>(backdrop.transform, "Paper", Vector2.zero, paperSize);
        paper.color = new Color(.9f, .92f, .9f);
        paper.raycastTarget = false;
        var ink = new Color(.13f, .17f, .2f);
        if (shortItalicNote)
        {
            readingBody = AddGraphic<Text>(paper.transform, "Letter body", new Vector2(0f, 43f), new Vector2(576f, 132f));
            ConfigureText(readingBody, letterFont, englishShort ? 32 : 28, ink, TextAnchor.MiddleCenter);
            if (englishShort) readingBody.fontStyle = FontStyle.Italic;
        }
        else
        {
            var title = AddGraphic<Text>(paper.transform, "Letter salutation", new Vector2(0f, 263f), new Vector2(474f, 60f));
            ConfigureText(title, letterFont, 30, ink, TextAnchor.MiddleLeft);
            title.text = "致你";
            readingBody = AddGraphic<Text>(paper.transform, "Letter body", new Vector2(0f, -1f), new Vector2(474f, 420f));
            ConfigureText(readingBody, letterFont, 23, ink, TextAnchor.UpperLeft);
        }

        var buttonSize = new Vector2(330f, 44f);
        var buttonFace = AddGraphic<Image>(paper.transform, "Close letter", new Vector2(0f, 58f - paperSize.y * .5f), buttonSize);
        buttonFace.color = new Color(.19f, .23f, .24f);
        var button = buttonFace.gameObject.AddComponent<Button>();
        button.targetGraphic = buttonFace;
        button.onClick.AddListener(CloseLetter);
        var label = AddGraphic<Text>(button.transform, "Close label", Vector2.zero, buttonSize);
        ConfigureText(label, letterFont, 19, paper.color, TextAnchor.MiddleCenter);
        label.text = englishShort ? "Close  [E / Esc]" : "放下信件，返回场景  [E / Esc]";
    }

    private static T AddGraphic<T>(Transform parent, string name, Vector2 position, Vector2 size) where T : Graphic
    {
        var graphic = new GameObject(name, typeof(RectTransform), typeof(T)).GetComponent<T>();
        var rect = graphic.rectTransform;
        rect.SetParent(parent, false);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        return graphic;
    }

    private static void ConfigureText(Text text, Font font, int size, Color color, TextAnchor alignment)
    {
        text.font = font;
        text.fontSize = size;
        text.color = color;
        text.alignment = alignment;
        text.raycastTarget = false;
    }

    private void OnGUI()
    {
        if (IsReading || !IsRevealed || !IsInRange || TidePool.Settings.SettingsHost.BlocksGameplayInput) return;
        hint ??= new GUIStyle(GUI.skin.label) { fontSize = 20, alignment = TextAnchor.MiddleCenter, wordWrap = true };
        float hintWidth = Mathf.Min(510f, Screen.width - 32f);
        Rect hintBox = new Rect((Screen.width - hintWidth) / 2f, Screen.height - 170f, hintWidth, 58f);
        GUI.Box(hintBox, GUIContent.none);
        GUI.Label(new Rect(hintBox.x + 12f, hintBox.y, hintBox.width - 24f, hintBox.height),
            cycle ? "[E] Pick up the letter at the bottom of the pool" : "[E] Pick up the letter", hint);
    }
}
