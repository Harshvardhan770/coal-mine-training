// =====================================================================================
//  SmokeMazeController.cs
//  CoalMineVR - Zero-visibility coal dust evacuation sequence
//  VIT Pune | CSE (AI & ML) | Guide: Prof. Kalyani Ghuge
//
//  Target: Unity 6 + URP 17, Android portrait (1080 x 1920 reference), 60 FPS.
//
//  ZERO-ASSET: canvases, layout, text, noise textures, chevron meshes and the audio cue are
//  all generated in code when StartSmokeEvacuation() runs, and destroyed again afterwards.
//
//  RENDER ORDER (the reason there are two canvases)
//   1. The mine, drawn by the camera as normal.
//   2. Smoke canvas: ScreenSpaceCamera, sorting order 50. It sits close to the lens.
//   3. Escape chevrons: world-space meshes, renderer sorting order 60, depth test off.
//      They draw OVER the smoke, as retro-reflective markers do under a cap lamp. A full-screen
//      overlay canvas would hide world objects, so the smoke cannot be an overlay.
//   4. Tactical HUD: ScreenSpaceOverlay, sorting order 99, one below the drill HUD (100), so
//      the drill's own buttons and toasts stay on top.
//
//  CAMERA: look is owned by MineSimulationManager (touch drag and gyroscope). This class only
//  reads the camera, so the two never fight over its rotation.
// =====================================================================================
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using TMPro;

[DisallowMultipleComponent]
public class SmokeMazeController : MonoBehaviour
{
    // ---------------------------------------------------------------- Inspector
    [Header("Timing")]
    [Tooltip("Seconds of air the trainee has to mark all checkpoints. The gauge starts when the first chevron appears.")]
    [SerializeField] private float airReserveSeconds = 45f;
    [SerializeField] private float smokeRushSeconds = 1.5f;
    [SerializeField] private float briefingSeconds = 2.5f;
    [SerializeField] private float smokeClearSeconds = 2.5f;

    [Header("Escape Chevrons")]
    [SerializeField] private float nodeDistance = 4f;
    [SerializeField] private float nodeScale = 0.7f;

    [Header("HUD")]
    [Tooltip("Distance from the top of the safe area, in 1080 x 1920 units. The default clears the drill HUD rows.")]
    [SerializeField] private float hudTopOffset = 462f;
    [SerializeField] private string alertHeader = "EMERGENCY ALERT: COAL DUST SURGE";

    // ---------------------------------------------------------------- Palette
    // Graphite panels keep contrast high without adding light to a scene meant to feel blind.
    // Each accent has one meaning only: yellow = instruction, red = danger, green = escape.
    private static readonly Color32 Graphite = new Color32(0x0D, 0x0F, 0x12, 0xFF);
    private static readonly Color32 SafetyYellow = new Color32(0xFC, 0xC7, 0x21, 0xFF);
    private static readonly Color32 HazardRed = new Color32(0xEB, 0x4D, 0x4B, 0xFF);
    private static readonly Color32 EscapeGreen = new Color32(0x2E, 0xD5, 0x73, 0xFF);
    private static readonly Color TextLight = new Color(0.92f, 0.93f, 0.94f);
    private static readonly Color TextMuted = new Color(0.6f, 0.63f, 0.67f);

    // Three checkpoints, offset left and right so the trainee must turn to find each one.
    // Portrait shows only about 17 degrees either side of centre, so all of these start off-screen.
    private static readonly float[] NodeYawOffsets = { -38f, 46f, -30f };
    private const int ChevronCount = 3;
    private const int VertsPerChevron = 8;

    // ---------------------------------------------------------------- Public state
    /// <summary>True from StartSmokeEvacuation() until the sequence succeeds or fails.</summary>
    public bool IsRunning { get { return running; } }
    /// <summary>True if the air gauge reached zero before all checkpoints were marked.</summary>
    public bool Failed { get; private set; }

    // ---------------------------------------------------------------- Runtime state
    private bool running;
    private Camera cam;
    private int nodesCleared;
    private float airRemaining;
    private float density;              // 0 = clear, 1 = full smoke
    private float flowBoost;            // extra scroll speed: the dust front rushing in
    private float breathPhase;
    private Vector2 nearOffset, farOffset;

    // Generated objects, all released by Cleanup().
    private readonly List<Texture2D> generatedTextures = new List<Texture2D>();
    private GameObject atmosphereRoot, hudRoot;
    private Material chevronMaterial;
    private AudioSource audioSource;
    private AudioClip markClip;

    // Atmosphere
    private Image smokeBase;
    private RawImage smokeFar, smokeNear, vignette;

