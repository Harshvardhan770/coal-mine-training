// =====================================================================
//  MainMenuController.cs  -  CoalMineVR Mine Dispatch Console (v4)
//  VIT Pune | CSE (AI & ML) | Guide: Prof. Kalyani Ghuge
//
//  Engine : Unity 6 (6000.5.x) + URP 17.5 | Android 10+ (API 29+), IL2CPP, ARM64
//
//  Drop-in replacement. Put it on the "MenuController" object in the
//  MainMenu scene. The whole UI is built in code, so no scene wiring is
//  needed. Public entry points are kept: OnStartARMode(),
//  OnVRModeClicked(), OnCloseVRPopup().
//
//  v4 CHANGES
//   - Deterministic popups: every modal (VR scenario picker, deployment
//     mode, server config) owns its own coroutine handle and open/closing
//     state (ModalState). OnCloseVRPopup() closes both VR dialogs without
//     one animation cancelling the other, so no dialog can stay stuck open.
//   - Trainee / Operator ID: an editable TMP_InputField in the console's
//     operator bar, pre-filled from PlayerPrefs "CMVR_TraineeId"
//     (default "EMP-1042") and written back on every edit. AR mode,
//     Scenario 01, Scenario 02 and BackendSync all read the same key.
//   - SERVER CONFIG: a utility button in the header opens a modal where a
//     trainer can view / edit / reset the backend API URL
//     (PlayerPrefs "CMVR_BackendUrl", default http://127.0.0.1:3000)
//     on the device, no APK rebuild needed.
//   - VR Disaster Drills card now describes BOTH live drills: Scenario 01
//     (roof fall, toxic gas & blackout smoke maze) and Scenario 02
//     (controlled blasting & misfire protocol).
//   - Shared "Mine Dispatch & Underground Telemetry" design language:
//     matte graphite chassis (#0D0F12), machined bevel (#2A313D), safety
//     amber (#FCC721), hazard crimson (#EB4D4B), emergency green (#2ED573)
//     and telemetry cyan (#38BDF8). 110-unit (48 dp) minimum touch targets,
//     0.96x press-down spring on every button, safe-area aware layout.
//   - Every runtime Texture2D AND Sprite is destroyed in OnDestroy().
//
//  UNCHANGED ARCHITECTURE
//   - Anchor/layout based; follows Screen.safeArea (punch-hole, gesture bar)
//   - Background photo (assign in Inspector, or it reuses the sprite
//     already in the scene), with a dark readability shade
//   - VR scenario picker; scenes missing from Build Profiles are shown as
//     unavailable instead of silently loading the wrong one
//   - Deployment mode dialog for Scenario 01: "START WITHOUT MARKER" or
//     "START WITH AR MARKER", handed over with PlayerPrefs "CMVR_UseMarker"
//   - Fade + async scene loading, double-tap protection
//   - Android back key: closes the top modal, otherwise "press again to exit"
//   - Works with the new Input System and the legacy one
//
//  All on-screen text is plain ASCII so it renders in the default TMP font.
// =====================================================================
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

public class MainMenuController : MonoBehaviour
{
    [Header("Scenes (must be in Build Profiles)")]
    public string arSceneName = "ARMode";
    public string vrSceneName = "VRMode";
    public string blastingSceneName = "BlastingMode";

    [Header("Dispatch console identity (no personal names)")]
    public string consoleTitle = "MINE DISPATCH CONSOLE";
    public string consoleSubtitle = "AR / VR SAFETY TRAINING & ASSESSMENT";
    public string institution = "VIT PUNE  |  CSE (AI & ML)";
    [Tooltip("Default Trainee / Operator ID. The live value is edited in the console and stored in PlayerPrefs CMVR_TraineeId.")]
    public string operatorId = "EMP-1042";
    [Tooltip("Shown on the status badge: ONLINE / STANDBY / LOCAL.")]
    public string systemStatus = "ONLINE";
    public string stationName = "SURFACE CONTROL ROOM";

    [Header("Backend")]
    [Tooltip("Default backend API URL. The live value is edited with SERVER CONFIG and stored in PlayerPrefs CMVR_BackendUrl.")]
    public string defaultBackendUrl = "http://127.0.0.1:3000";

    [Header("Look")]
    [Tooltip("Optional background photo (e.g. MainMenuMineBackground). If empty, the script reuses a sprite named *Background* found in the scene.")]
    public Texture2D backgroundTexture;
    [Range(0f, 0.95f)] public float backgroundShade = 0.74f;
    [Tooltip("Strength of the procedural brushed-metal grain on every plate.")]
    [Range(0f, 0.35f)] public float metalStrength = 0.15f;
    [Tooltip("Faint blueprint grid behind the console (monitoring-dashboard feel).")]
    public bool showBlueprintGrid = true;
    public bool hideOtherCanvases = true;
    public bool forcePortrait = true;

    // =================================================================
    //  TYPE SCALE  (canvas reference 1080 x 1920 portrait)
    // =================================================================
    const float FsDisplay = 48f;   // console title
    const float FsH1      = 34f;   // modal titles / section heads
    const float FsTitle   = 32f;   // module card titles
    const float FsStat    = 34f;   // statistic chip values
    const float FsH2      = 26f;   // scenario / mode row titles
    const float FsButton  = 27f;   // button labels
    const float FsBody    = 24f;   // body copy, bullets
    const float FsLabel   = 21f;   // supporting labels
    const float FsMicro   = 18f;   // tags, footer, chip captions

    // Minimum touch target (48 dp ~ 110 units on the 1080-wide reference canvas).
    const float TouchMin = 110f;

    // ---------- unified palette: Mine Dispatch & Underground Telemetry ----------
    static readonly Color ColBg        = new Color(0.035f, 0.040f, 0.047f, 1f);
    static readonly Color ColPlate     = new Color(0.051f, 0.059f, 0.071f, 0.94f);  // #0D0F12 @ 94 %
    static readonly Color ColPlateDeep = new Color(0.051f, 0.059f, 0.071f, 0.96f);  // #0D0F12 @ 96 %
    static readonly Color ColPlate2    = new Color(0.098f, 0.114f, 0.137f, 1f);
    static readonly Color ColEdge      = new Color(0.165f, 0.192f, 0.239f, 1f);     // #2A313D machined bevel
    static readonly Color ColEdgeHi    = new Color(1f, 1f, 1f, 0.16f);
    static readonly Color ColYellow    = new Color(0.988f, 0.780f, 0.129f, 1f);     // #FCC721 safety amber
    static readonly Color ColYellowDim = new Color(0.62f, 0.47f, 0.07f, 1f);
    static readonly Color ColCyan      = new Color(0.220f, 0.741f, 0.973f, 1f);     // #38BDF8 telemetry
    static readonly Color ColCyanDim   = new Color(0.075f, 0.36f, 0.52f, 1f);
    static readonly Color ColText      = new Color(0.90f, 0.93f, 0.96f, 1f);
    static readonly Color ColMuted     = new Color(0.58f, 0.63f, 0.70f, 1f);
    static readonly Color ColGreen     = new Color(0.180f, 0.835f, 0.451f, 1f);     // #2ED573 verified / escape
    static readonly Color ColGreenDim  = new Color(0.10f, 0.48f, 0.27f, 1f);
    static readonly Color ColRed       = new Color(0.922f, 0.302f, 0.294f, 1f);     // #EB4D4B hazard crimson
    static readonly Color ColRedDim    = new Color(0.42f, 0.13f, 0.13f, 1f);
    static readonly Color ColInput     = new Color(0.03f, 0.035f, 0.043f, 0.98f);

    // ---------- PlayerPrefs keys (shared with the drill scenes) ----------
    const string UseMarkerPrefKey  = "CMVR_UseMarker";    // 1 = with marker, 0 = without (MineSimulationManager)
    const string TraineeIdPrefKey  = "CMVR_TraineeId";    // AR, Scenario 01, Scenario 02, BackendSync
    const string BackendUrlPrefKey = "CMVR_BackendUrl";   // BackendSync
    const string DefaultTraineeId  = "EMP-1042";

    // ---------- modal state: one coroutine handle + state per dialog ----------
    class ModalState
    {
        public string name;
        public GameObject root;
        public CanvasGroup group;
        public RectTransform panel;
        public Coroutine co;      // this dialog's own animation; never shared
        public bool isOpen;       // logical state (true while opening / open)
    }

    // Press-down spring feedback for buttons.
    class PressFx
    {
        public RectTransform rt;
        public Selectable sel;
        public bool down;
        public float k = 1f, v;
    }

    // ---------- runtime refs ----------
    Canvas canvas;
    RectTransform rootRT, safeRT;
    RawImage backgroundPhoto, gridOverlay;
    Image statusDot, introDot;
    TextMeshProUGUI clockText, operatorBadgeText, footerLeft;
    ModalState infoModal, modeModal, configModal;
    CanvasGroup toastGroup, fadeGroup;
    Image toastEdge;
    TextMeshProUGUI toastText, fadeLabel;
    Button s1Button, s2Button;
    TextMeshProUGUI s1Badge, s2Badge;
    TMP_InputField traineeField, urlField;
    TextMeshProUGUI urlStatus;
    readonly List<CanvasGroup> introGroups = new List<CanvasGroup>();
    readonly List<PressFx> pressFx = new List<PressFx>();

    Sprite roundSprite, circleSprite, outlineSprite, ringSprite;
    Texture2D stripeTex, brushedTex, gridTex;
    Coroutine toastCo;

    Rect lastSafe;
    int lastW, lastH;
    bool loading;
    float lastBackTime = -10f;
    float lastClockTick = -10f;
    string activeTraineeId;

    // =================================================================
    //  LIFECYCLE
    // =================================================================
    void Start()
    {
        Time.timeScale = 1f; // in case we returned from a paused scene
        if (forcePortrait) Screen.orientation = ScreenOrientation.Portrait;

        string fallbackId = string.IsNullOrEmpty(operatorId) ? DefaultTraineeId : operatorId;
        activeTraineeId = SanitizeId(PlayerPrefs.GetString(TraineeIdPrefKey, fallbackId));
        if (string.IsNullOrEmpty(activeTraineeId)) activeTraineeId = fallbackId;
        operatorId = activeTraineeId;
        PlayerPrefs.SetString(TraineeIdPrefKey, activeTraineeId);
        PlayerPrefs.Save();

        EnsureEventSystem();
        CaptureOldBackground();
        if (hideOtherCanvases) HideOtherCanvases();

        roundSprite   = MakeRoundSprite(64, 20, 20);
        circleSprite  = MakeRoundSprite(64, 32, 0);
        outlineSprite = MakeOutlineSprite(64, 20, 2.0f, 20);
        ringSprite    = MakeOutlineSprite(64, 32, 3.0f, 0);
        stripeTex     = MakeStripeTexture();
        brushedTex    = MakeBrushedTexture(128, 128);
        gridTex       = MakeGridTexture(64);

        BuildConsole();
        PushBackendString(new[] { "traineeId", "TraineeId", "operatorId", "OperatorId" }, activeTraineeId);
        StartCoroutine(IntroRoutine());
    }

    void Update()
    {
        if (canvas == null) return;

        if (Screen.safeArea != lastSafe || Screen.width != lastW || Screen.height != lastH)
        {
            ApplySafeArea();
            FitBackground();
        }

        // Breathing status LEDs on the console badge + module header.
        float led = 0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * 3f);
        if (statusDot != null)
        {
            Color c = ColGreen; c.a = led;
            statusDot.color = c;
        }
        if (introDot != null)
        {
            Color c = ColGreen; c.a = 0.45f + 0.4f * Mathf.Sin(Time.unscaledTime * 3f + 1.1f);
            introDot.color = c;
        }

        // Dispatch clock: one refresh per second, never per frame.
        if (clockText != null && Time.unscaledTime - lastClockTick >= 1f)
        {
            lastClockTick = Time.unscaledTime;
            clockText.text = System.DateTime.Now.ToString("HH:mm:ss");
        }