    // HUD
    private CanvasGroup hudGroup;
    private RectTransform safeRoot;
    private Rect lastSafeArea;
    private Image alertBar;
    private TextMeshProUGUI gaugeValue, guidanceText;
    private RectTransform gaugeFill;
    private Image gaugeFillImage;
    private Image[] pips;
    private int lastGaugeTenths = -1;
    private int lastGuidanceState = -1;
    private float guidanceHoldUntil;

    // Current chevron
    private GameObject currentNode;
    private Mesh currentMesh;
    private Color32[] nodeColors;
    private int chevronFirstVertex;

    // =====================================================================================
    //  PUBLIC API
    // =====================================================================================
    public void StartSmokeEvacuation()
    {
        if (running) return;
        if (!isActiveAndEnabled)
        {
            Debug.LogError("[SmokeMaze] Component is disabled; cannot start.");
            return;
        }
        cam = Camera.main;
        if (cam == null)
        {
            Debug.LogError("[SmokeMaze] No camera tagged MainCamera; cannot start.");
            return;
        }

        Cleanup();
        Failed = false;
        nodesCleared = 0;
        airRemaining = airReserveSeconds;
        density = 0f;
        flowBoost = 1f;
        breathPhase = 0f;
        lastGaugeTenths = -1;
        lastGuidanceState = -1;
        guidanceHoldUntil = 0f;

        BuildAtmosphere();
        BuildHud();
        BuildAudio();

        running = true;
        StartCoroutine(SmokeAndEscapeSequence());
    }

    /// <summary>Ends the sequence immediately and releases everything it created.</summary>
    public void StopSmokeEvacuation()
    {
        StopAllCoroutines();
        running = false;
        Cleanup();
    }

    void OnDisable()
    {
        // Unity also calls this before OnDestroy, so a scene change cannot leak anything.
        StopSmokeEvacuation();
    }

    // =====================================================================================
    //  SEQUENCE
    // =====================================================================================
    IEnumerator SmokeAndEscapeSequence()
    {
        SetGuidance("ZERO VISIBILITY. STAY CALM. LOOK FOR THE GREEN REFLECTIVE MARKERS.", SafetyYellow);
        UpdateGauge();

        // The dust arrives fast: the trainee loses sight of the tunnel before reading the alert.
        float t = 0f;
        while (t < smokeRushSeconds)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / Mathf.Max(0.01f, smokeRushSeconds));
            density = k * k * (3f - 2f * k);
            hudGroup.alpha = k;
            yield return null;
        }
        density = 1f;
        hudGroup.alpha = 1f;

        yield return new WaitForSeconds(briefingSeconds);

        SpawnNextNode();
        while (nodesCleared < NodeYawOffsets.Length && airRemaining > 0f)
        {
            airRemaining -= Time.deltaTime;
            UpdateGauge();
            yield return null;
        }

        if (nodesCleared >= NodeYawOffsets.Length) yield return EscapeSuccessful();
        else yield return EscapeFailed();
    }

    IEnumerator EscapeSuccessful()
    {
        SetGuidance("FRESH-AIR POINT REACHED. DUST CLEARING - STAY ALERT.", EscapeGreen);
        yield return new WaitForSeconds(1.2f);

        // Clears slowly: dust settles, it does not switch off.
        float t = 0f;
        while (t < smokeClearSeconds)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / Mathf.Max(0.01f, smokeClearSeconds));
            density = 1f - k;
            hudGroup.alpha = 1f - k;
            yield return null;
        }
        running = false;
        Cleanup();
    }

    IEnumerator EscapeFailed()
    {
        DestroyCurrentNode();
        airRemaining = 0f;
        UpdateGauge();
        SetGuidance("AIR EXHAUSTED. OVERCOME BY COAL DUST.", HazardRed);
        yield return new WaitForSeconds(1.5f);

        // Report the failure, but hold the smoke so the caller can fade to black behind it.
        Failed = true;
        running = false;
        yield return new WaitForSeconds(4f);
        Cleanup();
    }

    // =====================================================================================
    //  PER-FRAME
    // =====================================================================================
    void Update()
    {
        if (atmosphereRoot == null) return;
        AnimateAtmosphere();
        if (!running) return;

        UpdateSafeArea();
        AnimateAlert();
        if (currentNode == null) return;

        AnimateNode();
        UpdateNodeGuidance();
        HandleTaps();
    }

    float Urgency()
    {
        return 1f - Mathf.Clamp01(airRemaining / Mathf.Max(0.01f, airReserveSeconds));
    }

    void AnimateAtmosphere()
    {
        float dt = Time.deltaTime;
        flowBoost = Mathf.MoveTowards(flowBoost, 0f, dt * 0.45f);

        // Two noise layers drift in different directions at different speeds, which gives depth
        // without particles. It costs two scrolling quads, so it holds 60 FPS on mobile.
        float speed = 1f + flowBoost * 14f;
        nearOffset += new Vector2(0.018f, -0.03f) * speed * dt;
        farOffset += new Vector2(-0.009f, -0.012f) * speed * dt;
        nearOffset.x = Mathf.Repeat(nearOffset.x, 1f);
        nearOffset.y = Mathf.Repeat(nearOffset.y, 1f);
        farOffset.x = Mathf.Repeat(farOffset.x, 1f);
        farOffset.y = Mathf.Repeat(farOffset.y, 1f);
        smokeNear.uvRect = new Rect(nearOffset.x, nearOffset.y, 1.2f, 2.1f);
        smokeFar.uvRect = new Rect(farOffset.x, farOffset.y, 0.7f, 1.2f);

        Color32 g = Graphite;
        smokeBase.color = new Color32(g.r, g.g, g.b, (byte)(density * 205f));
        smokeFar.color = new Color(0.05f, 0.05f, 0.05f, density * 0.75f);
        smokeNear.color = new Color(0.03f, 0.03f, 0.03f, density * 0.6f);

        // The vignette breathes, and the rate climbs from calm to panicked as air runs out.
        // Rate changes are integrated into a phase so the pulse never jumps.
        float urgency = Urgency();
        breathPhase += dt * Mathf.Lerp(1.6f, 4.8f, urgency);
        float breath = 0.5f + 0.5f * Mathf.Sin(breathPhase);
        Color tint = Color.Lerp(Color.black, new Color(0.28f, 0.02f, 0.01f), urgency);
        tint.a = density * Mathf.Lerp(0.55f, 0.95f, urgency) * (0.82f + 0.18f * breath);
        vignette.color = tint;
    }

    void AnimateAlert()
    {
        // Slow pulse normally, fast strobe in the last third of the air reserve.
        float rate = Urgency() > 0.66f ? 14f : 4f;
        Color c = HazardRed;
        c.a = 0.55f + 0.45f * Mathf.Sin(Time.time * rate);
        alertBar.color = c;
    }

    void UpdateSafeArea()
    {
        Rect sa = Screen.safeArea;
        if (sa == lastSafeArea || Screen.width <= 0 || Screen.height <= 0) return;
        lastSafeArea = sa;
        safeRoot.anchorMin = new Vector2(sa.xMin / Screen.width, sa.yMin / Screen.height);
        safeRoot.anchorMax = new Vector2(sa.xMax / Screen.width, sa.yMax / Screen.height);
        safeRoot.offsetMin = Vector2.zero;
        safeRoot.offsetMax = Vector2.zero;
    }

    void UpdateGauge()
    {
        float frac = Mathf.Clamp01(airRemaining / Mathf.Max(0.01f, airReserveSeconds));
        gaugeFill.anchorMax = new Vector2(Mathf.Max(0.002f, frac), 1f);

        Color col = frac > 0.5f
            ? Color.Lerp(SafetyYellow, EscapeGreen, (frac - 0.5f) * 2f)
            : Color.Lerp(HazardRed, SafetyYellow, frac * 2f);
        gaugeFillImage.color = col;

        // Rewrite the text at most ten times a second: TMP mesh rebuilds are the costly part.
        int tenths = Mathf.CeilToInt(Mathf.Max(0f, airRemaining) * 10f);
        if (tenths != lastGaugeTenths)
        {
            lastGaugeTenths = tenths;
            gaugeValue.text = (tenths / 10f).ToString("0.0") + " s";
            gaugeValue.color = frac < 0.34f ? (Color)HazardRed : TextLight;
        }
    }

    // =====================================================================================
    //  ESCAPE NODES
    // =====================================================================================
    void SpawnNextNode()
    {
        DestroyCurrentNode();
        if (cam == null || nodesCleared >= NodeYawOffsets.Length) return;

        Vector3 fwd = cam.transform.forward;
        fwd.y = 0f;
        if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
        fwd.Normalize();

        Vector3 dir = Quaternion.Euler(0f, NodeYawOffsets[nodesCleared], 0f) * fwd;
        Vector3 pos = cam.transform.position + dir * nodeDistance + Vector3.up * Random.Range(-0.25f, 0.35f);

        currentNode = new GameObject("EscapeChevron_" + nodesCleared);
        currentNode.transform.position = pos;
        currentNode.transform.localScale = Vector3.one * nodeScale;

        currentMesh = BuildChevronMesh();
        currentNode.AddComponent<MeshFilter>().sharedMesh = currentMesh;
        MeshRenderer mr = currentNode.AddComponent<MeshRenderer>();
        mr.sharedMaterial = GetChevronMaterial();
        mr.sortingOrder = 60;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
        lastGuidanceState = -1;
    }

    Material GetChevronMaterial()
    {
        if (chevronMaterial != null) return chevronMaterial;
        // UI/Default multiplies vertex colour, needs no texture, is in the default build shaders
        // and renders in URP's unlit pass. unity_GUIZTestMode = Always stops the coal ribs hiding
        // a marker, because the checkpoints are placed relative to the view, not the tunnel.
        Shader s = Shader.Find("UI/Default");
        if (s == null) s = Shader.Find("Sprites/Default");
        chevronMaterial = new Material(s);
        chevronMaterial.SetInt("unity_GUIZTestMode", (int)UnityEngine.Rendering.CompareFunction.Always);
        return chevronMaterial;
    }

    // One mesh holds halo, backing plate, border and chevrons. With depth test off, triangles
    // draw in list order, so the order they are added here is the visual stacking order.
    Mesh BuildChevronMesh()
    {
        List<Vector3> v = new List<Vector3>();
        List<Color32> c = new List<Color32>();
        List<int> tri = new List<int>();

        // Soft glow from a vertex-coloured fan: a radial gradient with no texture.
        const int segments = 28;
        const float haloRadius = 1.45f;
        Color32 haloCentre = new Color32(EscapeGreen.r, EscapeGreen.g, EscapeGreen.b, 120);
        Color32 haloEdge = new Color32(EscapeGreen.r, EscapeGreen.g, EscapeGreen.b, 0);
        v.Add(new Vector3(0f, 0.08f, 0f));
        c.Add(haloCentre);
        for (int i = 0; i < segments; i++)
        {
            float a = Mathf.PI * 2f * i / segments;
            v.Add(new Vector3(Mathf.Cos(a) * haloRadius, 0.08f + Mathf.Sin(a) * haloRadius, 0f));
            c.Add(haloEdge);
            tri.Add(0);
            tri.Add(1 + i);
            tri.Add(1 + (i + 1) % segments);
        }

        // Graphite plate with a safety-yellow frame, like a real reflective roadway board.
        const float px = 0.6f, pBottom = -0.62f, pTop = 0.78f, frame = 0.045f;
        AddQuad(v, c, tri, new Vector2(-px, pBottom), new Vector2(px, pBottom), new Vector2(px, pTop), new Vector2(-px, pTop), new Color32(0x0D, 0x0F, 0x12, 235));
        AddQuad(v, c, tri, new Vector2(-px, pTop - frame), new Vector2(px, pTop - frame), new Vector2(px, pTop), new Vector2(-px, pTop), SafetyYellow);
        AddQuad(v, c, tri, new Vector2(-px, pBottom), new Vector2(px, pBottom), new Vector2(px, pBottom + frame), new Vector2(-px, pBottom + frame), SafetyYellow);
        AddQuad(v, c, tri, new Vector2(-px, pBottom), new Vector2(-px + frame, pBottom), new Vector2(-px + frame, pTop), new Vector2(-px, pTop), SafetyYellow);
        AddQuad(v, c, tri, new Vector2(px - frame, pBottom), new Vector2(px, pBottom), new Vector2(px, pTop), new Vector2(px - frame, pTop), SafetyYellow);

        // Three stacked chevrons pointing up: "proceed ahead" in mine signage.
        chevronFirstVertex = v.Count;
        const float halfWidth = 0.42f, rise = 0.24f, thickness = 0.14f, spacing = 0.33f;
        for (int i = 0; i < ChevronCount; i++)
        {
            float y = -0.46f + i * spacing;
            AddQuad(v, c, tri, new Vector2(-halfWidth, y), new Vector2(0f, y + rise), new Vector2(0f, y + rise + thickness), new Vector2(-halfWidth, y + thickness), EscapeGreen);
            AddQuad(v, c, tri, new Vector2(0f, y + rise), new Vector2(halfWidth, y), new Vector2(halfWidth, y + thickness), new Vector2(0f, y + rise + thickness), EscapeGreen);
        }

        Mesh m = new Mesh();
        m.name = "EscapeChevronMesh";
        m.SetVertices(v);
        m.SetColors(c);
        m.SetTriangles(tri, 0);
        m.RecalculateBounds();
        m.MarkDynamic();
        nodeColors = c.ToArray();
        return m;
    }

    static void AddQuad(List<Vector3> v, List<Color32> c, List<int> tri, Vector2 a, Vector2 b, Vector2 d, Vector2 e, Color32 col)
    {
        int s = v.Count;
        v.Add(a); v.Add(b); v.Add(d); v.Add(e);
        c.Add(col); c.Add(col); c.Add(col); c.Add(col);
        tri.Add(s); tri.Add(s + 1); tri.Add(s + 2);
        tri.Add(s); tri.Add(s + 2); tri.Add(s + 3);
    }

    void AnimateNode()
    {
        Transform nt = currentNode.transform;
        Vector3 toNode = nt.position - cam.transform.position;
        if (toNode.sqrMagnitude > 0.001f) nt.rotation = Quaternion.LookRotation(toNode, Vector3.up);
        nt.localScale = Vector3.one * nodeScale * (1f + 0.06f * Mathf.Sin(Time.time * 6f));

        // A light sweep climbs the chevrons, like a lamp catching reflective tape.
        Color32 green = EscapeGreen;
        for (int i = 0; i < ChevronCount; i++)
        {
            float wave = 0.5f + 0.5f * Mathf.Sin(Time.time * 5f - i * 1.2f);
            Color32 col = Color32.Lerp(new Color32(20, 120, 62, 255), new Color32((byte)Mathf.Min(255, green.r + 120), 255, (byte)Mathf.Min(255, green.b + 90), 255), wave);
            int start = chevronFirstVertex + i * VertsPerChevron;
            for (int k = 0; k < VertsPerChevron; k++) nodeColors[start + k] = col;
        }
        currentMesh.colors32 = nodeColors;
    }

    void UpdateNodeGuidance()
    {
        if (Time.time < guidanceHoldUntil) return;

        Vector3 vp = cam.WorldToViewportPoint(currentNode.transform.position);
        bool onScreen = vp.z > 0f && vp.x > 0.04f && vp.x < 0.96f && vp.y > 0.04f && vp.y < 0.96f;

        int state;
        if (onScreen) state = 0;
        else
        {
            Vector3 f = cam.transform.forward; f.y = 0f;
            Vector3 d = currentNode.transform.position - cam.transform.position; d.y = 0f;
            state = Vector3.SignedAngle(f, d, Vector3.up) < 0f ? 1 : 2;
        }
        if (state == lastGuidanceState) return;
        lastGuidanceState = state;

        string where = "CHECKPOINT " + (nodesCleared + 1) + " / " + NodeYawOffsets.Length;
        if (state == 0) SetGuidance("TAP THE GREEN CHEVRON  -  " + where, EscapeGreen);
        else if (state == 1) SetGuidance("<<  TURN LEFT  -  " + where, SafetyYellow);
        else SetGuidance("TURN RIGHT  >>  -  " + where, SafetyYellow);
    }

    void HandleTaps()
    {
        Touchscreen ts = Touchscreen.current;
        if (ts != null)
        {
            // Checked per finger, so the trainee can tap while the other thumb holds the joystick.
            foreach (TouchControl t in ts.touches)
            {
                if (t.press.wasPressedThisFrame && TryMarkNode(t.position.ReadValue())) return;
            }
        }
        Pointer p = Pointer.current;
        if (p != null && !(p is Touchscreen) && p.press.wasPressedThisFrame) TryMarkNode(p.position.ReadValue());
    }

    // Tests against the projected screen position, so no collider or raycaster is needed and the
    // tap target stays a usable size for a gloved, shaking thumb at any distance.
    bool TryMarkNode(Vector2 screenPos)
    {
        if (currentNode == null) return false;
        Vector3 sp = cam.WorldToScreenPoint(currentNode.transform.position);
        if (sp.z <= 0f) return false;
        float radius = Mathf.Min(Screen.width, Screen.height) * 0.16f;
        if ((new Vector2(sp.x, sp.y) - screenPos).sqrMagnitude > radius * radius) return false;
        if (IsOverOtherUI(screenPos)) return false;

        nodesCleared++;
        if (pips != null && nodesCleared - 1 < pips.Length) pips[nodesCleared - 1].color = EscapeGreen;
        if (audioSource != null && markClip != null) audioSource.PlayOneShot(markClip);

        if (nodesCleared < NodeYawOffsets.Length)
        {
            SetGuidance("CHECKPOINT " + nodesCleared + " MARKED. FIND THE NEXT CHEVRON.", EscapeGreen);
            guidanceHoldUntil = Time.time + 1.2f;
            SpawnNextNode();
        }
        else DestroyCurrentNode();
        return true;
    }

    // This class has no raycast targets, so any hit belongs to another button such as the
    // drill's action button. That button keeps the tap.
    bool IsOverOtherUI(Vector2 screenPos)
    {
        EventSystem es = EventSystem.current;
        if (es == null) return false;
        PointerEventData ped = new PointerEventData(es) { position = screenPos };
        List<RaycastResult> hits = new List<RaycastResult>();
        es.RaycastAll(ped, hits);
        return hits.Count > 0;
    }

    void SetGuidance(string text, Color col)
    {
        if (guidanceText == null) return;
        guidanceText.text = text;
        guidanceText.color = col;
    }

    void DestroyCurrentNode()
    {
        if (currentNode != null) Destroy(currentNode);
        if (currentMesh != null) Destroy(currentMesh);
        currentNode = null;
        currentMesh = null;
        nodeColors = null;
    }

    // =====================================================================================
    //  BUILD: ATMOSPHERE
    // =====================================================================================
    void BuildAtmosphere()
    {
        atmosphereRoot = new GameObject("SmokeAtmosphereCanvas");
        Canvas canvas = atmosphereRoot.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceCamera;
        canvas.worldCamera = cam;
        canvas.planeDistance = Mathf.Max(cam.nearClipPlane + 0.1f, 0.25f);
        canvas.sortingOrder = 50;      // below the chevron renderers (60)
        AddScaler(atmosphereRoot);

        Texture2D nearTex = MakeSmokeTexture(11);
        Texture2D farTex = MakeSmokeTexture(47);
        Texture2D vigTex = MakeTexture(128, TextureWrapMode.Clamp, (x, y) =>
        {
            float r = new Vector2((x + 0.5f) / 64f - 1f, (y + 0.5f) / 64f - 1f).magnitude;
            return new Color(1f, 1f, 1f, Mathf.Pow(Mathf.SmoothStep(0.3f, 1.2f, r), 1.3f));
        });

        // Back to front: solid graphite dust, slow far smoke, faster near smoke, breathing vignette.
        RectTransform baseRT = NewRect("DustBase", atmosphereRoot.transform);
        Stretch(baseRT, -60f);
        smokeBase = baseRT.gameObject.AddComponent<Image>();
        smokeBase.raycastTarget = false;
        smokeFar = AddRawLayer("SmokeFar", farTex);
        smokeNear = AddRawLayer("SmokeNear", nearTex);
        vignette = AddRawLayer("BreathingVignette", vigTex);
    }

    RawImage AddRawLayer(string name, Texture2D tex)
    {
        RectTransform rt = NewRect(name, atmosphereRoot.transform);
        Stretch(rt, -60f);
        RawImage img = rt.gameObject.AddComponent<RawImage>();
        img.texture = tex;
        img.raycastTarget = false;
        img.color = Color.clear;
        return img;
    }

    Texture2D MakeSmokeTexture(int seed)
    {
        const int size = 128;
        return MakeTexture(size, TextureWrapMode.Repeat, (x, y) =>
        {
            float n = Fbm((float)x / size, (float)y / size, 4, 4, seed);
            return new Color(1f, 1f, 1f, Mathf.SmoothStep(0.32f, 0.72f, n));
        });
    }

    Texture2D MakeTexture(int size, TextureWrapMode wrap, System.Func<int, int, Color> pixel)
    {
        Texture2D t = new Texture2D(size, size, TextureFormat.RGBA32, false);
        t.wrapMode = wrap;
        t.filterMode = FilterMode.Bilinear;
        Color[] px = new Color[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
                px[y * size + x] = pixel(x, y);
        t.SetPixels(px);
        t.Apply(false, true);          // true frees the CPU copy once it is on the GPU
        generatedTextures.Add(t);
        return t;
    }

    // Noise wraps at the texture edge, so the scrolling smoke has no visible seam.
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

    static float ValueNoise(float x, float y, int period, int seed)
    {
        int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
        float fx = x - x0, fy = y - y0;
        fx = fx * fx * (3f - 2f * fx);
        fy = fy * fy * (3f - 2f * fy);
        int xa = ((x0 % period) + period) % period, xb = (xa + 1) % period;
        int ya = ((y0 % period) + period) % period, yb = (ya + 1) % period;
        return Mathf.Lerp(Mathf.Lerp(Hash(xa, ya, seed), Hash(xb, ya, seed), fx),
                          Mathf.Lerp(Hash(xa, yb, seed), Hash(xb, yb, seed), fx), fy);
    }

    static float Fbm(float u, float v, int basePeriod, int octaves, int seed)
    {
        float sum = 0f, amp = 0.5f, norm = 0f;
        int per = basePeriod;
        for (int i = 0; i < octaves; i++)
        {
            sum += amp * ValueNoise(u * per, v * per, per, seed + i * 31);
            norm += amp;
            amp *= 0.5f;
            per *= 2;
        }
        return sum / norm;
    }

    // =====================================================================================
    //  BUILD: TACTICAL HUD
    // =====================================================================================
    void BuildHud()
    {
        hudRoot = new GameObject("SmokeHudCanvas");
        Canvas canvas = hudRoot.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 99;      // the drill HUD (100) stays on top
        AddScaler(hudRoot);

        safeRoot = NewRect("SafeArea", hudRoot.transform);
        Stretch(safeRoot, 0f);
        lastSafeArea = new Rect(-1f, -1f, 0f, 0f);
        UpdateSafeArea();

        // A column in the free band below the drill HUD rows. All of it is non-interactive:
        // nothing here should catch a tap meant for a chevron.
        RectTransform column = NewRect("TacticalColumn", safeRoot);
        column.anchorMin = new Vector2(0f, 1f);
        column.anchorMax = new Vector2(1f, 1f);
        column.pivot = new Vector2(0.5f, 1f);
        column.anchoredPosition = new Vector2(0f, -hudTopOffset);
        column.sizeDelta = new Vector2(-40f, 330f);
        hudGroup = column.gameObject.AddComponent<CanvasGroup>();
        hudGroup.alpha = 0f;
        hudGroup.interactable = false;
        hudGroup.blocksRaycasts = false;

        VerticalLayoutGroup vlg = column.gameObject.AddComponent<VerticalLayoutGroup>();
        vlg.spacing = 8f;
        vlg.childAlignment = TextAnchor.UpperCenter;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        BuildAlertPanel(column);
        BuildGaugePanel(column);
        BuildGuidancePanel(column);
    }

    void BuildAlertPanel(RectTransform column)
    {
        RectTransform panel = NewPanel("AlertPanel", column, 112f);

        // Hazard tape along the top edge: recognised before any text is read.
        Texture2D stripes = MakeTexture(32, TextureWrapMode.Repeat, (x, y) =>
            ((x + y) / 16) % 2 == 0 ? new Color(1f, 1f, 1f, 1f) : new Color(1f, 1f, 1f, 0f));
        RectTransform tape = NewRect("HazardTape", panel);
        tape.anchorMin = new Vector2(0f, 1f);
        tape.anchorMax = new Vector2(1f, 1f);
        tape.pivot = new Vector2(0.5f, 1f);
        tape.anchoredPosition = Vector2.zero;
        tape.sizeDelta = new Vector2(0f, 16f);
        RawImage tapeImg = tape.gameObject.AddComponent<RawImage>();
        tapeImg.texture = stripes;
        tapeImg.color = SafetyYellow;
        tapeImg.uvRect = new Rect(0f, 0f, 32f, 0.5f);
        tapeImg.raycastTarget = false;

        RectTransform bar = NewRect("AlertBar", panel);
        bar.anchorMin = Vector2.zero;
        bar.anchorMax = new Vector2(0f, 1f);
        bar.pivot = new Vector2(0f, 0.5f);
        bar.offsetMin = new Vector2(0f, 0f);
        bar.offsetMax = new Vector2(14f, -16f);
        alertBar = bar.gameObject.AddComponent<Image>();
        alertBar.color = HazardRed;
        alertBar.raycastTarget = false;

        TextMeshProUGUI header = AddText("AlertHeader", panel, alertHeader, 40f, SafetyYellow, TextAlignmentOptions.Left, FontStyles.Bold);
        RectTransform hrt = header.rectTransform;
        Stretch(hrt, 0f);
        hrt.offsetMin = new Vector2(34f, 4f);
        hrt.offsetMax = new Vector2(-16f, -18f);
        header.enableAutoSizing = true;
        header.fontSizeMin = 28f;
        header.fontSizeMax = 40f;
    }

    void BuildGaugePanel(RectTransform column)
    {
        RectTransform panel = NewPanel("AirGaugePanel", column, 106f);

        TextMeshProUGUI label = AddText("GaugeLabel", panel, "AIR RESERVE  -  DUST EXPOSURE", 25f, TextMuted, TextAlignmentOptions.Left, FontStyles.Bold);
        PlaceTopBand(label.rectTransform, 22f, -190f);

        gaugeValue = AddText("GaugeValue", panel, "", 36f, TextLight, TextAlignmentOptions.Right, FontStyles.Bold);
        RectTransform vrt = gaugeValue.rectTransform;
        vrt.anchorMin = new Vector2(1f, 1f);
        vrt.anchorMax = new Vector2(1f, 1f);
        vrt.pivot = new Vector2(1f, 1f);
        vrt.anchoredPosition = new Vector2(-22f, -8f);
        vrt.sizeDelta = new Vector2(180f, 48f);

        RectTransform track = NewRect("GaugeTrack", panel);
        track.anchorMin = Vector2.zero;
        track.anchorMax = new Vector2(1f, 0f);
        track.pivot = new Vector2(0.5f, 0f);
        track.anchoredPosition = new Vector2(0f, 14f);
        track.sizeDelta = new Vector2(-44f, 28f);
        Image trackImg = track.gameObject.AddComponent<Image>();
        trackImg.color = new Color(1f, 1f, 1f, 0.08f);
        trackImg.raycastTarget = false;

        gaugeFill = NewRect("GaugeFill", track);
        Stretch(gaugeFill, 0f);
        gaugeFillImage = gaugeFill.gameObject.AddComponent<Image>();
        gaugeFillImage.raycastTarget = false;

        // Segment ticks make it read as a physical instrument, and easier to judge at a glance.
        for (int i = 1; i < 10; i++)
        {
            RectTransform tick = NewRect("Tick", track);
            tick.anchorMin = new Vector2(i / 10f, 0f);
            tick.anchorMax = new Vector2(i / 10f, 1f);
            tick.pivot = new Vector2(0.5f, 0.5f);
            tick.anchoredPosition = Vector2.zero;
            tick.sizeDelta = new Vector2(4f, 0f);
            Image ti = tick.gameObject.AddComponent<Image>();
            ti.color = Graphite;
            ti.raycastTarget = false;
        }
    }

    void BuildGuidancePanel(RectTransform column)
    {
        RectTransform panel = NewPanel("GuidancePanel", column, 96f);

        guidanceText = AddText("Guidance", panel, "", 30f, SafetyYellow, TextAlignmentOptions.Left, FontStyles.Bold);
        RectTransform grt = guidanceText.rectTransform;
        Stretch(grt, 0f);
        grt.offsetMin = new Vector2(22f, 4f);
        grt.offsetMax = new Vector2(-170f, -4f);
        guidanceText.enableAutoSizing = true;
        guidanceText.fontSizeMin = 24f;
        guidanceText.fontSizeMax = 30f;

        RectTransform row = NewRect("CheckpointPips", panel);
        row.anchorMin = new Vector2(1f, 0.5f);
        row.anchorMax = new Vector2(1f, 0.5f);
        row.pivot = new Vector2(1f, 0.5f);
        row.anchoredPosition = new Vector2(-20f, 0f);
        row.sizeDelta = new Vector2(132f, 18f);
        HorizontalLayoutGroup hlg = row.gameObject.AddComponent<HorizontalLayoutGroup>();
        hlg.spacing = 6f;
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = true;
        hlg.childForceExpandHeight = true;

        pips = new Image[NodeYawOffsets.Length];
        for (int i = 0; i < pips.Length; i++)
        {
            RectTransform pip = NewRect("Pip" + i, row);
            pips[i] = pip.gameObject.AddComponent<Image>();
            pips[i].color = new Color(1f, 1f, 1f, 0.16f);
            pips[i].raycastTarget = false;
        }
    }

    // ---------------------------------------------------------------- UI helpers
    static void AddScaler(GameObject canvasObject)
    {
        CanvasScaler scaler = canvasObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080f, 1920f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
    }

    static RectTransform NewRect(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    static void Stretch(RectTransform rt, float inset)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = new Vector2(inset, inset);
        rt.offsetMax = new Vector2(-inset, -inset);
    }

    static void PlaceTopBand(RectTransform rt, float left, float right)
    {
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.offsetMin = new Vector2(left, -50f);
        rt.offsetMax = new Vector2(right, -12f);
    }

    static RectTransform NewPanel(string name, Transform parent, float height)
    {
        RectTransform rt = NewRect(name, parent);
        Image img = rt.gameObject.AddComponent<Image>();
        Color32 g = Graphite;
        img.color = new Color32(g.r, g.g, g.b, 240);
        img.raycastTarget = false;
        LayoutElement le = rt.gameObject.AddComponent<LayoutElement>();
        le.minHeight = height;
        le.preferredHeight = height;
        return rt;
    }

    static TextMeshProUGUI AddText(string name, Transform parent, string text, float size, Color col, TextAlignmentOptions align, FontStyles style)
    {
        RectTransform rt = NewRect(name, parent);
        TextMeshProUGUI t = rt.gameObject.AddComponent<TextMeshProUGUI>();
        t.text = text;
        t.fontSize = size;
        t.color = col;
        t.alignment = align;
        t.fontStyle = style;
        t.raycastTarget = false;
        t.textWrappingMode = TextWrappingModes.Normal;
        return t;
    }

    // =====================================================================================
    //  AUDIO
    // =====================================================================================
    // One short two-note cue confirms each marked checkpoint, even with the phone held away.
    void BuildAudio()
    {
        audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 0f;

        const int rate = 44100;
        int n = Mathf.CeilToInt(rate * 0.28f);
        float[] d = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / rate;
            float hz = t < 0.09f ? 880f : 1318.5f;
            d[i] = Mathf.Sin(2f * Mathf.PI * hz * t) * 0.4f * Mathf.Exp(-t * 7f);
        }
        markClip = AudioClip.Create("SmokeMazeMark", n, 1, rate, false);
        markClip.SetData(d, 0);
    }

    // =====================================================================================
    //  CLEANUP
    // =====================================================================================
    // Runtime textures, meshes, materials and clips are not freed by destroying their users,
    // so each is released explicitly here. Safe to call repeatedly.
    void Cleanup()
    {
        DestroyCurrentNode();
        if (atmosphereRoot != null) Destroy(atmosphereRoot);
        if (hudRoot != null) Destroy(hudRoot);
        atmosphereRoot = null;
        hudRoot = null;
        pips = null;

        foreach (Texture2D t in generatedTextures) if (t != null) Destroy(t);
        generatedTextures.Clear();

        if (chevronMaterial != null) Destroy(chevronMaterial);
        chevronMaterial = null;
        if (audioSource != null) Destroy(audioSource);
        audioSource = null;
        if (markClip != null) Destroy(markClip);
        markClip = null;
    }
}