        UpdatePressFx(Time.unscaledDeltaTime);
        HandleBackKey();
    }

    void OnDestroy()
    {
        DestroySprite(roundSprite);
        DestroySprite(circleSprite);
        DestroySprite(outlineSprite);
        DestroySprite(ringSprite);
        roundSprite = circleSprite = outlineSprite = ringSprite = null;
        if (stripeTex != null)  Destroy(stripeTex);
        if (brushedTex != null) Destroy(brushedTex);
        if (gridTex != null)    Destroy(gridTex);
        stripeTex = brushedTex = gridTex = null;
    }

    static void DestroySprite(Sprite s)
    {
        if (s == null) return;
        Texture2D tex = s.texture;
        Destroy(s);
        if (tex != null) Destroy(tex);
    }

    // =================================================================
    //  SCENE PREP
    // =================================================================
    void EnsureEventSystem()
    {
        if (EventSystem.current != null) return;
        GameObject es = new GameObject("EventSystem");
        es.AddComponent<EventSystem>();
#if ENABLE_INPUT_SYSTEM
        es.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
#else
        es.AddComponent<StandaloneInputModule>();
#endif
    }

    // Reuse the background your teammate put into the old menu, if any.
    void CaptureOldBackground()
    {
        if (backgroundTexture != null) return;
        foreach (GameObject go in SceneManager.GetActiveScene().GetRootGameObjects())
        {
            foreach (Image im in go.GetComponentsInChildren<Image>(true))
            {
                if (im.sprite != null && im.sprite.name.ToLowerInvariant().Contains("background"))
                {
                    backgroundTexture = im.sprite.texture;
                    return;
                }
            }
        }
    }

    // Disable the old menu canvas(es) so they don't sit behind the new UI.
    void HideOtherCanvases()
    {
        foreach (GameObject go in SceneManager.GetActiveScene().GetRootGameObjects())
        {
            foreach (Canvas c in go.GetComponentsInChildren<Canvas>(true))
            {
                if (!c.isRootCanvas) continue;
                if (transform.IsChildOf(c.transform)) continue;
                c.gameObject.SetActive(false);
            }
        }
    }

    // =================================================================
    //  UI BUILD
    // =================================================================
    void BuildConsole()
    {
        GameObject rootGO = new GameObject("DispatchConsoleHUD");
        canvas = rootGO.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 10;

        CanvasScaler scaler = rootGO.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080f, 1920f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        rootGO.AddComponent<GraphicRaycaster>();
        rootRT = (RectTransform)rootGO.transform;

        BuildBackground();

        safeRT = NewRect("SafeArea", rootRT);
        ApplySafeArea();

        BuildHeader(safeRT);
        BuildContent(safeRT);
        BuildFooter(safeRT);

        // Sibling order = stacking order: scenario < mode < config < toast < fade.
        BuildScenarioModal(rootRT);
        BuildModeModal(rootRT);
        BuildConfigModal(rootRT);
        BuildToast(rootRT);
        BuildFadeOverlay(rootRT);
    }

    void BuildBackground()
    {
        Image solid = Plain("BackdropColor", rootRT, ColBg);
        Fill(solid.rectTransform, 0, 0, 0, 0);

        if (backgroundTexture != null)
        {
            RectTransform rt = NewRect("BackdropPhoto", rootRT);
            Fill(rt, 0, 0, 0, 0);
            backgroundPhoto = rt.gameObject.AddComponent<RawImage>();
            backgroundPhoto.texture = backgroundTexture;
            backgroundPhoto.raycastTarget = false;
        }

        Image shade = Plain("BackdropShade", rootRT, new Color(0.012f, 0.016f, 0.020f, backgroundShade));
        Fill(shade.rectTransform, 0, 0, 0, 0);

        if (showBlueprintGrid)
        {
            RectTransform gr = NewRect("BlueprintGrid", rootRT);
            Fill(gr, 0, 0, 0, 0);
            gridOverlay = gr.gameObject.AddComponent<RawImage>();
            gridOverlay.texture = gridTex;
            gridOverlay.color = new Color(0.22f, 0.74f, 0.97f, 0.06f);
            gridOverlay.raycastTarget = false;
        }

        FitBackground();
    }

    // -----------------------------------------------------------------
    //  HEADER: console identity (left) + status badge (right)
    //          + operator bar (Trainee ID field + SERVER CONFIG)
    // -----------------------------------------------------------------
    void BuildHeader(Transform parent)
    {
        RectTransform header = Plate("Header", parent, ColPlate, false, true);
        TopStrip(header, 20, 20, 12, 304);
        Rivets(header, 12f);

        // Safety-yellow command bar down the left edge.
        Image bar = Plain("CommandBar", header, ColYellow);
        LeftStrip(bar.rectTransform, 0, 8, 22, 22);

        // Hazard stripe along the bottom edge of the header.
        RawImage stripe = NewStripe("HeaderStripe", header, 12);
        BottomStrip(stripe.rectTransform, 20, 20, 12, 12);

        TextMeshProUGUI title = Txt(header, consoleTitle, FsDisplay, ColYellow,
                                    TextAlignmentOptions.MidlineLeft, FontStyles.Bold, true, true);
        TopStrip(title.rectTransform, 34, 352, 20, 58);

        TextMeshProUGUI sub = Txt(header, consoleSubtitle, FsBody, ColCyan,
                                  TextAlignmentOptions.MidlineLeft, FontStyles.Bold, true, true);
        TopStrip(sub.rectTransform, 34, 352, 84, 34);

        TextMeshProUGUI inst = Txt(header, institution, FsLabel, ColMuted,
                                   TextAlignmentOptions.MidlineLeft, FontStyles.Normal, true, true);
        TopStrip(inst.rectTransform, 34, 352, 122, 30);

        BuildOperatorBadge(header);
        BuildOperatorBar(header);
    }

    // Neutral, name-free console badge: system state, live operator ID, clock.
    void BuildOperatorBadge(Transform parent)
    {
        RectTransform badge = Plate("OperatorBadge", parent, ColPlate2, false, false);
        Fixed(badge, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-22, -20), new Vector2(312, 140));
        Rivets(badge, 12f);

        TextMeshProUGUI lbl = Txt(badge, "SYSTEM STATUS", FsMicro, ColMuted,
                                  TextAlignmentOptions.MidlineLeft, FontStyles.Bold, false, true);
        TopStrip(lbl.rectTransform, 20, 16, 10, 24);

        Image bezel = NewImage("StatusBezel", badge, ringSprite, new Color(1f, 1f, 1f, 0.22f));
        Fixed(bezel.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(15, -35), new Vector2(26, 26));

        statusDot = NewImage("StatusLED", badge, circleSprite, ColGreen);
        Fixed(statusDot.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(20, -40), new Vector2(16, 16));

        TextMeshProUGUI state = Txt(badge, systemStatus, FsH2, ColGreen,
                                    TextAlignmentOptions.MidlineLeft, FontStyles.Bold, true, true);
        TopStrip(state.rectTransform, 44, 16, 34, 32);

        TextMeshProUGUI clk = Txt(badge, "00:00:00", FsLabel, ColCyan,
                                  TextAlignmentOptions.MidlineRight, FontStyles.Bold, false, true);
        TopStrip(clk.rectTransform, 160, 18, 36, 30);
        clockText = clk;

        Image rule = Plain("BadgeRule", badge, ColEdge);
        TopStrip(rule.rectTransform, 20, 18, 74, 2);

        operatorBadgeText = Txt(badge, "OPR  " + activeTraineeId, FsLabel, ColYellow,
                                TextAlignmentOptions.MidlineLeft, FontStyles.Bold, true, true);
        TopStrip(operatorBadgeText.rectTransform, 20, 16, 82, 28);

        TextMeshProUGUI lic = Txt(badge, "LICENCE  DGMS / TRG", FsMicro, ColMuted,
                                  TextAlignmentOptions.MidlineLeft, FontStyles.Normal, false, true);
        TopStrip(lic.rectTransform, 20, 16, 110, 24);
    }

    // Operator bar: editable Trainee ID (persisted immediately) + SERVER CONFIG utility.
    void BuildOperatorBar(Transform parent)
    {
        RectTransform barRT = NewRect("OperatorBar", parent);
        TopStrip(barRT, 22, 22, 158, TouchMin);

        traineeField = MakeInputField(barRT, "TraineeIdField", activeTraineeId, "ENTER TRAINEE ID", FsH2, 196f);
        RectTransform frt = (RectTransform)traineeField.transform;
        Fill(frt, 0, 0, 318, 0);
        traineeField.characterLimit = 16;
        traineeField.contentType = TMP_InputField.ContentType.Custom;
        traineeField.lineType = TMP_InputField.LineType.SingleLine;
        traineeField.inputType = TMP_InputField.InputType.Standard;
        traineeField.keyboardType = TouchScreenKeyboardType.ASCIICapable;
        traineeField.characterValidation = TMP_InputField.CharacterValidation.None;
        traineeField.onValidateInput = ValidateIdChar;
        traineeField.onValueChanged.AddListener(OnTraineeIdChanged);
        traineeField.onEndEdit.AddListener(OnTraineeIdCommitted);

        // Static caption inside the field, left of the text area.
        TextMeshProUGUI cap = Txt(frt, "TRAINEE ID", FsLabel, ColYellow,
                                  TextAlignmentOptions.MidlineLeft, FontStyles.Bold, true, true);
        Fixed(cap.rectTransform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(24, 0), new Vector2(160, 40));
        Image div = Plain("CaptionRule", frt, ColEdge);
        Fixed(div.rectTransform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(184, 0), new Vector2(2, 62));

        Button cfg = MakeButton(barRT, "BtnServerConfig", "SERVER CONFIG", ColCyanDim, OpenConfigModal, FsLabel);
        RectTransform crt = (RectTransform)cfg.transform;
        crt.anchorMin = new Vector2(1f, 0f);
        crt.anchorMax = new Vector2(1f, 1f);
        crt.pivot = new Vector2(1f, 0.5f);
        crt.offsetMin = new Vector2(-302f, 0f);
        crt.offsetMax = new Vector2(0f, 0f);
    }

    // -----------------------------------------------------------------
    //  CONTENT: module selector + statistic chips
    // -----------------------------------------------------------------
    void BuildContent(Transform parent)
    {
        RectTransform content = NewRect("Content", parent);
        Fill(content, 20, 112, 20, 328);

        VerticalLayoutGroup vlg = content.gameObject.AddComponent<VerticalLayoutGroup>();
        vlg.spacing = 20f;
        vlg.childAlignment = TextAnchor.UpperCenter;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        // ---- selector header ----
        RectTransform intro = NewRect("Intro", content);
        intro.gameObject.AddComponent<LayoutElement>().preferredHeight = 104f;

        TextMeshProUGUI head = Txt(intro, "SELECT A TRAINING MODULE", FsH1, Color.white,
                                   TextAlignmentOptions.MidlineLeft, FontStyles.Bold, true, true);
        TopStrip(head.rectTransform, 6, 272, 0, 46);

        RectTransform pill = Plate("OfflinePill", intro, ColPlate2, false, false);
        Fixed(pill, new Vector2(1, 1), new Vector2(1, 1), new Vector2(0, 0), new Vector2(252, 44));
        introDot = NewImage("OfflineLED", pill, circleSprite, ColGreen);
        Fixed(introDot.rectTransform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(16, 0), new Vector2(14, 14));
        TextMeshProUGUI st = Txt(pill, "OFFLINE-READY", FsMicro, ColGreen,
                                 TextAlignmentOptions.MidlineLeft, FontStyles.Bold, false, true);
        Fill(st.rectTransform, 38, 2, 14, 2);

        TextMeshProUGUI hint = Txt(intro, "Every answer is scored on this device. Results sync to the trainer dashboard when online.",
                                   FsBody, ColMuted, TextAlignmentOptions.TopLeft, FontStyles.Normal, true, false);
        TopStrip(hint.rectTransform, 6, 6, 54, 46);

        // ---- module cards ----
        Button arBtn, vrBtn;
        CanvasGroup arCard = BuildCard(content, "Card_AR", "MODULE 01  |  AR", "AR EQUIPMENT INSPECTION",
            new[]
            {
                "3D scanner reticle with live target lock",
                "6 items: helmet, mask, signs, gas detector",
                "Scored quiz with instant feedback"
            },
            "LAUNCH AR INSPECTION", ColYellow, ColYellowDim, OnStartARMode, out arBtn);

        CanvasGroup vrCard = BuildCard(content, "Card_VR", "MODULE 02  |  VR", "VR DISASTER DRILLS",
            new[]
            {
                "<b>Scenario 01:</b> Roof fall, toxic gas & blackout smoke maze",
                "<b>Scenario 02:</b> Controlled blasting & misfire protocol",
                "Timed decisions + DGMS competency certificates"
            },
            "ENTER VR EMERGENCY DRILLS", ColCyan, ColCyanDim, OnVRModeClicked, out vrBtn);

        // ---- statistic chips (bottom strip) ----
        RectTransform strip = NewRect("Stats", content);
        LayoutElement sle = strip.gameObject.AddComponent<LayoutElement>();
        sle.preferredHeight = 134f;
        sle.flexibleHeight = 0f;
        HorizontalLayoutGroup hlg = strip.gameObject.AddComponent<HorizontalLayoutGroup>();
        hlg.spacing = 14f;
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = true;
        hlg.childForceExpandHeight = true;
        CanvasGroup c1 = BuildChip(strip, "06", "AR INSPECTION ITEMS", ColYellow);
        CanvasGroup c2 = BuildChip(strip, "02", "LIVE VR DRILL SCENARIOS", ColCyan);
        CanvasGroup c3 = BuildChip(strip, "ARCORE", "ANDROID 10+ DEVICE", ColGreen);

        introGroups.Add(arCard);
        introGroups.Add(vrCard);
        introGroups.Add(c1);
        introGroups.Add(c2);
        introGroups.Add(c3);
        foreach (CanvasGroup g in introGroups) g.alpha = 0f;
    }

    CanvasGroup BuildCard(Transform parent, string name, string tag, string title, string[] bullets,
                          string btnLabel, Color accent, Color btnColor,
                          UnityEngine.Events.UnityAction onClick, out Button btn)
    {
        RectTransform card = Plate(name, parent, ColPlate, false, true);
        LayoutElement le = card.gameObject.AddComponent<LayoutElement>();
        le.preferredHeight = 470f;
        le.flexibleHeight = 1f;          // share any spare height on tall phones
        CanvasGroup cg = card.gameObject.AddComponent<CanvasGroup>();
        Rivets(card, 14f);

        Image bar = Plain("Accent", card, accent);
        LeftStrip(bar.rectTransform, 0, 9, 22, 22);

        RectTransform chip = Plate("Tag", card, new Color(accent.r * 0.28f, accent.g * 0.28f, accent.b * 0.28f, 0.55f), false, false);
        Fixed(chip, new Vector2(0, 1), new Vector2(0, 1), new Vector2(36, -24), new Vector2(286, 40));
        TextMeshProUGUI tagT = Txt(chip, tag, FsMicro, accent, TextAlignmentOptions.Center, FontStyles.Bold, true, true);
        Fill(tagT.rectTransform, 10, 2, 10, 2);

        TextMeshProUGUI t = Txt(card, title, FsTitle, Color.white,
                                TextAlignmentOptions.MidlineLeft, FontStyles.Bold, true, true);
        TopStrip(t.rectTransform, 36, 28, 76, 52);

        // Bulleted feature list: ASCII bullet, generous line spacing, wraps cleanly.
        System.Text.StringBuilder sb = new System.Text.StringBuilder();
        for (int i = 0; i < bullets.Length; i++)
        {
            if (i > 0) sb.Append('\n');
            sb.Append("<color=#FCC721>-</color>  ").Append(bullets[i]);
        }
        TextMeshProUGUI b = Txt(card, sb.ToString(), FsBody, ColText,
                                TextAlignmentOptions.TopLeft, FontStyles.Normal, true, false);
        b.lineSpacing = 14f;
        Fill(b.rectTransform, 36, 168, 28, 140);

        Image rule = Plain("CardRule", card, ColEdge);
        BottomStrip(rule.rectTransform, 36, 36, 156, 2);

        btn = MakeButton(card, "Btn_" + name, btnLabel, btnColor, onClick, FsButton);
        BottomStrip((RectTransform)btn.transform, 36, 36, 30, TouchMin);
        return cg;
    }

    CanvasGroup BuildChip(Transform parent, string value, string label, Color accent)
    {
        RectTransform chip = Plate("Chip_" + label, parent, ColPlateDeep, false, false);
        CanvasGroup cg = chip.gameObject.AddComponent<CanvasGroup>();

        Image bar = Plain("ChipAccent", chip, accent);
        TopStrip(bar.rectTransform, 14, 14, 0, 4);

        TextMeshProUGUI v = Txt(chip, value, FsStat, accent, TextAlignmentOptions.Center, FontStyles.Bold, true, true);
        TopStrip(v.rectTransform, 8, 8, 24, 46);

        TextMeshProUGUI l = Txt(chip, label, FsMicro, ColMuted, TextAlignmentOptions.Top, FontStyles.Bold, false, false);
        TopStrip(l.rectTransform, 10, 10, 74, 48);
        return cg;
    }

    void BuildFooter(Transform parent)
    {
        RectTransform bar = Plate("Footer", parent, ColPlate, false, false);
        BottomStrip(bar, 20, 20, 12, 88);

        RawImage stripe = NewStripe("FooterStripe", bar, 10);
        TopStrip(stripe.rectTransform, 20, 20, 6, 10);

        footerLeft = Txt(bar, "", FsMicro, ColMuted, TextAlignmentOptions.MidlineLeft, FontStyles.Normal, true, true);
        Fill(footerLeft.rectTransform, 32, 6, 190, 20);
        RefreshFooter();

        TextMeshProUGUI right = Txt(bar, "BUILD v" + Application.version, FsLabel, ColCyan,
                                    TextAlignmentOptions.MidlineRight, FontStyles.Bold, false, true);
        Fixed(right.rectTransform, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-32, -5), new Vector2(180, 36));
    }

    void RefreshFooter()
    {
        if (footerLeft == null) return;
        footerLeft.text = "STATION  " + stationName + "   |   OFFLINE-READY   |   SYNC  " + HostOf(GetBackendUrl());
    }

    // =================================================================
    //  VR SCENARIO MODAL
    // =================================================================
    void BuildScenarioModal(Transform parent)
    {
        infoModal = NewModal("VRScenarioModal", parent, 520f, CloseModal);
        RectTransform panel = infoModal.panel;

        TextMeshProUGUI title = Txt(panel, "SELECT VR HAZARD SCENARIO", FsH1, Color.white,
                                    TextAlignmentOptions.Center, FontStyles.Bold, true, true);
        TopStrip(title.rectTransform, 28, 28, 42, 52);
        TextMeshProUGUI sub = Txt(panel, "Choose a drill. Every decision is scored on this device.",
                                  FsLabel, ColMuted, TextAlignmentOptions.Center, FontStyles.Normal, true, true);
        TopStrip(sub.rectTransform, 28, 28, 100, 32);

        BuildScenarioRow(panel, 150, "SCENARIO 01: ROOF FALL, TOXIC GAS & SMOKE MAZE",
            "Roof sounding, tremor and cave-in, methane / CO alarm, self-rescuer donning, then a zero-visibility smoke-maze escape to the shaft cage.",
            ColYellow, ColGreenDim, "SELECT DEPLOYMENT", OpenModeModal, out s1Button, out s1Badge);

        BuildScenarioRow(panel, 500, "SCENARIO 02: CONTROLLED BLASTING & MISFIRE",
            "Galvanometer continuity check, sentry clearance and siren, key ignition, then the misfire short-circuit and statutory waiting-period protocol.",
            ColCyan, ColCyanDim, "START SCENARIO 02", () => LoadScene(blastingSceneName), out s2Button, out s2Badge);

        Button cancel = MakeButton(panel, "BtnCloseModal", "CANCEL", ColRedDim, CloseModal, FsButton);
        BottomStrip((RectTransform)cancel.transform, 250, 250, 30, TouchMin);

        infoModal.root.SetActive(false);
    }

    void BuildScenarioRow(Transform parent, float top, string title, string desc, Color accent, Color btnColor,
                          string btnLabel, UnityEngine.Events.UnityAction onClick, out Button btn, out TextMeshProUGUI badge)
    {
        RectTransform box = Plate("Scenario_" + top, parent, ColPlate2, false, false);
        TopStrip(box, 26, 26, top, 330);

        Image bar = Plain("Accent", box, accent);
        LeftStrip(bar.rectTransform, 0, 7, 18, 18);

        TextMeshProUGUI t = Txt(box, title, FsH2, accent, TextAlignmentOptions.MidlineLeft, FontStyles.Bold, true, true);
        TopStrip(t.rectTransform, 28, 196, 16, 40);

        badge = Txt(box, "", FsMicro, ColGreen, TextAlignmentOptions.MidlineRight, FontStyles.Bold, true, true);
        Fixed(badge.rectTransform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-22, -18), new Vector2(176, 34));

        TextMeshProUGUI d = Txt(box, desc, FsLabel, ColText, TextAlignmentOptions.TopLeft, FontStyles.Normal, true, false);
        d.lineSpacing = 8f;
        TopStrip(d.rectTransform, 28, 28, 64, 116);

        btn = MakeButton(box, "Btn_Start", btnLabel, btnColor, onClick, FsButton);
        BottomStrip((RectTransform)btn.transform, 26, 26, 20, TouchMin);
    }

    // =================================================================
    //  DEPLOYMENT MODE MODAL (with / without AR marker)
    // =================================================================
    void BuildModeModal(Transform parent)
    {
        modeModal = NewModal("VRModeModal", parent, 500f, CloseModeModal);
        RectTransform panel = modeModal.panel;

        TextMeshProUGUI title = Txt(panel, "CHOOSE DEPLOYMENT MODE", FsH1, Color.white,
                                    TextAlignmentOptions.Center, FontStyles.Bold, true, true);
        TopStrip(title.rectTransform, 28, 28, 42, 52);
        TextMeshProUGUI sub = Txt(panel, "Scenario 01: spawn the mine in front of you, or anchor it to a printed floor marker.",
                                  FsLabel, ColMuted, TextAlignmentOptions.Center, FontStyles.Normal, true, false);
        TopStrip(sub.rectTransform, 28, 28, 100, 56);

        // Classic: no camera permission, mine spawns in front of the player.
        BuildModeRow(panel, 168, "START WITHOUT MARKER",
            "Classic mode. The mine loads in front of you. Use the joystick or gyroscope to look and move. No camera access needed.",
            ColCyan, ColCyanDim, StartWithoutMarker);

        // AR: point the phone camera at the printed marker; the trainee physically walks the tunnel.
        BuildModeRow(panel, 494, "START WITH AR MARKER",
            "Point the camera at the printed MineAnchorMarker on the floor. The mine is anchored to the marker - walk around to explore the tunnel in your room.",
            ColYellow, new Color(0.52f, 0.40f, 0.09f, 1f), StartWithMarker);

        Button cancel = MakeButton(panel, "BtnCloseModeModal", "CANCEL", ColRedDim, CloseModeModal, FsButton);
        BottomStrip((RectTransform)cancel.transform, 250, 250, 30, TouchMin);

        modeModal.root.SetActive(false);
    }

    void BuildModeRow(Transform parent, float top, string title, string desc, Color accent, Color btnColor,
                      UnityEngine.Events.UnityAction onClick)
    {
        RectTransform box = Plate("Mode_" + top, parent, ColPlate2, false, false);
        TopStrip(box, 26, 26, top, 310);

        Image bar = Plain("Accent", box, accent);
        LeftStrip(bar.rectTransform, 0, 7, 18, 18);

        TextMeshProUGUI t = Txt(box, title, FsH2, accent, TextAlignmentOptions.MidlineLeft, FontStyles.Bold, true, true);
        TopStrip(t.rectTransform, 28, 150, 16, 40);

        TextMeshProUGUI d = Txt(box, desc, FsLabel, ColText, TextAlignmentOptions.TopLeft, FontStyles.Normal, true, false);
        d.lineSpacing = 8f;
        TopStrip(d.rectTransform, 28, 28, 62, 114);

        Button btn = MakeButton(box, "Btn_ModeStart", "START", btnColor, onClick, FsButton);
        BottomStrip((RectTransform)btn.transform, 26, 26, 20, TouchMin);
    }

    // =================================================================
    //  SERVER CONFIG MODAL (backend API URL, stored on the device)
    // =================================================================
    void BuildConfigModal(Transform parent)
    {
        configModal = NewModal("ServerConfigModal", parent, 430f, CloseConfigModal);
        RectTransform panel = configModal.panel;

        TextMeshProUGUI title = Txt(panel, "SERVER CONFIG", FsH1, Color.white,
                                    TextAlignmentOptions.Center, FontStyles.Bold, true, true);
        TopStrip(title.rectTransform, 28, 28, 42, 52);
        TextMeshProUGUI sub = Txt(panel, "Backend API used by BackendSync to upload drill results to the Trainer Dashboard. Stored on this device - no rebuild needed.",
                                  FsLabel, ColMuted, TextAlignmentOptions.Center, FontStyles.Normal, true, false);
        TopStrip(sub.rectTransform, 40, 40, 100, 64);

        TextMeshProUGUI lbl = Txt(panel, "BACKEND API URL", FsMicro, ColCyan,
                                  TextAlignmentOptions.MidlineLeft, FontStyles.Bold, false, true);
        TopStrip(lbl.rectTransform, 40, 40, 186, 26);

        urlField = MakeInputField(panel, "BackendUrlField", GetBackendUrl(), defaultBackendUrl, FsBody, 22f);
        TopStrip((RectTransform)urlField.transform, 36, 36, 216, TouchMin);
        urlField.characterLimit = 200;
        urlField.contentType = TMP_InputField.ContentType.Custom;
        urlField.lineType = TMP_InputField.LineType.SingleLine;
        urlField.inputType = TMP_InputField.InputType.Standard;
        urlField.keyboardType = TouchScreenKeyboardType.URL;
        urlField.characterValidation = TMP_InputField.CharacterValidation.None;
        urlField.onValidateInput = (text, index, c) => char.IsWhiteSpace(c) ? '\0' : c;

        urlStatus = Txt(panel, "", FsLabel, ColMuted, TextAlignmentOptions.TopLeft, FontStyles.Normal, true, false);
        TopStrip(urlStatus.rectTransform, 40, 40, 338, 60);

        RectTransform row = NewRect("ConfigActions", panel);
        TopStrip(row, 36, 36, 412, TouchMin);
        HorizontalLayoutGroup hlg = row.gameObject.AddComponent<HorizontalLayoutGroup>();
        hlg.spacing = 18f;
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = true;
        hlg.childForceExpandHeight = true;
        MakeButton(row, "BtnSaveUrl", "SAVE", ColGreenDim, SaveBackendUrl, FsButton);
        MakeButton(row, "BtnResetUrl", "RESET DEFAULT", ColPlate2, ResetBackendUrl, FsButton);

        Button cancel = MakeButton(panel, "BtnCloseConfig", "CLOSE", ColRedDim, CloseConfigModal, FsButton);
        BottomStrip((RectTransform)cancel.transform, 250, 250, 30, TouchMin);

        configModal.root.SetActive(false);
    }

    void RefreshConfigModal()
    {
        if (urlField != null) urlField.SetTextWithoutNotify(GetBackendUrl());
        SetUrlStatus("Saved: " + GetBackendUrl(), ColMuted);
    }

    void SetUrlStatus(string msg, Color c)
    {
        if (urlStatus == null) return;
        urlStatus.text = msg;
        urlStatus.color = c;
    }

    void SaveBackendUrl()
    {
        if (urlField == null) return;
        string url = NormalizeUrl(urlField.text);
        if (url == null)
        {
            SetUrlStatus("Invalid URL. Use http://host:port or https://host (for example " + defaultBackendUrl + ").", ColRed);
            ShowToast("INVALID SERVER URL", 2f, ColRed);
            return;
        }
        PlayerPrefs.SetString(BackendUrlPrefKey, url);
        PlayerPrefs.Save();
        urlField.SetTextWithoutNotify(url);
        PushBackendString(new[] { "backendUrl", "BackendUrl", "serverUrl", "ServerUrl", "baseUrl", "BaseUrl", "apiUrl", "ApiUrl" }, url);
        SetUrlStatus("Saved: " + url, ColGreen);
        RefreshFooter();
        ShowToast("SERVER SET: " + HostOf(url), 2.2f, ColGreen);
    }

    void ResetBackendUrl()
    {
        if (urlField != null) urlField.SetTextWithoutNotify(defaultBackendUrl);
        SaveBackendUrl();
    }

    string GetBackendUrl()
    {
        string u = PlayerPrefs.GetString(BackendUrlPrefKey, defaultBackendUrl);
        return string.IsNullOrEmpty(u) ? defaultBackendUrl : u;
    }

    // Accepts "host:port" (adds http://), trims trailing slashes, rejects anything that is not http(s).
    static string NormalizeUrl(string raw)
    {
        if (string.IsNullOrEmpty(raw)) return null;
        string u = raw.Trim();
        if (u.Length == 0) return null;
        if (!u.StartsWith("http://", System.StringComparison.OrdinalIgnoreCase) &&
            !u.StartsWith("https://", System.StringComparison.OrdinalIgnoreCase))
            u = "http://" + u;
        while (u.EndsWith("/")) u = u.Substring(0, u.Length - 1);
        System.Uri parsed;
        if (!System.Uri.TryCreate(u, System.UriKind.Absolute, out parsed)) return null;
        if (parsed.Scheme != "http" && parsed.Scheme != "https") return null;
        if (string.IsNullOrEmpty(parsed.Host)) return null;
        return u;
    }

    static string HostOf(string url)
    {
        System.Uri parsed;
        if (!string.IsNullOrEmpty(url) && System.Uri.TryCreate(url, System.UriKind.Absolute, out parsed))
            return parsed.IsDefaultPort ? parsed.Host : parsed.Host + ":" + parsed.Port;
        return url;
    }

    // =================================================================
    //  TRAINEE ID
    // =================================================================
    static char ValidateIdChar(string text, int index, char c)
    {
        c = char.ToUpperInvariant(c);
        return (char.IsLetterOrDigit(c) || c == '-' || c == '_' || c == '.') && c < 128 ? c : '\0';
    }

    static string SanitizeId(string raw)
    {
        if (string.IsNullOrEmpty(raw)) return "";
        System.Text.StringBuilder sb = new System.Text.StringBuilder();
        foreach (char ch in raw.Trim())
        {
            char c = ValidateIdChar(null, 0, ch);
            if (c != '\0') sb.Append(c);
            if (sb.Length >= 16) break;
        }
        return sb.ToString();
    }

    // Persist on every keystroke so a scene launch can never use a stale ID.
    void OnTraineeIdChanged(string value)
    {
        string id = SanitizeId(value);
        if (string.IsNullOrEmpty(id)) return;   // keep the last valid ID while the field is empty
        activeTraineeId = id;
        PlayerPrefs.SetString(TraineeIdPrefKey, id);
        if (operatorBadgeText != null) operatorBadgeText.text = "OPR  " + id;
    }

    void OnTraineeIdCommitted(string value)
    {
        string id = SanitizeId(value);
        if (string.IsNullOrEmpty(id)) id = string.IsNullOrEmpty(activeTraineeId) ? DefaultTraineeId : activeTraineeId;
        activeTraineeId = id;
        operatorId = id;
        if (traineeField != null && traineeField.text != id) traineeField.SetTextWithoutNotify(id);
        if (operatorBadgeText != null) operatorBadgeText.text = "OPR  " + id;
        PlayerPrefs.SetString(TraineeIdPrefKey, id);
        PlayerPrefs.Save();
        PushBackendString(new[] { "traineeId", "TraineeId", "operatorId", "OperatorId" }, id);
        ShowToast("TRAINEE ID ACTIVE: " + id, 1.8f, ColGreen);
    }

    void CommitTraineeIdNow()
    {
        if (traineeField != null) OnTraineeIdCommittedSilently(traineeField.text);
    }

    void OnTraineeIdCommittedSilently(string value)
    {
        string id = SanitizeId(value);
        if (string.IsNullOrEmpty(id)) id = string.IsNullOrEmpty(activeTraineeId) ? DefaultTraineeId : activeTraineeId;
        activeTraineeId = id;
        operatorId = id;
        PlayerPrefs.SetString(TraineeIdPrefKey, id);
        PlayerPrefs.Save();
        PushBackendString(new[] { "traineeId", "TraineeId", "operatorId", "OperatorId" }, id);
    }

    // BackendSync is optional and may live in another scene (DontDestroyOnLoad). Reflection keeps
    // this menu compiling without it; any matching writable string member receives the value.
    static void PushBackendString(string[] memberNames, string value)
    {
        try
        {
            System.Type t = System.Type.GetType("BackendSync");
            if (t == null) return;
            const System.Reflection.BindingFlags sf = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static;
            const System.Reflection.BindingFlags inf = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            object inst = null;
            System.Reflection.PropertyInfo ip = t.GetProperty("Instance", sf);
            if (ip != null) inst = ip.GetValue(null, null);
            else
            {
                System.Reflection.FieldInfo ifi = t.GetField("Instance", sf);
                if (ifi != null) inst = ifi.GetValue(null);
            }
            if (inst == null) return;
            foreach (string n in memberNames)
            {
                System.Reflection.FieldInfo fi = t.GetField(n, inf);
                if (fi != null && fi.FieldType == typeof(string) && !fi.IsInitOnly) { fi.SetValue(inst, value); continue; }
                System.Reflection.PropertyInfo pi = t.GetProperty(n, inf);
                if (pi != null && pi.PropertyType == typeof(string) && pi.CanWrite) pi.SetValue(inst, value, null);
            }
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("[MainMenu] BackendSync update skipped: " + e.Message);
        }
    }

    // Re-evaluate which scenes can actually be loaded each time the modal opens.
    void RefreshScenarioButtons()
    {
        bool vrOk = SceneAvailable(vrSceneName);
        bool blastOk = SceneAvailable(blastingSceneName);

        SetButton(s1Button, vrOk ? "SELECT DEPLOYMENT" : "SCENE NOT IN BUILD", vrOk);
        s1Badge.text = vrOk ? "AVAILABLE" : "UNAVAILABLE";
        s1Badge.color = vrOk ? ColGreen : ColRed;

        SetButton(s2Button, blastOk ? "START SCENARIO 02" : "SCENE NOT IN BUILD", blastOk);
        s2Badge.text = blastOk ? "AVAILABLE" : "UNAVAILABLE";
        s2Badge.color = blastOk ? ColGreen : ColRed;
    }

    void SetButton(Button b, string label, bool enabled)
    {
        if (b == null) return;
        b.interactable = enabled;
        TextMeshProUGUI t = b.GetComponentInChildren<TextMeshProUGUI>();
        if (t != null) t.text = label;
    }

    // =================================================================
    //  TOAST + FADE OVERLAY
    // =================================================================
    void BuildToast(Transform parent)
    {
        RectTransform toast = Plate("Toast", parent, new Color(0.051f, 0.059f, 0.071f, 0.97f), false, false);
        BottomStrip(toast, 60, 60, 150, 88);
        toastGroup = toast.gameObject.AddComponent<CanvasGroup>();
        toastGroup.alpha = 0f;
        toastGroup.blocksRaycasts = false;
        toastGroup.interactable = false;

        toastEdge = Plain("ToastEdge", toast, ColYellow);
        LeftStrip(toastEdge.rectTransform, 0, 7, 12, 12);

        toastText = Txt(toast, "", FsBody, Color.white, TextAlignmentOptions.Center, FontStyles.Bold, true, false);
        Fill(toastText.rectTransform, 26, 6, 22, 6);
    }

    void BuildFadeOverlay(Transform parent)
    {
        Image fade = Plain("FadeOverlay", parent, new Color(0.012f, 0.016f, 0.020f, 1f));
        Fill(fade.rectTransform, 0, 0, 0, 0);
        fade.raycastTarget = true;
        fadeGroup = fade.gameObject.AddComponent<CanvasGroup>();
        fadeGroup.alpha = 1f;
        fadeGroup.blocksRaycasts = true;

        fadeLabel = Txt(fade.transform, "", FsH1, ColYellow, TextAlignmentOptions.Center, FontStyles.Bold, false, true);
        Fill(fadeLabel.rectTransform, 40, 0, 40, 0);
    }

    public void ShowToast(string message, float seconds = 2.2f)
    {
        ShowToast(message, seconds, ColYellow);
    }

    void ShowToast(string message, float seconds, Color accent)
    {
        if (toastGroup == null) return;
        if (toastCo != null) StopCoroutine(toastCo);
        if (toastEdge != null) toastEdge.color = accent;
        toastCo = StartCoroutine(ToastRoutine(message, seconds));
    }

    IEnumerator ToastRoutine(string message, float seconds)
    {
        toastText.text = message;
        yield return FadeGroup(toastGroup, 1f, 0.15f);
        float t = 0f;
        while (t < seconds) { t += Time.unscaledDeltaTime; yield return null; }
        yield return FadeGroup(toastGroup, 0f, 0.3f);
        toastCo = null;
    }

    // =================================================================
    //  FLOW
    // =================================================================
    IEnumerator IntroRoutine()
    {
        yield return null; // let layout settle one frame
        StartCoroutine(FadeGroup(fadeGroup, 0f, 0.45f));
        fadeGroup.blocksRaycasts = false;
        for (int i = 0; i < introGroups.Count; i++)
            StartCoroutine(PopIn(introGroups[i], 0.12f + i * 0.09f));
    }

    public void OnStartARMode()
    {
        LoadScene(arSceneName);
    }

    public void OnVRModeClicked()
    {
        OpenModal();
    }

    // Closes BOTH VR dialogs. Each has its own coroutine, so neither close cancels the other.
    public void OnCloseVRPopup()
    {
        CloseModeModal();
        CloseModal();
    }

    void OpenModal()
    {
        if (infoModal == null || loading) return;
        RefreshScenarioButtons();
        OpenModalState(infoModal);
    }

    void CloseModal()
    {
        CloseModalState(infoModal);
    }

    void OpenModeModal()
    {
        if (modeModal == null || loading) return;
        OpenModalState(modeModal);
    }

    void CloseModeModal()
    {
        CloseModalState(modeModal);
    }

    void OpenConfigModal()
    {
        if (configModal == null || loading) return;
        RefreshConfigModal();
        OpenModalState(configModal);
    }

    void CloseConfigModal()
    {
        if (urlField != null && urlField.isFocused) urlField.DeactivateInputField();
        CloseModalState(configModal);
    }

    void StartWithoutMarker()
    {
        PlayerPrefs.SetInt(UseMarkerPrefKey, 0);
        PlayerPrefs.Save();
        LoadScene(vrSceneName);
    }

    void StartWithMarker()
    {
        PlayerPrefs.SetInt(UseMarkerPrefKey, 1);
        PlayerPrefs.Save();
        LoadScene(vrSceneName);
    }

    // ---- deterministic modal state machine ----
    void OpenModalState(ModalState m)
    {
        if (m == null || m.root == null) return;
        if (m.isOpen && m.root.activeSelf && m.co == null) return;   // already fully open
        if (m.co != null) { StopCoroutine(m.co); m.co = null; }
        if (!m.root.activeSelf) m.group.alpha = 0f;
        m.isOpen = true;
        m.root.SetActive(true);
        m.group.blocksRaycasts = true;
        m.group.interactable = true;
        m.co = StartCoroutine(ModalAnim(m, true));
    }

    void CloseModalState(ModalState m)
    {
        if (m == null || m.root == null) return;
        if (!m.isOpen) return;                                       // closed or already closing
        m.isOpen = false;
        if (m.co != null) { StopCoroutine(m.co); m.co = null; }
        if (!m.root.activeSelf) return;
        // Stop taps immediately; the fade-out is purely visual.
        m.group.interactable = false;
        m.group.blocksRaycasts = false;
        m.co = StartCoroutine(ModalAnim(m, false));
    }

    IEnumerator ModalAnim(ModalState m, bool open)
    {
        const float dur = 0.18f;
        float from = m.group.alpha;
        float to = open ? 1f : 0f;
        for (float t = 0f; t < dur; t += Time.unscaledDeltaTime)
        {
            float k = Mathf.Clamp01(t / dur);
            float e = 1f - (1f - k) * (1f - k);
            m.group.alpha = Mathf.Lerp(from, to, e);
            float s = open ? Mathf.Lerp(0.92f, 1f, e) : Mathf.Lerp(1f, 0.96f, e);
            m.panel.localScale = new Vector3(s, s, 1f);
            yield return null;
        }
        m.group.alpha = to;
        m.panel.localScale = Vector3.one;
        if (!open) m.root.SetActive(false);
        m.co = null;
    }

    ModalState NewModal(string name, Transform parent, float halfHeight, UnityEngine.Events.UnityAction onDimTap)
    {
        RectTransform root = NewRect(name, parent);
        Fill(root, 0, 0, 0, 0);
        ModalState m = new ModalState { name = name, root = root.gameObject };
        m.group = root.gameObject.AddComponent<CanvasGroup>();

        // Dim layer, tap to close.
        Image dim = Plain("Dim", root, new Color(0f, 0f, 0f, 0.80f));
        Fill(dim.rectTransform, 0, 0, 0, 0);
        dim.raycastTarget = true;
        Button dimBtn = dim.gameObject.AddComponent<Button>();
        dimBtn.transition = Selectable.Transition.None;
        dimBtn.targetGraphic = dim;
        Navigation nav = dimBtn.navigation;
        nav.mode = Navigation.Mode.None;
        dimBtn.navigation = nav;
        dimBtn.onClick.AddListener(onDimTap);

        RectTransform panel = Plate("Panel", root, ColPlateDeep, true, true);
        panel.anchorMin = new Vector2(0f, 0.5f);
        panel.anchorMax = new Vector2(1f, 0.5f);
        panel.offsetMin = new Vector2(32f, -halfHeight);
        panel.offsetMax = new Vector2(-32f, halfHeight);
        Rivets(panel, 16f);
        m.panel = panel;

        RawImage stripe = NewStripe("Stripe", panel, 12);
        TopStrip(stripe.rectTransform, 20, 20, 12, 12);
        return m;
    }

    bool SceneAvailable(string sceneName)
    {
        return !string.IsNullOrEmpty(sceneName) && Application.CanStreamedLevelBeLoaded(sceneName);
    }

    void LoadScene(string sceneName)
    {
        if (loading) return;
        if (!SceneAvailable(sceneName))
        {
            Debug.LogError("[MainMenu] Scene '" + sceneName + "' is not in Build Profiles.");
            ShowToast("Scene '" + sceneName + "' is not in Build Profiles.", 3f, ColRed);
            return;
        }
        // Every drill reads the same key, so make sure the latest ID is on disk first.
        CommitTraineeIdNow();
        StartCoroutine(LoadRoutine(sceneName));
    }

    IEnumerator LoadRoutine(string sceneName)
    {
        loading = true;
        fadeGroup.blocksRaycasts = true;
        fadeLabel.text = "LOADING...";
        yield return FadeGroup(fadeGroup, 1f, 0.25f);

        AsyncOperation op = SceneManager.LoadSceneAsync(sceneName);
        if (op == null)
        {
            loading = false;
            fadeLabel.text = "";
            yield return FadeGroup(fadeGroup, 0f, 0.2f);
            fadeGroup.blocksRaycasts = false;
            ShowToast("Could not load '" + sceneName + "'.", 3f, ColRed);
            yield break;
        }
        while (!op.isDone) yield return null;
    }

    // =================================================================
    //  INPUT
    // =================================================================
    bool BackPressed()
    {
#if ENABLE_INPUT_SYSTEM
        var kb = UnityEngine.InputSystem.Keyboard.current;
        return kb != null && kb.escapeKey.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetKeyDown(KeyCode.Escape);
#else
        return false;
#endif
    }

    void HandleBackKey()
    {
        if (!BackPressed() || loading) return;

        // Top-most dialog first: server config, deployment mode, scenario picker.
        if (configModal != null && configModal.isOpen) { CloseConfigModal(); return; }
        if (modeModal != null && modeModal.isOpen) { CloseModeModal(); return; }
        if (infoModal != null && infoModal.isOpen) { CloseModal(); return; }
        if (traineeField != null && traineeField.isFocused) { traineeField.DeactivateInputField(); return; }

        if (Time.unscaledTime - lastBackTime < 2f)
        {
            Application.Quit();
            return;
        }
        lastBackTime = Time.unscaledTime;
        ShowToast("Press back again to exit");
    }

    // =================================================================
    //  PRESS FEEDBACK (0.96x on pointer down, spring back on release)
    // =================================================================
    void AttachPressFx(Selectable sel)
    {
        PressFx fx = new PressFx { rt = (RectTransform)sel.transform, sel = sel };
        pressFx.Add(fx);
        EventTrigger et = sel.gameObject.AddComponent<EventTrigger>();
        AddTrigger(et, EventTriggerType.PointerDown, _ => { if (fx.sel != null && fx.sel.IsInteractable()) fx.down = true; });
        AddTrigger(et, EventTriggerType.PointerUp, _ => fx.down = false);
        AddTrigger(et, EventTriggerType.PointerExit, _ => fx.down = false);
    }

    static void AddTrigger(EventTrigger et, EventTriggerType type, UnityEngine.Events.UnityAction<BaseEventData> cb)
    {
        EventTrigger.Entry e = new EventTrigger.Entry { eventID = type };
        e.callback.AddListener(cb);
        et.triggers.Add(e);
    }

    void UpdatePressFx(float dt)
    {
        dt = Mathf.Min(dt, 0.05f);
        for (int i = pressFx.Count - 1; i >= 0; i--)
        {
            PressFx fx = pressFx[i];
            if (fx.rt == null) { pressFx.RemoveAt(i); continue; }
            if (!fx.rt.gameObject.activeInHierarchy) { fx.down = false; fx.k = 1f; fx.v = 0f; fx.rt.localScale = Vector3.one; continue; }
            float target = fx.down ? 0.96f : 1f;
            // Under-damped spring: crisp press, soft overshoot on release.
            fx.v += (target - fx.k) * 340f * dt;
            fx.v *= Mathf.Exp(-20f * dt);
            fx.k += fx.v * dt;
            if (!fx.down && Mathf.Abs(fx.k - 1f) < 0.0005f && Mathf.Abs(fx.v) < 0.001f) { fx.k = 1f; fx.v = 0f; }
            fx.rt.localScale = new Vector3(fx.k, fx.k, 1f);
        }
    }

    // =================================================================
    //  LAYOUT HELPERS
    // =================================================================
    void ApplySafeArea()
    {
        lastSafe = Screen.safeArea;
        lastW = Screen.width;
        lastH = Screen.height;
        if (safeRT == null || lastW <= 0 || lastH <= 0) return;

        Vector2 min = lastSafe.position;
        Vector2 max = lastSafe.position + lastSafe.size;
        min.x /= lastW; min.y /= lastH;
        max.x /= lastW; max.y /= lastH;
        safeRT.anchorMin = min;
        safeRT.anchorMax = max;
        safeRT.offsetMin = Vector2.zero;
        safeRT.offsetMax = Vector2.zero;
    }

    // Cover-fit the background photo without stretching it, and keep the
    // blueprint grid at a constant real-world cell size.
    void FitBackground()
    {
        if (Screen.height <= 0 || Screen.width <= 0) return;

        if (gridOverlay != null)
            gridOverlay.uvRect = new Rect(0f, 0f, Screen.width / 128f, Screen.height / 128f);

        if (backgroundPhoto == null || backgroundTexture == null) return;
        float screenAspect = Screen.width / (float)Screen.height;
        float texAspect = backgroundTexture.width / (float)backgroundTexture.height;
        Rect uv = new Rect(0f, 0f, 1f, 1f);
        if (screenAspect < texAspect)
        {
            uv.width = screenAspect / texAspect;
            uv.x = (1f - uv.width) * 0.5f;
        }
        else
        {
            uv.height = texAspect / screenAspect;
            uv.y = (1f - uv.height) * 0.5f;
        }
        backgroundPhoto.uvRect = uv;
    }

    RectTransform NewRect(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    // stretch to parent with inward insets
    static void Fill(RectTransform rt, float l, float b, float r, float t)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(l, b);
        rt.offsetMax = new Vector2(-r, -t);
    }

    // full width strip hanging from the top
    static void TopStrip(RectTransform rt, float l, float r, float top, float h)
    {
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.offsetMin = new Vector2(l, -top - h);
        rt.offsetMax = new Vector2(-r, -top);
    }

    // full width strip standing on the bottom
    static void BottomStrip(RectTransform rt, float l, float r, float bottom, float h)
    {
        rt.anchorMin = new Vector2(0f, 0f);
        rt.anchorMax = new Vector2(1f, 0f);
        rt.offsetMin = new Vector2(l, bottom);
        rt.offsetMax = new Vector2(-r, bottom + h);
    }

    // full height strip on the left edge
    static void LeftStrip(RectTransform rt, float l, float w, float top, float bottom)
    {
        rt.anchorMin = new Vector2(0f, 0f);
        rt.anchorMax = new Vector2(0f, 1f);
        rt.offsetMin = new Vector2(l, bottom);
        rt.offsetMax = new Vector2(l + w, -top);
    }

    // fixed size element pinned to an anchor point
    static void Fixed(RectTransform rt, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = anchor;
        rt.anchorMax = anchor;
        rt.pivot = pivot;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
    }

    // =================================================================
    //  WIDGET FACTORIES
    // =================================================================
    Image Plain(string name, Transform parent, Color color)
    {
        RectTransform rt = NewRect(name, parent);
        Image img = rt.gameObject.AddComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    Image NewImage(string name, Transform parent, Sprite sprite, Color color)
    {
        Image img = Plain(name, parent, color);
        img.sprite = sprite;
        return img;
    }

    Image Panel(string name, Transform parent, Color color, bool raycast)
    {
        Image img = Plain(name, parent, color);
        img.sprite = roundSprite;
        img.type = Image.Type.Sliced;
        img.raycastTarget = raycast;
        return img;
    }

    // Matte graphite plate: rounded base + milled grain + machined bevel edge
    // (+ optional brighter top light-catch). The single building block that
    // gives the console its industrial look.
    RectTransform Plate(string name, Transform parent, Color baseColor, bool raycast, bool topHighlight)
    {
        Image img = Panel(name, parent, baseColor, raycast);
        RectTransform rt = img.rectTransform;

        RectTransform grain = NewRect("Grain", rt);
        Fill(grain, 5, 5, 5, 5);
        RawImage metal = grain.gameObject.AddComponent<RawImage>();
        metal.texture = brushedTex;
        metal.uvRect = new Rect(0f, 0f, 3f, 1f); // streaks run horizontally, tile across
        metal.color = new Color(1f, 1f, 1f, metalStrength);
        metal.raycastTarget = false;

        Image edge = NewImage("Edge", rt, outlineSprite, ColEdge);
        edge.type = Image.Type.Sliced;
        Fill(edge.rectTransform, 0, 0, 0, 0);

        if (topHighlight)
        {
            Image hi = Plain("TopLight", rt, ColEdgeHi);
            TopStrip(hi.rectTransform, 16, 16, 2, 2);
        }
        return rt;
    }

    // Four machined rivet heads, one per corner. Pure decoration, no cost.
    void Rivets(RectTransform plate, float inset)
    {
        Vector2[] anchors =
        {
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 0f), new Vector2(1f, 0f)
        };
        for (int i = 0; i < anchors.Length; i++)
        {
            float sx = anchors[i].x < 0.5f ? inset : -inset;
            float sy = anchors[i].y < 0.5f ? inset : -inset;
            Image r = NewImage("Rivet", plate, circleSprite, new Color(1f, 1f, 1f, 0.16f));
            Fixed(r.rectTransform, anchors[i], new Vector2(0.5f, 0.5f), new Vector2(sx, sy), new Vector2(7f, 7f));
        }
    }

    RawImage NewStripe(string name, Transform parent, float height)
    {
        RectTransform rt = NewRect(name, parent);
        RawImage ri = rt.gameObject.AddComponent<RawImage>();
        ri.texture = stripeTex;
        ri.uvRect = new Rect(0f, 0f, 34f, height / 32f);
        ri.color = new Color(1f, 1f, 1f, 0.92f);
        ri.raycastTarget = false;
        return ri;
    }

    TextMeshProUGUI Txt(Transform parent, string text, float size, Color color,
                        TextAlignmentOptions align, FontStyles style, bool autoFit, bool noWrap = false)
    {
        RectTransform rt = NewRect("Text", parent);
        TextMeshProUGUI t = rt.gameObject.AddComponent<TextMeshProUGUI>();
        t.text = text;
        t.fontSize = size;
        t.color = color;
        t.alignment = align;
        t.fontStyle = style;
        t.raycastTarget = false;
        t.richText = true;
        t.textWrappingMode = noWrap ? TextWrappingModes.NoWrap : TextWrappingModes.Normal;
        t.overflowMode = TextOverflowModes.Ellipsis;
        if (autoFit)
        {
            // Tight range: shrink to fit a narrow plate, never to unreadable.
            t.enableAutoSizing = true;
            t.fontSizeMax = size;
            t.fontSizeMin = Mathf.Max(14f, size * 0.78f);
        }
        return t;
    }

    Button MakeButton(Transform parent, string name, string label, Color bg,
                      UnityEngine.Events.UnityAction onClick, float fontSize)
    {
        RectTransform rt = Plate(name, parent, bg, true, true);
        Image img = rt.GetComponent<Image>();
        Button btn = rt.gameObject.AddComponent<Button>();
        btn.targetGraphic = img;
        btn.transition = Selectable.Transition.ColorTint;

        ColorBlock cb = btn.colors;
        cb.normalColor = Color.white;
        cb.highlightedColor = new Color(1.0f, 1.0f, 1.0f, 1f);
        cb.pressedColor = new Color(0.74f, 0.74f, 0.74f, 1f);
        cb.selectedColor = Color.white;
        cb.disabledColor = new Color(0.42f, 0.42f, 0.42f, 0.70f);
        cb.colorMultiplier = 1f;
        cb.fadeDuration = 0.07f;
        btn.colors = cb;

        Navigation nav = btn.navigation;
        nav.mode = Navigation.Mode.None;
        btn.navigation = nav;

        if (onClick != null) btn.onClick.AddListener(onClick);

        TextMeshProUGUI t = Txt(rt, label, fontSize, Color.white, TextAlignmentOptions.Center, FontStyles.Bold, true, true);
        Fill(t.rectTransform, 16, 6, 16, 6);

        // Minimum touch target: never shorter than 48 dp, whatever the parent layout does.
        LayoutElement le = rt.gameObject.AddComponent<LayoutElement>();
        le.minHeight = TouchMin;

        AttachPressFx(btn);
        return btn;
    }

    // Procedural TMP_InputField (no prefab): plate background, masked text area, placeholder.
    TMP_InputField MakeInputField(Transform parent, string name, string value, string placeholder, float fontSize, float leftInset)
    {
        RectTransform rt = Plate(name, parent, ColInput, true, false);
        Image bg = rt.GetComponent<Image>();

        RectTransform area = NewRect("Text Area", rt);
        Fill(area, leftInset, 8, 22, 8);
        area.gameObject.AddComponent<RectMask2D>();

        TextMeshProUGUI ph = Txt(area, placeholder, fontSize, ColMuted, TextAlignmentOptions.MidlineLeft, FontStyles.Italic, false, true);
        Fill(ph.rectTransform, 0, 0, 0, 0);
        ph.overflowMode = TextOverflowModes.Overflow;

        TextMeshProUGUI txt = Txt(area, "", fontSize, ColText, TextAlignmentOptions.MidlineLeft, FontStyles.Bold, false, true);
        Fill(txt.rectTransform, 0, 0, 0, 0);
        txt.overflowMode = TextOverflowModes.Overflow;
        txt.richText = false;

        TMP_InputField f = rt.gameObject.AddComponent<TMP_InputField>();
        f.targetGraphic = bg;
        f.textViewport = area;
        f.textComponent = txt;
        f.placeholder = ph;
        if (txt.font != null) f.fontAsset = txt.font;
        f.pointSize = fontSize;
        f.richText = false;
        f.customCaretColor = true;
        f.caretColor = ColYellow;
        f.caretWidth = 3;
        f.selectionColor = new Color(0.988f, 0.780f, 0.129f, 0.35f);
        Navigation nav = f.navigation;
        nav.mode = Navigation.Mode.None;
        f.navigation = nav;
        ColorBlock cb = f.colors;
        cb.normalColor = Color.white;
        cb.highlightedColor = Color.white;
        cb.selectedColor = new Color(1f, 0.97f, 0.88f, 1f);
        cb.pressedColor = new Color(0.85f, 0.85f, 0.85f, 1f);
        f.colors = cb;
        f.SetTextWithoutNotify(value ?? "");
        return f;
    }

    // =================================================================
    //  ANIMATION
    // =================================================================
    IEnumerator FadeGroup(CanvasGroup g, float to, float dur)
    {
        float from = g.alpha;
        for (float t = 0f; t < dur; t += Time.unscaledDeltaTime)
        {
            g.alpha = Mathf.Lerp(from, to, t / dur);
            yield return null;
        }
        g.alpha = to;
    }

    IEnumerator PopIn(CanvasGroup g, float delay)
    {
        g.alpha = 0f;
        g.transform.localScale = Vector3.one * 0.94f;
        for (float w = 0f; w < delay; w += Time.unscaledDeltaTime) yield return null;

        const float dur = 0.35f;
        for (float t = 0f; t < dur; t += Time.unscaledDeltaTime)
        {
            float k = Mathf.Clamp01(t / dur);
            float e = 1f - (1f - k) * (1f - k) * (1f - k);
            g.alpha = e;
            float s = Mathf.Lerp(0.94f, 1f, e);
            g.transform.localScale = new Vector3(s, s, 1f);
            yield return null;
        }
        g.alpha = 1f;
        g.transform.localScale = Vector3.one;
    }

    // =================================================================
    //  PROCEDURAL ART (no image assets needed)
    // =================================================================
    // Signed distance to a rounded rectangle centred in a size x size box.
    static float RoundRectSdf(float x, float y, float size, float radius)
    {
        float half = size * 0.5f;
        float dx = Mathf.Max(Mathf.Abs(x - half) - (half - radius), 0f);
        float dy = Mathf.Max(Mathf.Abs(y - half) - (half - radius), 0f);
        float inside = Mathf.Min(Mathf.Max(Mathf.Abs(x - half) - (half - radius),
                                           Mathf.Abs(y - half) - (half - radius)), 0f);
        return Mathf.Sqrt(dx * dx + dy * dy) + inside - radius;
    }

    // Anti-aliased rounded rectangle. border > 0 makes it 9-sliceable.
    static Sprite MakeRoundSprite(int size, int radius, int border)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.name = "MenuRound (runtime)";
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        Color32[] px = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float d = RoundRectSdf(x + 0.5f, y + 0.5f, size, radius);
                byte a = (byte)(Mathf.Clamp01(0.5f - d) * 255f);
                px[y * size + x] = new Color32(255, 255, 255, a);
            }
        }
        tex.SetPixels32(px);
        tex.Apply(false, false);
        Vector4 b = new Vector4(border, border, border, border);
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
                             SpriteMeshType.FullRect, b);
    }

    // Crisp machined edge: a rounded-rectangle outline of the given thickness.
    static Sprite MakeOutlineSprite(int size, int radius, float thickness, int border)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.name = "MenuOutline (runtime)";
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        Color32[] px = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float d = RoundRectSdf(x + 0.5f, y + 0.5f, size, radius);
                float a = Mathf.Clamp01(Mathf.Min(0.5f - d, d + thickness + 0.5f));
                px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
        }
        tex.SetPixels32(px);
        tex.Apply(false, false);
        Vector4 b = new Vector4(border, border, border, border);
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
                             SpriteMeshType.FullRect, b);
    }

    // Deterministic 2D hash, 0..1 (same generator style as the drill scene).
    static float Hash(int x, int y, int seed)
    {
        unchecked
        {
            int h = x * 374761393 + y * 668265263 + seed * 1442695041;
            h = (h ^ (h >> 13)) * 1274126177;
            h ^= h >> 16;
            return (h & 0x7fffffff) / (float)int.MaxValue;
        }
    }

    // Brushed stainless steel: horizontal mill marks, a few long scratches
    // and a soft top-to-bottom light fall-off.
    static Texture2D MakeBrushedTexture(int w, int h)
    {
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.name = "MenuBrushed (runtime)";
        tex.wrapMode = TextureWrapMode.Repeat;
        tex.filterMode = FilterMode.Bilinear;

        float[] line = new float[h];
        for (int y = 0; y < h; y++)
        {
            float a = Hash(0, y, 17);
            float b = Hash(0, y / 3, 29);
            float c = Hash(0, y / 11, 41);
            line[y] = (a * 0.5f + b * 0.3f + c * 0.2f) - 0.5f;   // -0.5 .. 0.5
        }

        Color32[] px = new Color32[w * h];
        for (int y = 0; y < h; y++)
        {
            float grad = Mathf.Lerp(-0.07f, 0.09f, y / (float)(h - 1));
            bool scratch = Hash(1, y, 97) > 0.978f;
            for (int x = 0; x < w; x++)
            {
                float v = 0.34f + line[y] * 0.22f + grad;
                v += (Hash(x, y, 7) - 0.5f) * 0.045f;                      // fine grain
                if (scratch) v += 0.16f * (0.6f + 0.4f * Hash(x / 7, y, 3)); // mill scratch
                byte g = (byte)(Mathf.Clamp01(v) * 255f);
                px[y * w + x] = new Color32(g, g, (byte)Mathf.Min(255, g + 6), 255);
            }
        }
        tex.SetPixels32(px);
        tex.Apply(false, false);
        return tex;
    }

    // Faint monitoring-dashboard grid. Tiles seamlessly.
    static Texture2D MakeGridTexture(int n)
    {
        Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        tex.name = "MenuGrid (runtime)";
        tex.wrapMode = TextureWrapMode.Repeat;
        tex.filterMode = FilterMode.Bilinear;
        Color32[] px = new Color32[n * n];
        for (int y = 0; y < n; y++)
        {
            for (int x = 0; x < n; x++)
            {
                bool major = (x == 0 || y == 0);
                bool minor = (x % (n / 2) == 0 || y % (n / 2) == 0);
                byte a = major ? (byte)170 : minor ? (byte)70 : (byte)0;
                px[y * n + x] = new Color32(255, 255, 255, a);
            }
        }
        tex.SetPixels32(px);
        tex.Apply(false, false);
        return tex;
    }

    // Safety-yellow / black diagonal hazard stripes, tiles seamlessly.
    static Texture2D MakeStripeTexture()
    {
        const int n = 32;
        Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        tex.name = "MenuStripes (runtime)";
        tex.wrapMode = TextureWrapMode.Repeat;
        tex.filterMode = FilterMode.Bilinear;
        Color32 yellow = new Color32(252, 199, 33, 255);   // #FCC721
        Color32 dark = new Color32(13, 15, 18, 255);       // #0D0F12
        Color32[] px = new Color32[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
                px[y * n + x] = (((x + y) / 8) % 2 == 0) ? yellow : dark;
        tex.SetPixels32(px);
        tex.Apply(false, false);
        return tex;
    }
}
