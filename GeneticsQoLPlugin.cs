using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace GeneticsQoL
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    public class GeneticsQoLPlugin : BaseUnityPlugin
    {
        public const string PluginGuid = "com.local.808sgenetics.qol";
        public const string PluginName = "808s&Genetics QoL";
        public const string PluginVersion = "1.1.1";

        internal static ManualLogSource Log;
        internal static Harmony HarmonyInstance;
        internal static ConfigEntry<KeyCode> CfgCandidateKey;
        internal static ConfigEntry<KeyCode> CfgCandidateAltKey;

        private void Awake()
        {
            Log = Logger;
            CfgCandidateKey = Config.Bind("Hotkeys", "ToggleCandidateKey", KeyCode.Tab, "Primary hotkey to toggle Candidate Genotype mode.");
            CfgCandidateAltKey = Config.Bind("Hotkeys", "ToggleCandidateAltKey", KeyCode.C, "Secondary hotkey to toggle Candidate Genotype mode (set to None to disable).");
            HarmonyInstance = new Harmony(PluginGuid);

            try
            {
                HarmonyInstance.PatchAll(typeof(Patches));
                Log.LogInfo("Harmony patches applied successfully.");
            }
            catch (Exception ex)
            {
                Log.LogError("Failed to apply Harmony patches: " + ex);
            }

            if (QoLController.Instance == null)
            {
                gameObject.AddComponent<QoLController>();
            }

            SceneManager.sceneLoaded += OnSceneLoaded;
            WindowResizer.EnsureResizable();
            Log.LogInfo(string.Format("{0} v{1} initialized.", PluginName, PluginVersion));
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            CanvasHelper.EnsureExpandScalers();
            if (QoLController.Instance != null)
            {
                QoLController.Instance.OnSceneChanged(scene.name);
            }
        }
    }

    internal static class WindowResizer
    {
        private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        [DllImport("kernel32.dll")]
        private static extern uint GetCurrentProcessId();

        [DllImport("user32.dll")]
        private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

        [DllImport("user32.dll")]
        private static extern bool IsWindowVisible(IntPtr hWnd);

        [DllImport("user32.dll", EntryPoint = "GetWindowLong")]
        private static extern int GetWindowLong32(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll", EntryPoint = "SetWindowLong")]
        private static extern int SetWindowLong32(IntPtr hWnd, int nIndex, int dwNewLong);

        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtr")]
        private static extern IntPtr GetWindowLongPtr64(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtr")]
        private static extern IntPtr SetWindowLongPtr64(IntPtr hWnd, int nIndex, IntPtr dwNewLong);

        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

        private const int GWL_STYLE = -16;
        private const long WS_THICKFRAME = 0x00040000L;
        private const long WS_MAXIMIZEBOX = 0x00010000L;
        private const long WS_RESIZE_FLAGS = WS_THICKFRAME | WS_MAXIMIZEBOX;
        private const uint SWP_NOSIZE = 0x0001;
        private const uint SWP_NOMOVE = 0x0002;
        private const uint SWP_NOZORDER = 0x0004;
        private const uint SWP_FRAMECHANGED = 0x0020;
        private const uint SWP_FLAGS = SWP_NOMOVE | SWP_NOSIZE | SWP_NOZORDER | SWP_FRAMECHANGED;

        private static IntPtr cachedHwnd = IntPtr.Zero;
        private static bool loggedEnabled;

        private static long GetStyle(IntPtr hWnd)
        {
            if (IntPtr.Size == 8)
            {
                return GetWindowLongPtr64(hWnd, GWL_STYLE).ToInt64();
            }
            return (long)GetWindowLong32(hWnd, GWL_STYLE);
        }

        private static void SetStyle(IntPtr hWnd, long style)
        {
            if (IntPtr.Size == 8)
            {
                SetWindowLongPtr64(hWnd, GWL_STYLE, new IntPtr(style));
            }
            else
            {
                SetWindowLong32(hWnd, GWL_STYLE, unchecked((int)style));
            }
        }

        private static IntPtr FindUnityWindow()
        {
            if (cachedHwnd != IntPtr.Zero && IsWindowVisible(cachedHwnd))
            {
                return cachedHwnd;
            }

            uint myPid = GetCurrentProcessId();
            IntPtr found = IntPtr.Zero;
            StringBuilder sb = new StringBuilder(64);

            EnumWindows(delegate (IntPtr hWnd, IntPtr lParam)
            {
                if (!IsWindowVisible(hWnd)) return true;
                uint pid;
                GetWindowThreadProcessId(hWnd, out pid);
                if (pid != myPid) return true;

                sb.Length = 0;
                int len = GetClassName(hWnd, sb, sb.Capacity);
                if (len > 0 && sb.ToString() == "UnityWndClass")
                {
                    found = hWnd;
                    return false;
                }
                return true;
            }, IntPtr.Zero);

            cachedHwnd = found;
            return found;
        }

        public static void EnsureResizable()
        {
            try
            {
                if (Screen.fullScreen) return;
                IntPtr hWnd = FindUnityWindow();
                if (hWnd == IntPtr.Zero) return;

                long style = GetStyle(hWnd);
                if ((style & WS_RESIZE_FLAGS) != WS_RESIZE_FLAGS)
                {
                    SetStyle(hWnd, style | WS_RESIZE_FLAGS);
                    SetWindowPos(hWnd, IntPtr.Zero, 0, 0, 0, 0, SWP_FLAGS);
                    if (!loggedEnabled && GeneticsQoLPlugin.Log != null)
                    {
                        loggedEnabled = true;
                        GeneticsQoLPlugin.Log.LogInfo("Window resize frame enabled (WS_THICKFRAME | WS_MAXIMIZEBOX).");
                    }
                }
            }
            catch (Exception ex)
            {
                if (GeneticsQoLPlugin.Log != null)
                {
                    GeneticsQoLPlugin.Log.LogWarning("WindowResizer error: " + ex.Message);
                }
            }
        }
    }

    internal static class CanvasHelper
    {
        public static void EnsureExpandScalers()
        {
            try
            {
                CanvasScaler[] scalers = UnityEngine.Object.FindObjectsOfType<CanvasScaler>();
                for (int i = 0; i < scalers.Length; i++)
                {
                    CanvasScaler s = scalers[i];
                    if (s == null) continue;
                    if (s.uiScaleMode == CanvasScaler.ScaleMode.ScaleWithScreenSize
                        && s.screenMatchMode == CanvasScaler.ScreenMatchMode.MatchWidthOrHeight)
                    {
                        s.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
                    }
                }
            }
            catch (Exception)
            {
            }
        }
    }

    internal static class Patches
    {
        [HarmonyPatch(typeof(Family), "Start")]
        [HarmonyPostfix]
        private static void Family_Start_Postfix(Family __instance)
        {
            try
            {
                CanvasHelper.EnsureExpandScalers();
                if (QoLController.Instance != null)
                {
                    QoLController.Instance.AttachToFamily(__instance);
                    QoLController.Instance.ScheduleWindowResizeReapply(1.0f);
                }
            }
            catch (Exception ex)
            {
                GeneticsQoLPlugin.Log.LogError("Family.Start Postfix error: " + ex);
            }
        }

        [HarmonyPatch(typeof(Family), "ClearAll")]
        [HarmonyPostfix]
        private static void Family_ClearAll_Postfix(Family __instance)
        {
            try
            {
                if (QoLController.Instance != null)
                {
                    QoLController.Instance.OnFamilyClearAll(__instance);
                }
            }
            catch (Exception ex)
            {
                GeneticsQoLPlugin.Log.LogError("Family.ClearAll Postfix error: " + ex);
            }
        }

        [HarmonyPatch(typeof(Family), "UpdateCounters", new Type[] { typeof(int) })]
        [HarmonyPostfix]
        private static void Family_UpdateCounters_Postfix(Family __instance, int index)
        {
            try
            {
                if (QoLController.Instance != null)
                {
                    QoLController.Instance.OnCountersUpdated(__instance, index);
                }
            }
            catch (Exception ex)
            {
                GeneticsQoLPlugin.Log.LogError("Family.UpdateCounters Postfix error: " + ex);
            }
        }

        [HarmonyPatch(typeof(Individual), "OnPointerClick", new Type[] { typeof(PointerEventData) })]
        [HarmonyPrefix]
        private static bool Individual_OnPointerClick_Prefix(Individual __instance, PointerEventData eventData)
        {
            try
            {
                if (QoLController.Instance != null && QoLController.Instance.IsActiveForCurrentFamily())
                {
                    return QoLController.Instance.HandleCellClick(__instance, eventData);
                }
            }
            catch (Exception ex)
            {
                GeneticsQoLPlugin.Log.LogError("Individual.OnPointerClick Prefix error: " + ex);
            }
            return true;
        }

        [HarmonyPatch(typeof(GeneButtons), "SetGenotype", new Type[] { typeof(string), typeof(Phenotype), typeof(Color) })]
        [HarmonyPrefix]
        private static bool GeneButtons_SetGenotype_Prefix(string genotype, Phenotype phenotype, Color color)
        {
            try
            {
                if (QoLController.Instance != null && QoLController.Instance.IsActiveForCurrentFamily())
                {
                    return QoLController.Instance.HandleSetGenotype(genotype, phenotype, color);
                }
            }
            catch (Exception ex)
            {
                GeneticsQoLPlugin.Log.LogError("GeneButtons.SetGenotype Prefix error: " + ex);
            }
            return true;
        }

        [HarmonyPatch(typeof(GeneButtons), "SetMark", new Type[] { typeof(string) })]
        [HarmonyPrefix]
        private static bool GeneButtons_SetMark_Prefix(string helpText)
        {
            try
            {
                if (QoLController.Instance != null && QoLController.Instance.IsActiveForCurrentFamily())
                {
                    return QoLController.Instance.HandleSetMark(helpText);
                }
            }
            catch (Exception ex)
            {
                GeneticsQoLPlugin.Log.LogError("GeneButtons.SetMark Prefix error: " + ex);
            }
            return true;
        }

        [HarmonyPatch(typeof(ToggleFullscreenButton), "ToggleFullscreen", new Type[] { })]
        [HarmonyPostfix]
        private static void ToggleFullscreenButton_ToggleFullscreen_Postfix()
        {
            try
            {
                if (QoLController.Instance != null)
                {
                    QoLController.Instance.ScheduleWindowResizeReapply(1.2f);
                }
                else
                {
                    WindowResizer.EnsureResizable();
                }
            }
            catch (Exception ex)
            {
                GeneticsQoLPlugin.Log.LogError("ToggleFullscreenButton.ToggleFullscreen Postfix error: " + ex);
            }
        }
    }

    internal class NativeStyle
    {
        public Sprite ButtonSprite;
        public Image.Type ImageType = Image.Type.Simple;
        public float PixelsPerUnitMultiplier = 1f;
        public Color CardBgColor = new Color(0.98f, 0.98f, 0.98f, 1f);
        public Color InkTextColor = new Color(0.18f, 0.19f, 0.22f, 1f);
        public Color MutedTextColor = new Color(0.45f, 0.48f, 0.52f, 0.92f);

        public bool HasShadow = true;
        public Color ShadowColor = new Color(0f, 0f, 0f, 0.22f);
        public Vector2 ShadowDistance = new Vector2(3f, -3f);

        public bool HasOutline = true;
        public Color OutlineColor = new Color(0.76f, 0.78f, 0.82f, 0.9f);
        public Vector2 OutlineDistance = new Vector2(1f, -1f);

        // Vanilla game palette sampled from ColorManager.instance.colorList
        public Color PalGray = new Color(0.55f, 0.55f, 0.55f, 1f);
        public Color PalRed = new Color(0.85f, 0.33f, 0.31f, 1f);
        public Color PalGreen = new Color(0.36f, 0.72f, 0.36f, 1f);
        public Color PalYellow = new Color(0.90f, 0.72f, 0.30f, 1f);
        public Color PalBlue = new Color(0.29f, 0.56f, 0.85f, 1f);
        public Color PalInk = new Color(0.17f, 0.18f, 0.20f, 1f);

        public static float Luminance(Color c)
        {
            return 0.299f * c.r + 0.587f * c.g + 0.114f * c.b;
        }

        public static Color Darken(Color c, float factor)
        {
            return new Color(
                Mathf.Clamp01(c.r * factor),
                Mathf.Clamp01(c.g * factor),
                Mathf.Clamp01(c.b * factor),
                c.a);
        }

        public static Color ContrastTextFor(Color bg, Color darkInk)
        {
            return Luminance(bg) > 0.60f ? darkInk : Color.white;
        }

        public static NativeStyle Sample(Family family)
        {
            NativeStyle st = new NativeStyle();

            // 1. Sample palette from ColorManager
            try
            {
                if (ColorManager.instance != null && ColorManager.instance.colorList != null)
                {
                    List<Color> list = ColorManager.instance.colorList;
                    if (list.Count > 0) st.PalGray = list[0];
                    if (list.Count > 1) st.PalRed = list[1];
                    if (list.Count > 2) st.PalGreen = list[2];
                    if (list.Count > 3) st.PalYellow = list[3];
                    if (list.Count > 4) st.PalBlue = list[4];
                }
            }
            catch (Exception)
            {
            }

            // 2. Sample button visual template (prefer OtherButtons -> GeneButtons -> Individual)
            Component sampleComp = null;
            OtherButtons[] others = UnityEngine.Object.FindObjectsOfType<OtherButtons>();
            for (int i = 0; i < others.Length; i++)
            {
                if (others[i] == null) continue;
                Image img = others[i].GetComponent<Image>();
                if (img == null) continue;
                if (others[i].gameObject.name.IndexOf("Reset", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    sampleComp = others[i];
                    break;
                }
                if (sampleComp == null)
                {
                    sampleComp = others[i];
                }
            }

            if (sampleComp == null)
            {
                GeneButtons[] gbs = UnityEngine.Object.FindObjectsOfType<GeneButtons>();
                for (int i = 0; i < gbs.Length; i++)
                {
                    if (gbs[i] != null && gbs[i].GetComponent<Image>() != null)
                    {
                        sampleComp = gbs[i];
                        break;
                    }
                }
            }

            if (sampleComp == null && family != null && family.members != null && family.members.Count > 0)
            {
                sampleComp = family.members[0];
            }

            if (sampleComp != null)
            {
                Image img = sampleComp.GetComponent<Image>();
                if (img != null)
                {
                    st.ButtonSprite = img.sprite;
                    st.ImageType = img.type;
                    st.PixelsPerUnitMultiplier = img.pixelsPerUnitMultiplier;
                    if (Luminance(img.color) > 0.85f && img.color.a > 0.85f)
                    {
                        st.CardBgColor = img.color;
                    }
                }

                Shadow sh = sampleComp.GetComponent<Shadow>();
                if (sh != null && !(sh is Outline))
                {
                    st.HasShadow = true;
                    st.ShadowColor = sh.effectColor;
                    st.ShadowDistance = sh.effectDistance;
                }
                else
                {
                    Shadow[] allSh = sampleComp.GetComponents<Shadow>();
                    for (int i = 0; i < allSh.Length; i++)
                    {
                        if (allSh[i] != null && !(allSh[i] is Outline))
                        {
                            st.HasShadow = true;
                            st.ShadowColor = allSh[i].effectColor;
                            st.ShadowDistance = allSh[i].effectDistance;
                            break;
                        }
                    }
                }

                Outline ol = sampleComp.GetComponent<Outline>();
                if (ol != null)
                {
                    st.HasOutline = true;
                    st.OutlineColor = ol.effectColor;
                    st.OutlineDistance = ol.effectDistance;
                }

                Text txt = sampleComp.GetComponentInChildren<Text>(true);
                if (txt != null && Luminance(txt.color) < 0.45f)
                {
                    st.InkTextColor = txt.color;
                }
            }

            // Fallback dark ink check from Individual indexText / counter text
            if (family != null && family.ARowTexts != null && family.ARowTexts.Length > 0 && family.ARowTexts[0] != null)
            {
                Color c = family.ARowTexts[0].color;
                if (Luminance(c) < 0.45f)
                {
                    st.InkTextColor = c;
                }
            }

            return st;
        }
    }

    internal class NativeHoverScale : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public float HoverFactor = 1.05f;
        private Vector3 baseScale = Vector3.one;
        private bool initialized;
        private Button cachedButton;

        private void Awake()
        {
            baseScale = transform.localScale;
            initialized = true;
            cachedButton = GetComponent<Button>();
        }

        private void OnDisable()
        {
            if (initialized)
            {
                transform.localScale = baseScale;
            }
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (!initialized)
            {
                baseScale = transform.localScale;
                initialized = true;
            }
            if (cachedButton != null && !cachedButton.interactable) return;
            transform.localScale = baseScale * HoverFactor;
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (initialized)
            {
                transform.localScale = baseScale;
            }
        }
    }

    internal class CellSnapshot
    {
        public Individual Cell;
        public string Genotype;
        public string DisplayText;
        public Color CellColor;
        public List<string> Candidates;

        public static CellSnapshot Capture(Individual cell, Dictionary<Individual, List<string>> candidateMap)
        {
            CellSnapshot snap = new CellSnapshot();
            snap.Cell = cell;
            snap.Genotype = cell.genotype != null ? cell.genotype : string.Empty;
            snap.DisplayText = (cell.genotypeText != null && cell.genotypeText.text != null) ? cell.genotypeText.text : string.Empty;
            Image img = cell.GetComponent<Image>();
            snap.CellColor = img != null ? img.color : Color.white;
            List<string> cands;
            if (candidateMap.TryGetValue(cell, out cands) && cands != null && cands.Count > 0)
            {
                snap.Candidates = new List<string>(cands);
            }
            else
            {
                snap.Candidates = new List<string>();
            }
            return snap;
        }

        public bool DiffersFrom(CellSnapshot other)
        {
            if (other == null) return true;
            if (Genotype != other.Genotype) return true;
            if (DisplayText != other.DisplayText) return true;
            if (!ColorApproxEqual(CellColor, other.CellColor)) return true;
            if (Candidates.Count != other.Candidates.Count) return true;
            for (int i = 0; i < Candidates.Count; i++)
            {
                if (Candidates[i] != other.Candidates[i]) return true;
            }
            return false;
        }

        private static bool ColorApproxEqual(Color a, Color b)
        {
            return Mathf.Abs(a.r - b.r) < 0.005f
                && Mathf.Abs(a.g - b.g) < 0.005f
                && Mathf.Abs(a.b - b.b) < 0.005f
                && Mathf.Abs(a.a - b.a) < 0.005f;
        }
    }

    internal class BoardUndoStep
    {
        public List<CellSnapshot> BeforeCells;
        public List<CellSnapshot> AfterCells;
    }

    internal class DrawStroke
    {
        public Color32 Color;
        public int Radius;
        public bool IsEraser;
        public List<Vector2> Points = new List<Vector2>();
    }

    internal class PaintUndoStep
    {
        public List<DrawStroke> BeforeStrokes;
    }

    internal class GroupDragHandle : MonoBehaviour, IBeginDragHandler, IDragHandler
    {
        public RectTransform TargetRect;
        public RectTransform BoundsRect;
        private Vector2 dragOffset;

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (TargetRect == null || BoundsRect == null) return;
            Vector2 localMouse;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(BoundsRect, eventData.position, eventData.pressEventCamera, out localMouse))
            {
                dragOffset = TargetRect.anchoredPosition - localMouse;
            }
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (TargetRect == null || BoundsRect == null) return;
            Vector2 localMouse;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(BoundsRect, eventData.position, eventData.pressEventCamera, out localMouse))
            {
                Vector2 desired = localMouse + dragOffset;
                float boundsW = BoundsRect.rect.width;
                float boundsH = BoundsRect.rect.height;
                float groupW = Mathf.Max(60f, TargetRect.rect.width);
                float groupHalfH = Mathf.Max(40f, TargetRect.rect.height * 0.5f);
                float halfH = boundsH * 0.5f;

                // Right-middle anchor (1, 0.5), pivot (1, 0.5)
                desired.x = Mathf.Clamp(desired.x, -boundsW + groupW, 0f);
                desired.y = Mathf.Clamp(desired.y, -halfH + groupHalfH, halfH - groupHalfH);
                TargetRect.anchoredPosition = desired;
            }
        }
    }

    internal class QoLController : MonoBehaviour
    {
        public static QoLController Instance;

        private const int MaxBoardUndoSteps = 200;
        private const int MaxPaintUndoSteps = 100;
        private const int DrawTexWidth = 1280;
        private const int DrawTexHeight = 720;
        private const float DrawWorldWidth = 2560f;
        private const float DrawWorldHeight = 1440f;
        private const int PenRadius = 3;
        private const int EraserRadius = 14;
        private const float GroupWidth = 82f;

        private static readonly FieldInfo MoveAmountXField = AccessTools.Field(typeof(Individual), "moveAmountX");
        private static readonly FieldInfo MoveAmountYField = AccessTools.Field(typeof(Individual), "moveAmountY");

        private static readonly string[] CanonicalOrder = new string[]
        {
            "RR", "Rr", "rr",
            "DDXX", "DdXX", "ddXX", "DDXY", "DdXY", "ddXY",
            "XBXB", "XBXb", "XbXb", "XBY ", "XbY ",
            "RRGG", "RRGg", "RrGG", "RrGg", "RRgg", "Rrgg", "rrGG", "rrGg", "rrgg"
        };

        public Family CurrentFamily;
        private Canvas currentCanvas;
        private RectTransform canvasRect;
        private Font uiFont;
        private NativeStyle style = new NativeStyle();
        private Color32[] paintPalette = new Color32[4];

        // Window resize monitor
        private bool lastFullScreen;
        private float resizeReapplyTimer = 1.0f;
        private float resizeCheckCooldown;

        // Per-cell overlays
        private readonly List<Individual> selectedCells = new List<Individual>();
        private readonly Dictionary<Individual, List<string>> candidateMap = new Dictionary<Individual, List<string>>();
        private readonly Dictionary<Individual, GameObject> selectionBorders = new Dictionary<Individual, GameObject>();
        private readonly Dictionary<Individual, Image[]> selectionEdgeImages = new Dictionary<Individual, Image[]>();
        private readonly Dictionary<Individual, Text> candidateTexts = new Dictionary<Individual, Text>();

        // Per-counter overlays
        private Text[] rowCandCounterTexts;
        private Text[] colCandCounterTexts;

        // Decoupled Undo / Redo stacks
        private readonly List<BoardUndoStep> boardUndoStack = new List<BoardUndoStep>();
        private readonly List<BoardUndoStep> boardRedoStack = new List<BoardUndoStep>();
        private readonly List<PaintUndoStep> paintUndoStack = new List<PaintUndoStep>();

        // Modes
        private bool candidateMode;
        private bool paintMode;
        private int activeColorIndex;

        // Marquee drag selection
        private bool dragPotential;
        private bool isDraggingSelect;
        private bool dragCtrlHeld;
        private Vector3 dragStartScreen;
        private List<Individual> preDragSelection = new List<Individual>();
        private int suppressNextClickFrame = -10;
        private RectTransform dragRectVisual;
        private GameObject dragRectObj;

        // Freehand paint overlay
        private RawImage drawOverlay;
        private RectTransform drawRect;
        private Texture2D drawTexture;
        private Color32[] pixelBuffer;
        private readonly List<DrawStroke> strokes = new List<DrawStroke>();
        private List<DrawStroke> strokeBeforeDrag;
        private DrawStroke activeStroke;
        private bool isDrawing;
        private bool drawTextureDirty;
        private Vector2 lastDrawUV;

        // Two separate right-side vertical UI groups
        private GameObject groupBoardObj;
        private RectTransform groupBoardRect;
        private Text txtSelBadge;
        private Button btnCandidate;
        private Image imgCandidate;
        private Text txtCandidate;
        private Button btnUndoBoard;
        private Image imgUndoBoard;
        private Text txtUndoBoard;
        private Button btnRedoBoard;
        private Image imgRedoBoard;
        private Text txtRedoBoard;
        private Button btnClearCell;
        private Image imgClearCell;
        private Text txtClearCell;

        private GameObject groupPaintObj;
        private RectTransform groupPaintRect;
        private Button btnPaint;
        private Image imgPaint;
        private Text txtPaint;
        private readonly Button[] btnColors = new Button[4];
        private readonly Image[] imgColors = new Image[4];
        private readonly Outline[] colorOutlines = new Outline[4];
        private Button btnUndoPaint;
        private Image imgUndoPaint;
        private Text txtUndoPaint;
        private Button btnClearPaint;
        private Image imgClearPaint;
        private Text txtClearPaint;

        // Reusable raycast helpers
        private readonly List<RaycastResult> raycastResults = new List<RaycastResult>();
        private readonly Vector3[] cornerBuffer = new Vector3[4];

        // Guard to prevent re-entrant ClearAll clearing candidates during Undo
        private bool suppressClearAllHook;

        private void Awake()
        {
            Instance = this;
            lastFullScreen = Screen.fullScreen;
            RefreshPaletteArray();
        }

        public void ScheduleWindowResizeReapply(float durationSeconds)
        {
            if (durationSeconds > resizeReapplyTimer)
            {
                resizeReapplyTimer = durationSeconds;
            }
            resizeCheckCooldown = 0f;
        }

        public bool IsActiveForCurrentFamily()
        {
            return CurrentFamily != null && CurrentFamily && Family.instance == CurrentFamily;
        }

        public bool IsDraggingSelect
        {
            get { return isDraggingSelect; }
        }

        public void OnSceneChanged(string sceneName)
        {
            ScheduleWindowResizeReapply(0.8f);
            if (CurrentFamily == null || !CurrentFamily)
            {
                CleanupReferences();
            }
        }

        private void CleanupReferences()
        {
            CurrentFamily = null;
            currentCanvas = null;
            canvasRect = null;
            selectedCells.Clear();
            candidateMap.Clear();
            selectionBorders.Clear();
            selectionEdgeImages.Clear();
            candidateTexts.Clear();
            rowCandCounterTexts = null;
            colCandCounterTexts = null;
            boardUndoStack.Clear();
            boardRedoStack.Clear();
            paintUndoStack.Clear();
            strokes.Clear();
            activeStroke = null;
            strokeBeforeDrag = null;
            isDrawing = false;
            dragPotential = false;
            isDraggingSelect = false;
            candidateMode = false;
            paintMode = false;
            drawOverlay = null;
            drawRect = null;
            if (drawTexture != null)
            {
                Destroy(drawTexture);
                drawTexture = null;
            }
            pixelBuffer = null;
            groupBoardObj = null;
            groupBoardRect = null;
            groupPaintObj = null;
            groupPaintRect = null;
            dragRectObj = null;
            dragRectVisual = null;
        }

        private void RefreshPaletteArray()
        {
            paintPalette[0] = (Color32)style.PalRed;
            paintPalette[1] = (Color32)style.PalBlue;
            paintPalette[2] = (Color32)style.PalGreen;
            paintPalette[3] = (Color32)style.PalInk;
        }

        public void AttachToFamily(Family family)
        {
            CleanupReferences();

            if (family == null) return;
            CurrentFamily = family;

            currentCanvas = family.GetComponentInParent<Canvas>();
            if (currentCanvas == null)
            {
                currentCanvas = FindObjectOfType<Canvas>();
            }
            if (currentCanvas == null)
            {
                GeneticsQoLPlugin.Log.LogWarning("Could not find Canvas for Family scene.");
                return;
            }
            canvasRect = currentCanvas.GetComponent<RectTransform>();
            CanvasHelper.EnsureExpandScalers();

            style = NativeStyle.Sample(family);
            RefreshPaletteArray();
            uiFont = ResolveUIFont(family);

            BuildCellOverlays(family);
            BuildCounterOverlays(family);
            BuildDrawOverlay();
            BuildDragRectVisual();
            BuildRightSideGroups();

            RefreshAllSelectionBorders();
            RefreshAllCandidateDisplays();
            RefreshAllCandidateCounters();
            UpdateUIState();

            GeneticsQoLPlugin.Log.LogInfo(string.Format(
                "QoL v{0} attached: mode={1}, playMode={2}, members={3}, rootCount={4}, sprite={5}",
                GeneticsQoLPlugin.PluginVersion,
                family.gameMode, family.playMode,
                family.members != null ? family.members.Count : 0,
                family.rootCount,
                style.ButtonSprite != null ? style.ButtonSprite.name : "none"));
        }

        private Font ResolveUIFont(Family family)
        {
            // Prefer native Chinese font if already loaded in scene
            try
            {
                Text[] allTexts = Resources.FindObjectsOfTypeAll<Text>();
                for (int i = 0; i < allTexts.Length; i++)
                {
                    Text t = allTexts[i];
                    if (t == null || t.font == null) continue;
                    Font f = t.font;
                    if (f.dynamic && f.HasCharacter('撤'))
                    {
                        return f;
                    }
                }
            }
            catch (Exception)
            {
            }

            try
            {
                Font osFont = Font.CreateDynamicFontFromOSFont(
                    new string[] { "Microsoft YaHei", "Microsoft YaHei UI", "SimHei", "Arial" }, 18);
                if (osFont != null) return osFont;
            }
            catch (Exception)
            {
            }

            if (family != null && family.ARowTexts != null && family.ARowTexts.Length > 0 && family.ARowTexts[0] != null)
            {
                if (family.ARowTexts[0].font != null) return family.ARowTexts[0].font;
            }

            return Resources.GetBuiltinResource<Font>("Arial.ttf");
        }

        private Camera GetCanvasCamera()
        {
            if (currentCanvas == null) return null;
            if (currentCanvas.renderMode == RenderMode.ScreenSpaceOverlay) return null;
            return currentCanvas.worldCamera;
        }

        private void BuildCellOverlays(Family family)
        {
            if (family.members == null) return;

            for (int i = 0; i < family.members.Count; i++)
            {
                Individual cell = family.members[i];
                if (cell == null) continue;

                GameObject borderObj = new GameObject("QoL_SelBorder");
                RectTransform borderRect = borderObj.AddComponent<RectTransform>();
                borderRect.SetParent(cell.transform, false);
                borderRect.anchorMin = Vector2.zero;
                borderRect.anchorMax = Vector2.one;
                borderRect.offsetMin = Vector2.zero;
                borderRect.offsetMax = Vector2.zero;

                float t = 3.5f;
                Image top = CreateEdgeStrip(borderRect, "Top", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -t), Vector2.zero);
                Image bottom = CreateEdgeStrip(borderRect, "Bottom", new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, t));
                Image left = CreateEdgeStrip(borderRect, "Left", new Vector2(0f, 0f), new Vector2(0f, 1f), Vector2.zero, new Vector2(t, 0f));
                Image right = CreateEdgeStrip(borderRect, "Right", new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(-t, 0f), Vector2.zero);

                borderObj.SetActive(false);
                selectionBorders[cell] = borderObj;
                selectionEdgeImages[cell] = new Image[] { top, bottom, left, right };

                GameObject candObj = new GameObject("QoL_CandText");
                RectTransform candRect = candObj.AddComponent<RectTransform>();
                candRect.SetParent(cell.transform, false);
                candRect.anchorMin = new Vector2(0.05f, 0.05f);
                candRect.anchorMax = new Vector2(0.95f, 0.77f);
                candRect.offsetMin = Vector2.zero;
                candRect.offsetMax = Vector2.zero;

                Text candText = candObj.AddComponent<Text>();
                candText.font = (cell.genotypeText != null && cell.genotypeText.font != null) ? cell.genotypeText.font : uiFont;
                candText.text = string.Empty;
                candText.alignment = TextAnchor.MiddleCenter;
                candText.resizeTextForBestFit = true;
                candText.resizeTextMinSize = 8;
                candText.resizeTextMaxSize = 18;
                candText.fontStyle = FontStyle.Normal;
                candText.lineSpacing = 0.92f;
                candText.horizontalOverflow = HorizontalWrapMode.Wrap;
                candText.verticalOverflow = VerticalWrapMode.Truncate;
                candText.raycastTarget = false;
                candText.color = NativeStyle.Darken(style.PalBlue, 0.78f);

                Outline ol = candObj.AddComponent<Outline>();
                ol.effectColor = new Color(1f, 1f, 1f, 0.65f);
                ol.effectDistance = new Vector2(1f, -1f);

                candObj.SetActive(false);
                candidateTexts[cell] = candText;
            }
        }

        private Image CreateEdgeStrip(RectTransform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            GameObject go = new GameObject(name);
            RectTransform rt = go.AddComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;
            Image img = go.AddComponent<Image>();
            img.color = style.PalBlue;
            img.raycastTarget = false;
            return img;
        }

        private void BuildCounterOverlays(Family family)
        {
            int n = family.rootCount;
            rowCandCounterTexts = new Text[n];
            colCandCounterTexts = new Text[n];

            for (int r = 0; r < n; r++)
            {
                if (family.ARowTexts == null || r >= family.ARowTexts.Length || family.ARowTexts[r] == null) continue;
                Text baseTxt = family.ARowTexts[r];
                Text qTxt = (family.QRowTexts != null && r < family.QRowTexts.Length) ? family.QRowTexts[r] : null;

                bool placeLeft = false;
                if (qTxt != null && qTxt.rectTransform.position.x > baseTxt.rectTransform.position.x + 1f)
                {
                    placeLeft = true;
                }

                GameObject go = new GameObject("QoL_CandCounter_R" + r);
                RectTransform rt = go.AddComponent<RectTransform>();
                rt.SetParent(baseTxt.transform, false);
                rt.anchorMin = new Vector2(0.5f, 0.5f);
                rt.anchorMax = new Vector2(0.5f, 0.5f);
                if (placeLeft)
                {
                    rt.pivot = new Vector2(1f, 0.5f);
                    rt.anchoredPosition = new Vector2(-14f, 0f);
                }
                else
                {
                    rt.pivot = new Vector2(0f, 0.5f);
                    rt.anchoredPosition = new Vector2(14f, 0f);
                }
                rt.sizeDelta = new Vector2(72f, 28f);

                Text t = go.AddComponent<Text>();
                t.font = uiFont;
                t.fontSize = Mathf.Max(12, baseTxt.fontSize - 5);
                t.fontStyle = FontStyle.Bold;
                t.alignment = placeLeft ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft;
                t.horizontalOverflow = HorizontalWrapMode.Overflow;
                t.verticalOverflow = VerticalWrapMode.Overflow;
                t.raycastTarget = false;
                t.text = string.Empty;

                Outline ol = go.AddComponent<Outline>();
                ol.effectColor = new Color(1f, 1f, 1f, 0.85f);
                ol.effectDistance = new Vector2(1f, -1f);

                rowCandCounterTexts[r] = t;
            }

            for (int c = 0; c < n; c++)
            {
                if (family.AColumnTexts == null || c >= family.AColumnTexts.Length || family.AColumnTexts[c] == null) continue;
                Text baseTxt = family.AColumnTexts[c];
                Text qTxt = (family.QColumnTexts != null && c < family.QColumnTexts.Length) ? family.QColumnTexts[c] : null;

                bool placeAbove = false;
                if (qTxt != null && qTxt.rectTransform.position.y < baseTxt.rectTransform.position.y - 1f)
                {
                    placeAbove = true;
                }

                GameObject go = new GameObject("QoL_CandCounter_C" + c);
                RectTransform rt = go.AddComponent<RectTransform>();
                rt.SetParent(baseTxt.transform, false);
                rt.anchorMin = new Vector2(0.5f, 0.5f);
                rt.anchorMax = new Vector2(0.5f, 0.5f);
                if (placeAbove)
                {
                    rt.pivot = new Vector2(0.5f, 0f);
                    rt.anchoredPosition = new Vector2(0f, 15f);
                }
                else
                {
                    rt.pivot = new Vector2(0.5f, 1f);
                    rt.anchoredPosition = new Vector2(0f, -15f);
                }
                rt.sizeDelta = new Vector2(72f, 24f);

                Text t = go.AddComponent<Text>();
                t.font = uiFont;
                t.fontSize = Mathf.Max(12, baseTxt.fontSize - 5);
                t.fontStyle = FontStyle.Bold;
                t.alignment = TextAnchor.MiddleCenter;
                t.horizontalOverflow = HorizontalWrapMode.Overflow;
                t.verticalOverflow = VerticalWrapMode.Overflow;
                t.raycastTarget = false;
                t.text = string.Empty;

                Outline ol = go.AddComponent<Outline>();
                ol.effectColor = new Color(1f, 1f, 1f, 0.85f);
                ol.effectDistance = new Vector2(1f, -1f);

                colCandCounterTexts[c] = t;
            }
        }

        private void BuildDrawOverlay()
        {
            // Aspect-locked centered 16:9 canvas so freehand lines stay aligned with cells on any window resize
            GameObject go = new GameObject("QoL_DrawOverlay");
            drawRect = go.AddComponent<RectTransform>();
            drawRect.SetParent(currentCanvas.transform, false);
            drawRect.anchorMin = new Vector2(0.5f, 0.5f);
            drawRect.anchorMax = new Vector2(0.5f, 0.5f);
            drawRect.pivot = new Vector2(0.5f, 0.5f);
            drawRect.anchoredPosition = Vector2.zero;
            drawRect.sizeDelta = new Vector2(DrawWorldWidth, DrawWorldHeight);

            drawTexture = new Texture2D(DrawTexWidth, DrawTexHeight, TextureFormat.RGBA32, false);
            drawTexture.filterMode = FilterMode.Bilinear;
            drawTexture.wrapMode = TextureWrapMode.Clamp;

            pixelBuffer = new Color32[DrawTexWidth * DrawTexHeight];
            ClearPixelBuffer();
            drawTexture.SetPixels32(pixelBuffer);
            drawTexture.Apply(false);

            drawOverlay = go.AddComponent<RawImage>();
            drawOverlay.texture = drawTexture;
            drawOverlay.color = Color.white;
            drawOverlay.raycastTarget = false;
        }

        private void BuildDragRectVisual()
        {
            dragRectObj = new GameObject("QoL_DragRect");
            dragRectVisual = dragRectObj.AddComponent<RectTransform>();
            dragRectVisual.SetParent(currentCanvas.transform, false);
            dragRectVisual.anchorMin = new Vector2(0.5f, 0.5f);
            dragRectVisual.anchorMax = new Vector2(0.5f, 0.5f);
            dragRectVisual.pivot = new Vector2(0f, 0f);

            Image fill = dragRectObj.AddComponent<Image>();
            fill.color = new Color(style.PalBlue.r, style.PalBlue.g, style.PalBlue.b, 0.14f);
            fill.raycastTarget = false;

            Outline ol = dragRectObj.AddComponent<Outline>();
            ol.effectColor = new Color(style.PalBlue.r, style.PalBlue.g, style.PalBlue.b, 0.85f);
            ol.effectDistance = new Vector2(1.5f, -1.5f);

            dragRectObj.SetActive(false);
        }

        private void BuildRightSideGroups()
        {
            // --- Group A: 推理区 (Upper-middle right, no heavy background box) ---
            groupBoardObj = new GameObject("QoL_Group_Board");
            groupBoardRect = groupBoardObj.AddComponent<RectTransform>();
            groupBoardRect.SetParent(currentCanvas.transform, false);
            groupBoardRect.anchorMin = new Vector2(1f, 0.5f);
            groupBoardRect.anchorMax = new Vector2(1f, 0.5f);
            groupBoardRect.pivot = new Vector2(1f, 0.5f);
            groupBoardRect.anchoredPosition = new Vector2(-18f, 118f);
            groupBoardRect.sizeDelta = new Vector2(GroupWidth, 10f);

            VerticalLayoutGroup vlgBoard = groupBoardObj.AddComponent<VerticalLayoutGroup>();
            vlgBoard.spacing = 7f;
            vlgBoard.childAlignment = TextAnchor.UpperCenter;
            vlgBoard.childControlWidth = false;
            vlgBoard.childControlHeight = false;
            vlgBoard.childForceExpandWidth = false;
            vlgBoard.childForceExpandHeight = false;

            ContentSizeFitter csfBoard = groupBoardObj.AddComponent<ContentSizeFitter>();
            csfBoard.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            csfBoard.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            CreateGroupHeader(groupBoardRect, "推理", groupBoardRect);

            GameObject badgeObj = new GameObject("SelBadge");
            RectTransform badgeRt = badgeObj.AddComponent<RectTransform>();
            badgeRt.SetParent(groupBoardRect, false);
            badgeRt.sizeDelta = new Vector2(GroupWidth, 16f);
            txtSelBadge = badgeObj.AddComponent<Text>();
            txtSelBadge.font = uiFont;
            txtSelBadge.fontSize = 11;
            txtSelBadge.fontStyle = FontStyle.Bold;
            txtSelBadge.alignment = TextAnchor.MiddleCenter;
            txtSelBadge.color = NativeStyle.Darken(style.PalBlue, 0.85f);
            txtSelBadge.horizontalOverflow = HorizontalWrapMode.Overflow;
            txtSelBadge.raycastTarget = false;
            txtSelBadge.text = string.Empty;
            badgeObj.SetActive(false);

            btnCandidate = CreateNativeButton(groupBoardRect, "候选", GroupWidth, 34f, out imgCandidate, out txtCandidate);
            txtCandidate.resizeTextForBestFit = true;
            txtCandidate.resizeTextMinSize = 10;
            txtCandidate.resizeTextMaxSize = 13;
            btnCandidate.onClick.AddListener(ToggleCandidateMode);

            btnUndoBoard = CreateNativeButton(groupBoardRect, "撤销", GroupWidth, 34f, out imgUndoBoard, out txtUndoBoard);
            btnUndoBoard.onClick.AddListener(UndoBoard);

            btnRedoBoard = CreateNativeButton(groupBoardRect, "重做", GroupWidth, 34f, out imgRedoBoard, out txtRedoBoard);
            btnRedoBoard.onClick.AddListener(RedoBoard);

            btnClearCell = CreateNativeButton(groupBoardRect, "清空", GroupWidth, 34f, out imgClearCell, out txtClearCell);
            btnClearCell.onClick.AddListener(ClearSelectedCells);

            // --- Group B: 画板区 (Lower-middle right, clearly separated) ---
            groupPaintObj = new GameObject("QoL_Group_Paint");
            groupPaintRect = groupPaintObj.AddComponent<RectTransform>();
            groupPaintRect.SetParent(currentCanvas.transform, false);
            groupPaintRect.anchorMin = new Vector2(1f, 0.5f);
            groupPaintRect.anchorMax = new Vector2(1f, 0.5f);
            groupPaintRect.pivot = new Vector2(1f, 0.5f);
            groupPaintRect.anchoredPosition = new Vector2(-18f, -112f);
            groupPaintRect.sizeDelta = new Vector2(GroupWidth, 10f);

            VerticalLayoutGroup vlgPaint = groupPaintObj.AddComponent<VerticalLayoutGroup>();
            vlgPaint.spacing = 7f;
            vlgPaint.childAlignment = TextAnchor.UpperCenter;
            vlgPaint.childControlWidth = false;
            vlgPaint.childControlHeight = false;
            vlgPaint.childForceExpandWidth = false;
            vlgPaint.childForceExpandHeight = false;

            ContentSizeFitter csfPaint = groupPaintObj.AddComponent<ContentSizeFitter>();
            csfPaint.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            csfPaint.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            CreateGroupHeader(groupPaintRect, "画板", groupPaintRect);

            btnPaint = CreateNativeButton(groupPaintRect, "画笔", GroupWidth, 34f, out imgPaint, out txtPaint);
            btnPaint.onClick.AddListener(TogglePaintMode);

            // 2x2 swatch grid
            GameObject gridObj = new GameObject("SwatchGrid");
            RectTransform gridRt = gridObj.AddComponent<RectTransform>();
            gridRt.SetParent(groupPaintRect, false);
            gridRt.sizeDelta = new Vector2(GroupWidth, 46f);
            GridLayoutGroup glg = gridObj.AddComponent<GridLayoutGroup>();
            glg.cellSize = new Vector2(38f, 20f);
            glg.spacing = new Vector2(6f, 6f);
            glg.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            glg.constraintCount = 2;
            glg.childAlignment = TextAnchor.MiddleCenter;

            for (int i = 0; i < 4; i++)
            {
                int colorIdx = i;
                GameObject swObj = new GameObject("Swatch_" + i);
                RectTransform swRt = swObj.AddComponent<RectTransform>();
                swRt.SetParent(gridRt, false);

                Image swImg = swObj.AddComponent<Image>();
                ApplyCardVisual(swImg, paintPalette[i]);

                Shadow swSh = swObj.AddComponent<Shadow>();
                swSh.effectColor = new Color(0f, 0f, 0f, 0.16f);
                swSh.effectDistance = new Vector2(2f, -2f);

                Outline swOl = swObj.AddComponent<Outline>();
                swOl.effectColor = style.InkTextColor;
                swOl.effectDistance = new Vector2(2f, -2f);
                swOl.enabled = (i == activeColorIndex);

                Button swBtn = swObj.AddComponent<Button>();
                swBtn.targetGraphic = swImg;
                ColorBlock cb = swBtn.colors;
                cb.normalColor = Color.white;
                cb.highlightedColor = new Color(1.06f, 1.06f, 1.06f, 1f);
                cb.pressedColor = new Color(0.88f, 0.88f, 0.88f, 1f);
                cb.fadeDuration = 0.06f;
                swBtn.colors = cb;
                swBtn.onClick.AddListener(delegate { SelectPaintColor(colorIdx); });

                swObj.AddComponent<NativeHoverScale>();

                btnColors[i] = swBtn;
                imgColors[i] = swImg;
                colorOutlines[i] = swOl;
            }

            btnUndoPaint = CreateNativeButton(groupPaintRect, "撤笔", GroupWidth, 32f, out imgUndoPaint, out txtUndoPaint);
            btnUndoPaint.onClick.AddListener(UndoPaint);

            btnClearPaint = CreateNativeButton(groupPaintRect, "清画", GroupWidth, 32f, out imgClearPaint, out txtClearPaint);
            btnClearPaint.onClick.AddListener(ClearPaintWithUndo);

            // Force layout rebuild so initial GroupDragHandle rect.height is accurate
            LayoutRebuilder.ForceRebuildLayoutImmediate(groupBoardRect);
            LayoutRebuilder.ForceRebuildLayoutImmediate(groupPaintRect);

            // Z-order: DrawOverlay -> DragRect -> GroupBoard & GroupPaint
            if (drawOverlay != null) drawOverlay.transform.SetAsLastSibling();
            if (dragRectObj != null) dragRectObj.transform.SetAsLastSibling();
            groupBoardObj.transform.SetAsLastSibling();
            groupPaintObj.transform.SetAsLastSibling();
        }

        private void CreateGroupHeader(RectTransform parent, string title, RectTransform dragTarget)
        {
            GameObject headerObj = new GameObject("Header_" + title);
            RectTransform rt = headerObj.AddComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.sizeDelta = new Vector2(GroupWidth, 18f);

            // Invisible hit area for dragging the group
            Image hit = headerObj.AddComponent<Image>();
            hit.color = new Color(1f, 1f, 1f, 0.005f);
            hit.raycastTarget = true;

            Text t = CreateChildText(rt, title, 12, style.MutedTextColor, TextAnchor.MiddleCenter);
            t.raycastTarget = false;

            GroupDragHandle handle = headerObj.AddComponent<GroupDragHandle>();
            handle.TargetRect = dragTarget;
            handle.BoundsRect = canvasRect;
        }

        private void ApplyCardVisual(Image img, Color color)
        {
            if (style.ButtonSprite != null)
            {
                img.sprite = style.ButtonSprite;
                img.type = style.ImageType;
                img.pixelsPerUnitMultiplier = style.PixelsPerUnitMultiplier;
            }
            img.color = color;
        }

        private Button CreateNativeButton(RectTransform parent, string label, float width, float height, out Image outImg, out Text outText)
        {
            GameObject go = new GameObject("Btn_" + label);
            RectTransform rt = go.AddComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.sizeDelta = new Vector2(width, height);

            outImg = go.AddComponent<Image>();
            ApplyCardVisual(outImg, style.CardBgColor);

            if (style.HasShadow)
            {
                Shadow sh = go.AddComponent<Shadow>();
                sh.effectColor = style.ShadowColor;
                sh.effectDistance = style.ShadowDistance;
            }

            if (style.HasOutline)
            {
                Outline ol = go.AddComponent<Outline>();
                ol.effectColor = style.OutlineColor;
                ol.effectDistance = style.OutlineDistance;
            }

            Button btn = go.AddComponent<Button>();
            btn.targetGraphic = outImg;
            ColorBlock cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(0.97f, 0.97f, 0.97f, 1f);
            cb.pressedColor = new Color(0.90f, 0.90f, 0.90f, 1f);
            cb.disabledColor = new Color(0.92f, 0.92f, 0.92f, 0.55f);
            cb.fadeDuration = 0.06f;
            btn.colors = cb;

            outText = CreateChildText(rt, label, 13, style.InkTextColor, TextAnchor.MiddleCenter);
            outText.fontStyle = FontStyle.Normal;
            outText.raycastTarget = false;

            go.AddComponent<NativeHoverScale>();
            return btn;
        }

        private Text CreateChildText(RectTransform parent, string text, int fontSize, Color color, TextAnchor align)
        {
            GameObject go = new GameObject("Text");
            RectTransform rt = go.AddComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            Text t = go.AddComponent<Text>();
            t.font = uiFont;
            t.fontSize = fontSize;
            t.color = color;
            t.alignment = align;
            t.text = text;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }

        private void ApplyButtonState(Button btn, Image img, Text txt, bool active, bool interactable, Color activeBg, string label)
        {
            if (btn == null || img == null || txt == null) return;
            btn.interactable = interactable;
            txt.text = label;

            if (!interactable)
            {
                img.color = new Color(style.CardBgColor.r, style.CardBgColor.g, style.CardBgColor.b, 0.65f);
                txt.color = new Color(style.MutedTextColor.r, style.MutedTextColor.g, style.MutedTextColor.b, 0.55f);
                return;
            }

            if (active)
            {
                img.color = activeBg;
                txt.color = NativeStyle.ContrastTextFor(activeBg, style.InkTextColor);
            }
            else
            {
                img.color = style.CardBgColor;
                txt.color = style.InkTextColor;
            }
        }

        private void UpdateUIState()
        {
            if (groupBoardObj == null) return;

            if (txtSelBadge != null)
            {
                bool showBadge = !paintMode && selectedCells.Count > 1;
                txtSelBadge.gameObject.SetActive(showBadge);
                if (showBadge)
                {
                    txtSelBadge.text = string.Format("已选 {0} 格", selectedCells.Count);
                }
            }

            ApplyButtonState(
                btnCandidate, imgCandidate, txtCandidate,
                candidateMode, true,
                style.PalYellow,
                GetCandidateButtonLabel());

            bool canUndoBoard = boardUndoStack.Count > 0;
            ApplyButtonState(
                btnUndoBoard, imgUndoBoard, txtUndoBoard,
                false, canUndoBoard,
                style.CardBgColor,
                canUndoBoard ? string.Format("撤销 {0}", boardUndoStack.Count) : "撤销");

            bool canRedoBoard = boardRedoStack.Count > 0;
            ApplyButtonState(
                btnRedoBoard, imgRedoBoard, txtRedoBoard,
                false, canRedoBoard,
                style.CardBgColor,
                canRedoBoard ? string.Format("重做 {0}", boardRedoStack.Count) : "重做");

            bool canClearSel = GetTargetCells().Count > 0 && !paintMode;
            ApplyButtonState(
                btnClearCell, imgClearCell, txtClearCell,
                false, canClearSel,
                style.CardBgColor, "清空");

            ApplyButtonState(
                btnPaint, imgPaint, txtPaint,
                paintMode, true,
                style.PalBlue,
                paintMode ? "画笔中" : "画笔");

            for (int i = 0; i < 4; i++)
            {
                if (colorOutlines[i] != null)
                {
                    colorOutlines[i].enabled = (i == activeColorIndex);
                }
            }

            bool canUndoPaint = paintUndoStack.Count > 0;
            ApplyButtonState(
                btnUndoPaint, imgUndoPaint, txtUndoPaint,
                false, canUndoPaint,
                style.CardBgColor,
                canUndoPaint ? string.Format("撤笔 {0}", paintUndoStack.Count) : "撤笔");

            bool canClearPaint = strokes.Count > 0;
            ApplyButtonState(
                btnClearPaint, imgClearPaint, txtClearPaint,
                false, canClearPaint,
                style.CardBgColor, "清画");
        }

        private string GetCandidateButtonLabel()
        {
            if (candidateMode) return "候选中";
            KeyCode key = (GeneticsQoLPlugin.CfgCandidateKey != null) ? GeneticsQoLPlugin.CfgCandidateKey.Value : KeyCode.Tab;
            if (key == KeyCode.None) return "候选";
            return string.Format("候选[{0}]", key.ToString());
        }

        private void ClearButtonFocus()
        {
            if (EventSystem.current != null)
            {
                EventSystem.current.SetSelectedGameObject(null);
            }
        }

        private void ToggleCandidateMode()
        {
            ClearButtonFocus();
            candidateMode = !candidateMode;
            if (candidateMode && paintMode)
            {
                paintMode = false;
                if (drawOverlay != null) drawOverlay.raycastTarget = false;
                FinishActiveStrokeIfAny();
            }
            PlaySafeSound("Drums/Kick", 0.35f);
            UpdateUIState();
        }

        private void TogglePaintMode()
        {
            ClearButtonFocus();
            paintMode = !paintMode;
            if (drawOverlay != null) drawOverlay.raycastTarget = paintMode;
            if (paintMode)
            {
                dragPotential = false;
                isDraggingSelect = false;
                if (dragRectObj != null) dragRectObj.SetActive(false);
            }
            else
            {
                FinishActiveStrokeIfAny();
            }
            PlaySafeSound("Drums/Kick", 0.35f);
            UpdateUIState();
        }

        private void SelectPaintColor(int idx)
        {
            ClearButtonFocus();
            if (idx < 0 || idx >= paintPalette.Length) return;
            activeColorIndex = idx;
            if (!paintMode)
            {
                paintMode = true;
                if (drawOverlay != null) drawOverlay.raycastTarget = true;
                dragPotential = false;
                isDraggingSelect = false;
                if (dragRectObj != null) dragRectObj.SetActive(false);
            }
            PlaySafeSound("Drums/Snare2", 0.3f);
            UpdateUIState();
        }

        private void Update()
        {
            // Monitor fullscreen -> windowed transitions and reapply Win32 resize frame
            if (Screen.fullScreen != lastFullScreen)
            {
                lastFullScreen = Screen.fullScreen;
                if (!lastFullScreen)
                {
                    ScheduleWindowResizeReapply(1.2f);
                }
            }

            if (resizeReapplyTimer > 0f)
            {
                resizeReapplyTimer -= Time.unscaledDeltaTime;
                resizeCheckCooldown -= Time.unscaledDeltaTime;
                if (resizeCheckCooldown <= 0f)
                {
                    resizeCheckCooldown = 0.25f;
                    WindowResizer.EnsureResizable();
                }
            }

            if (!IsActiveForCurrentFamily()) return;

            HandleKeyboardShortcuts();

            if (paintMode)
            {
                HandlePaintInput();
            }
            else
            {
                HandleDragSelectInput();
            }

            if (drawTextureDirty && drawTexture != null)
            {
                drawTexture.SetPixels32(pixelBuffer);
                drawTexture.Apply(false);
                drawTextureDirty = false;
            }
        }

        private void HandleKeyboardShortcuts()
        {
            bool ctrl = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
            bool alt = Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt);
            bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);

            // Ctrl+Z / Ctrl+Y strictly operate on BOARD undo/redo (decoupled from paint!)
            if (ctrl && Input.GetKeyDown(KeyCode.Z))
            {
                if (shift) RedoBoard();
                else UndoBoard();
                return;
            }
            if (ctrl && Input.GetKeyDown(KeyCode.Y))
            {
                RedoBoard();
                return;
            }

            // Configurable candidate mode toggle hotkeys (default: Tab / C)
            if (!ctrl && !alt)
            {
                KeyCode primaryKey = (GeneticsQoLPlugin.CfgCandidateKey != null) ? GeneticsQoLPlugin.CfgCandidateKey.Value : KeyCode.Tab;
                KeyCode altKey = (GeneticsQoLPlugin.CfgCandidateAltKey != null) ? GeneticsQoLPlugin.CfgCandidateAltKey.Value : KeyCode.C;
                if ((primaryKey != KeyCode.None && Input.GetKeyDown(primaryKey))
                    || (altKey != KeyCode.None && Input.GetKeyDown(altKey)))
                {
                    ToggleCandidateMode();
                }
            }
        }

        private bool IsPointerOverQoLUI()
        {
            Camera cam = GetCanvasCamera();
            if (groupBoardRect != null && groupBoardObj != null && groupBoardObj.activeInHierarchy)
            {
                if (RectTransformUtility.RectangleContainsScreenPoint(groupBoardRect, Input.mousePosition, cam))
                {
                    return true;
                }
            }
            if (groupPaintRect != null && groupPaintObj != null && groupPaintObj.activeInHierarchy)
            {
                if (RectTransformUtility.RectangleContainsScreenPoint(groupPaintRect, Input.mousePosition, cam))
                {
                    return true;
                }
            }
            return false;
        }

        private bool CanStartDragSelectAtPointer()
        {
            if (IsPointerOverQoLUI()) return false;
            if (EventSystem.current == null) return true;

            PointerEventData ped = new PointerEventData(EventSystem.current);
            ped.position = Input.mousePosition;
            raycastResults.Clear();
            EventSystem.current.RaycastAll(ped, raycastResults);

            for (int i = 0; i < raycastResults.Count; i++)
            {
                GameObject go = raycastResults[i].gameObject;
                if (go == null) continue;
                if (go.GetComponentInParent<Button>() != null) return false;
                if (go.GetComponentInParent<GeneButtons>() != null) return false;
                if (go.GetComponentInParent<OtherButtons>() != null) return false;
                if (go.GetComponentInParent<LanguageButton>() != null) return false;
                if (go.GetComponentInParent<LevelButton>() != null) return false;
                if (go.GetComponentInParent<GroupDragHandle>() != null) return false;
            }
            return true;
        }

        private void HandleDragSelectInput()
        {
            if (Input.GetMouseButtonDown(0))
            {
                if (CurrentFamily.Current_Disclosure_Number != CurrentFamily.Total_Disclosure_Number
                    && CurrentFamily.playMode == PlayMode.MODE_TWO)
                {
                    dragPotential = false;
                    return;
                }

                if (CanStartDragSelectAtPointer())
                {
                    dragPotential = true;
                    isDraggingSelect = false;
                    dragStartScreen = Input.mousePosition;
                    dragCtrlHeld = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
                    preDragSelection = new List<Individual>(selectedCells);
                }
                else
                {
                    dragPotential = false;
                }
            }

            if (dragPotential && Input.GetMouseButton(0))
            {
                Vector3 cur = Input.mousePosition;
                if (!isDraggingSelect && (cur - dragStartScreen).sqrMagnitude > 100f)
                {
                    isDraggingSelect = true;
                }

                if (isDraggingSelect)
                {
                    UpdateDragRectVisual(dragStartScreen, cur);
                    Rect dragScreenRect = MakeScreenRect(dragStartScreen, cur);

                    List<Individual> newSel = dragCtrlHeld ? new List<Individual>(preDragSelection) : new List<Individual>();
                    Camera cam = GetCanvasCamera();

                    if (CurrentFamily.members != null)
                    {
                        for (int i = 0; i < CurrentFamily.members.Count; i++)
                        {
                            Individual cell = CurrentFamily.members[i];
                            if (cell == null) continue;
                            RectTransform crt = cell.GetComponent<RectTransform>();
                            if (crt == null) continue;

                            crt.GetWorldCorners(cornerBuffer);
                            Vector2 p0 = RectTransformUtility.WorldToScreenPoint(cam, cornerBuffer[0]);
                            Vector2 p2 = RectTransformUtility.WorldToScreenPoint(cam, cornerBuffer[2]);
                            float xMin = Mathf.Min(p0.x, p2.x);
                            float yMin = Mathf.Min(p0.y, p2.y);
                            float w = Mathf.Abs(p2.x - p0.x);
                            float h = Mathf.Abs(p2.y - p0.y);
                            Rect cellRect = new Rect(xMin, yMin, w, h);

                            if (cellRect.Overlaps(dragScreenRect) && !newSel.Contains(cell))
                            {
                                newSel.Add(cell);
                            }
                        }
                    }

                    selectedCells.Clear();
                    selectedCells.AddRange(newSel);
                    RefreshAllSelectionBorders();
                    UpdateUIState();
                }
            }

            if (dragPotential && Input.GetMouseButtonUp(0))
            {
                if (isDraggingSelect)
                {
                    if (dragRectObj != null) dragRectObj.SetActive(false);
                    suppressNextClickFrame = Time.frameCount;
                    SetPrimarySelected(selectedCells.Count > 0 ? selectedCells[selectedCells.Count - 1] : null);
                    RefreshAllSelectionBorders();
                    UpdateUIState();
                    PlaySafeSound("Drums/Kick", 0.35f);
                }
                dragPotential = false;
                isDraggingSelect = false;
            }
        }

        private Rect MakeScreenRect(Vector3 a, Vector3 b)
        {
            float xMin = Mathf.Min(a.x, b.x);
            float yMin = Mathf.Min(a.y, b.y);
            float w = Mathf.Abs(b.x - a.x);
            float h = Mathf.Abs(b.y - a.y);
            return new Rect(xMin, yMin, w, h);
        }

        private void UpdateDragRectVisual(Vector3 startScreen, Vector3 endScreen)
        {
            if (dragRectObj == null || dragRectVisual == null || canvasRect == null) return;
            Camera cam = GetCanvasCamera();
            Vector2 localA;
            Vector2 localB;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, startScreen, cam, out localA);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, endScreen, cam, out localB);

            float xMin = Mathf.Min(localA.x, localB.x);
            float yMin = Mathf.Min(localA.y, localB.y);
            float w = Mathf.Abs(localB.x - localA.x);
            float h = Mathf.Abs(localB.y - localA.y);

            dragRectVisual.anchoredPosition = new Vector2(xMin, yMin);
            dragRectVisual.sizeDelta = new Vector2(w, h);
            if (!dragRectObj.activeSelf) dragRectObj.SetActive(true);
        }

        public bool HandleCellClick(Individual cell, PointerEventData eventData)
        {
            if (paintMode) return false;

            if (CurrentFamily.Current_Disclosure_Number != CurrentFamily.Total_Disclosure_Number
                && CurrentFamily.playMode == PlayMode.MODE_TWO)
            {
                return true;
            }

            if (isDraggingSelect || suppressNextClickFrame == Time.frameCount)
            {
                return false;
            }

            if (eventData.button == PointerEventData.InputButton.Right)
            {
                List<Individual> targets;
                if (selectedCells.Count > 1 && selectedCells.Contains(cell))
                {
                    targets = new List<Individual>(selectedCells);
                }
                else
                {
                    targets = new List<Individual>();
                    targets.Add(cell);
                }
                ClearCellsWithUndo(targets);
                return false;
            }

            if (eventData.button == PointerEventData.InputButton.Left)
            {
                bool ctrl = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
                if (ctrl)
                {
                    if (selectedCells.Contains(cell))
                    {
                        selectedCells.Remove(cell);
                    }
                    else
                    {
                        selectedCells.Add(cell);
                    }
                    SetPrimarySelected(selectedCells.Count > 0 ? selectedCells[selectedCells.Count - 1] : null);
                }
                else
                {
                    selectedCells.Clear();
                    selectedCells.Add(cell);
                    SetPrimarySelected(cell);
                }

                RefreshAllSelectionBorders();
                UpdateUIState();
                PlaySafeSound("Drums/Kick", 0.5f);
                return false;
            }

            return true;
        }

        private void SetPrimarySelected(Individual next)
        {
            if (CurrentFamily == null) return;
            Individual prev = CurrentFamily.currentIndividual;
            if (prev == next) return;

            if (prev != null)
            {
                float mx = GetMoveAmount(MoveAmountXField, prev);
                float my = GetMoveAmount(MoveAmountYField, prev);
                RectTransform prt = prev.GetComponent<RectTransform>();
                if (prt != null)
                {
                    Vector2 pos = prt.anchoredPosition;
                    prt.anchoredPosition = new Vector2(pos.x - mx, pos.y + my);
                }
                Shadow pShadow = prev.GetComponent<Shadow>();
                if (pShadow != null) pShadow.enabled = true;
            }

            CurrentFamily.currentIndividual = next;

            if (next != null)
            {
                float mx = GetMoveAmount(MoveAmountXField, next);
                float my = GetMoveAmount(MoveAmountYField, next);
                RectTransform nrt = next.GetComponent<RectTransform>();
                if (nrt != null)
                {
                    Vector2 pos = nrt.anchoredPosition;
                    nrt.anchoredPosition = new Vector2(pos.x + mx, pos.y - my);
                }
                Shadow nShadow = next.GetComponent<Shadow>();
                if (nShadow != null) nShadow.enabled = false;
            }
        }

        private float GetMoveAmount(FieldInfo field, Individual cell)
        {
            if (field == null || cell == null) return 0f;
            object v = field.GetValue(cell);
            return (v is float) ? (float)v : 0f;
        }

        private void RefreshAllSelectionBorders()
        {
            if (CurrentFamily == null || CurrentFamily.members == null) return;
            Individual primary = CurrentFamily.currentIndividual;

            for (int i = 0; i < CurrentFamily.members.Count; i++)
            {
                Individual cell = CurrentFamily.members[i];
                GameObject borderObj;
                if (!selectionBorders.TryGetValue(cell, out borderObj) || borderObj == null) continue;

                bool isSelected = selectedCells.Contains(cell);
                borderObj.SetActive(isSelected);

                if (isSelected)
                {
                    Color c = (selectedCells.Count > 1 && cell == primary)
                        ? NativeStyle.Darken(style.PalYellow, 0.90f)
                        : style.PalBlue;
                    Image[] edges;
                    if (selectionEdgeImages.TryGetValue(cell, out edges) && edges != null)
                    {
                        for (int e = 0; e < edges.Length; e++)
                        {
                            if (edges[e] != null) edges[e].color = c;
                        }
                    }
                }
            }
        }

        private List<Individual> GetTargetCells()
        {
            List<Individual> targets = new List<Individual>();
            for (int i = 0; i < selectedCells.Count; i++)
            {
                if (selectedCells[i] != null && !targets.Contains(selectedCells[i]))
                {
                    targets.Add(selectedCells[i]);
                }
            }
            if (targets.Count == 0 && CurrentFamily != null && CurrentFamily.currentIndividual != null)
            {
                targets.Add(CurrentFamily.currentIndividual);
            }
            return targets;
        }

        public bool HandleSetGenotype(string genotype, Phenotype phenotype, Color color)
        {
            if (paintMode) return false;

            List<Individual> rawTargets = GetTargetCells();
            if (rawTargets.Count == 0) return false;

            List<Individual> compatible = new List<Individual>();
            for (int i = 0; i < rawTargets.Count; i++)
            {
                Individual cell = rawTargets[i];
                if (cell.phenotype == Phenotype.Free || cell.phenotype == phenotype)
                {
                    compatible.Add(cell);
                }
            }
            if (compatible.Count == 0) return false;

            if (!candidateMode)
            {
                List<CellSnapshot> beforeList = new List<CellSnapshot>();
                List<CellSnapshot> afterList = new List<CellSnapshot>();
                bool anyChanged = false;

                for (int i = 0; i < compatible.Count; i++)
                {
                    Individual cell = compatible[i];
                    CellSnapshot before = CellSnapshot.Capture(cell, candidateMap);

                    cell.genotype = genotype;
                    if (cell.genotypeText != null) cell.genotypeText.text = genotype;
                    Image img = cell.GetComponent<Image>();
                    if (img != null) img.color = color;
                    candidateMap.Remove(cell);
                    UpdateCandidateDisplay(cell);

                    CellSnapshot after = CellSnapshot.Capture(cell, candidateMap);
                    if (before.DiffersFrom(after))
                    {
                        beforeList.Add(before);
                        afterList.Add(after);
                        anyChanged = true;
                    }
                }

                if (anyChanged)
                {
                    PushBoardUndo(beforeList, afterList);
                    PlaySafeSound("Drums/Snare1", 0.5f);
                    RefreshBoardAfterChange(afterList);
                }
                return false;
            }
            else
            {
                List<Individual> candTargets = new List<Individual>();
                for (int i = 0; i < compatible.Count; i++)
                {
                    if (string.IsNullOrEmpty(compatible[i].genotype))
                    {
                        candTargets.Add(compatible[i]);
                    }
                }
                if (candTargets.Count == 0) return false;

                bool allHave = true;
                for (int i = 0; i < candTargets.Count; i++)
                {
                    List<string> list;
                    if (!candidateMap.TryGetValue(candTargets[i], out list) || list == null || !list.Contains(genotype))
                    {
                        allHave = false;
                        break;
                    }
                }

                List<CellSnapshot> beforeList = new List<CellSnapshot>();
                List<CellSnapshot> afterList = new List<CellSnapshot>();
                bool anyChanged = false;

                for (int i = 0; i < candTargets.Count; i++)
                {
                    Individual cell = candTargets[i];
                    CellSnapshot before = CellSnapshot.Capture(cell, candidateMap);

                    List<string> list;
                    if (!candidateMap.TryGetValue(cell, out list) || list == null)
                    {
                        list = new List<string>();
                        candidateMap[cell] = list;
                    }

                    if (allHave)
                    {
                        list.Remove(genotype);
                        if (list.Count == 0) candidateMap.Remove(cell);
                    }
                    else
                    {
                        if (!list.Contains(genotype))
                        {
                            list.Add(genotype);
                            SortCandidates(list);
                        }
                    }

                    if (candidateMap.ContainsKey(cell) && cell.genotypeText != null && !string.IsNullOrEmpty(cell.genotypeText.text))
                    {
                        cell.genotypeText.text = string.Empty;
                    }

                    UpdateCandidateDisplay(cell);

                    CellSnapshot after = CellSnapshot.Capture(cell, candidateMap);
                    if (before.DiffersFrom(after))
                    {
                        beforeList.Add(before);
                        afterList.Add(after);
                        anyChanged = true;
                    }
                }

                if (anyChanged)
                {
                    PushBoardUndo(beforeList, afterList);
                    PlaySafeSound("Drums/Snare2", 0.5f);
                    RefreshAffectedCandidateCounters(afterList);
                }
                return false;
            }
        }

        public bool HandleSetMark(string helpText)
        {
            if (paintMode) return false;

            List<Individual> targets = GetTargetCells();
            if (targets.Count == 0) return false;

            string token = "<color=blue>" + helpText + "</color>";
            List<CellSnapshot> beforeList = new List<CellSnapshot>();
            List<CellSnapshot> afterList = new List<CellSnapshot>();
            bool anyChanged = false;

            for (int i = 0; i < targets.Count; i++)
            {
                Individual cell = targets[i];
                if (!string.IsNullOrEmpty(cell.genotype)) continue;

                CellSnapshot before = CellSnapshot.Capture(cell, candidateMap);
                if (cell.genotypeText != null)
                {
                    cell.genotypeText.text = cell.genotypeText.text + token;
                }
                CellSnapshot after = CellSnapshot.Capture(cell, candidateMap);
                if (before.DiffersFrom(after))
                {
                    beforeList.Add(before);
                    afterList.Add(after);
                    anyChanged = true;
                }
            }

            if (anyChanged)
            {
                PushBoardUndo(beforeList, afterList);
                PlaySafeSound("Drums/Snare2", 0.5f);
            }
            return false;
        }

        private void ClearSelectedCells()
        {
            ClearButtonFocus();
            if (paintMode) return;
            List<Individual> targets = GetTargetCells();
            if (targets.Count > 0)
            {
                ClearCellsWithUndo(targets);
            }
        }

        private void ClearCellsWithUndo(List<Individual> targets)
        {
            if (targets == null || targets.Count == 0) return;

            List<CellSnapshot> beforeList = new List<CellSnapshot>();
            List<CellSnapshot> afterList = new List<CellSnapshot>();
            bool anyChanged = false;

            for (int i = 0; i < targets.Count; i++)
            {
                Individual cell = targets[i];
                if (cell == null) continue;

                CellSnapshot before = CellSnapshot.Capture(cell, candidateMap);

                cell.genotype = string.Empty;
                if (cell.genotypeText != null) cell.genotypeText.text = string.Empty;
                if (cell.phenotype == Phenotype.Free)
                {
                    Image img = cell.GetComponent<Image>();
                    if (img != null) img.color = Color.white;
                }
                candidateMap.Remove(cell);
                UpdateCandidateDisplay(cell);

                CellSnapshot after = CellSnapshot.Capture(cell, candidateMap);
                if (before.DiffersFrom(after))
                {
                    beforeList.Add(before);
                    afterList.Add(after);
                    anyChanged = true;
                }
            }

            PlaySafeSound("Drums/Hat1", 0.5f);

            if (anyChanged)
            {
                PushBoardUndo(beforeList, afterList);
                RefreshBoardAfterChange(afterList);
            }
        }

        public void OnFamilyClearAll(Family family)
        {
            if (suppressClearAllHook || family != CurrentFamily) return;
            candidateMap.Clear();
            RefreshAllCandidateDisplays();
            RefreshAllCandidateCounters();
        }

        public void OnCountersUpdated(Family family, int index)
        {
            if (family != CurrentFamily) return;
            int n = family.rootCount;
            if (n <= 0) return;
            RefreshRowCandidateCounter(index / n);
            RefreshColCandidateCounter(index % n);
        }

        private void RefreshBoardAfterChange(List<CellSnapshot> changedCells)
        {
            if (CurrentFamily == null) return;
            int n = CurrentFamily.rootCount;
            bool[] dirtyRows = new bool[n];
            bool[] dirtyCols = new bool[n];

            for (int i = 0; i < changedCells.Count; i++)
            {
                int idx = changedCells[i].Cell.index;
                if (n > 0)
                {
                    int r = idx / n;
                    int c = idx % n;
                    if (r >= 0 && r < n) dirtyRows[r] = true;
                    if (c >= 0 && c < n) dirtyCols[c] = true;
                }
            }

            for (int r = 0; r < n; r++)
            {
                if (dirtyRows[r]) CurrentFamily.UpdateCounters(r * n);
            }
            for (int c = 0; c < n; c++)
            {
                if (dirtyCols[c]) CurrentFamily.UpdateCounters(c);
            }

            RefreshAllCandidateCounters();
            CurrentFamily.Check_Relationship_Error();
            CurrentFamily.Check_Whether_Win();
            UpdateUIState();
        }

        private void RefreshAffectedCandidateCounters(List<CellSnapshot> changedCells)
        {
            if (CurrentFamily == null) return;
            int n = CurrentFamily.rootCount;
            if (n <= 0) return;

            bool[] dirtyRows = new bool[n];
            bool[] dirtyCols = new bool[n];
            for (int i = 0; i < changedCells.Count; i++)
            {
                int idx = changedCells[i].Cell.index;
                int r = idx / n;
                int c = idx % n;
                if (r >= 0 && r < n) dirtyRows[r] = true;
                if (c >= 0 && c < n) dirtyCols[c] = true;
            }
            for (int r = 0; r < n; r++)
            {
                if (dirtyRows[r]) RefreshRowCandidateCounter(r);
            }
            for (int c = 0; c < n; c++)
            {
                if (dirtyCols[c]) RefreshColCandidateCounter(c);
            }
        }

        private void RefreshAllCandidateCounters()
        {
            if (CurrentFamily == null) return;
            int n = CurrentFamily.rootCount;
            for (int i = 0; i < n; i++)
            {
                RefreshRowCandidateCounter(i);
                RefreshColCandidateCounter(i);
            }
        }

        private void RefreshRowCandidateCounter(int r)
        {
            if (CurrentFamily == null || rowCandCounterTexts == null || r < 0 || r >= rowCandCounterTexts.Length) return;
            Text overlay = rowCandCounterTexts[r];
            if (overlay == null) return;

            int n = CurrentFamily.rootCount;
            if (CurrentFamily.QRowCounters == null || r >= CurrentFamily.QRowCounters.Length
                || CurrentFamily.ARowTexts == null || r >= CurrentFamily.ARowTexts.Length
                || CurrentFamily.ARowTexts[r] == null
                || !CurrentFamily.ARowTexts[r].gameObject.activeSelf
                || CurrentFamily.QRowCounters[r] < 0)
            {
                overlay.text = string.Empty;
                return;
            }

            int formalSum = CurrentFamily.ARowCounters[r];
            int target = CurrentFamily.QRowCounters[r];
            bool hasCand = false;
            int minAdd = 0;
            int maxAdd = 0;

            for (int c = 0; c < n; c++)
            {
                int idx = r * n + c;
                if (idx >= CurrentFamily.members.Count) continue;
                Individual cell = CurrentFamily.members[idx];
                if (!string.IsNullOrEmpty(cell.genotype)) continue;

                List<string> cands;
                if (candidateMap.TryGetValue(cell, out cands) && cands != null && cands.Count > 0)
                {
                    hasCand = true;
                    int cMin = int.MaxValue;
                    int cMax = int.MinValue;
                    for (int k = 0; k < cands.Count; k++)
                    {
                        int d = CountDominant(CurrentFamily.gameMode, cands[k]);
                        if (d < cMin) cMin = d;
                        if (d > cMax) cMax = d;
                    }
                    minAdd += cMin;
                    maxAdd += cMax;
                }
            }

            ApplyCounterOverlayText(overlay, hasCand, formalSum + minAdd, formalSum + maxAdd, target);
        }

        private void RefreshColCandidateCounter(int c)
        {
            if (CurrentFamily == null || colCandCounterTexts == null || c < 0 || c >= colCandCounterTexts.Length) return;
            Text overlay = colCandCounterTexts[c];
            if (overlay == null) return;

            int n = CurrentFamily.rootCount;
            if (CurrentFamily.QColumnCounters == null || c >= CurrentFamily.QColumnCounters.Length
                || CurrentFamily.AColumnTexts == null || c >= CurrentFamily.AColumnTexts.Length
                || CurrentFamily.AColumnTexts[c] == null
                || !CurrentFamily.AColumnTexts[c].gameObject.activeSelf
                || CurrentFamily.QColumnCounters[c] < 0)
            {
                overlay.text = string.Empty;
                return;
            }

            int formalSum = CurrentFamily.AColumnCounters[c];
            int target = CurrentFamily.QColumnCounters[c];
            bool hasCand = false;
            int minAdd = 0;
            int maxAdd = 0;

            for (int r = 0; r < n; r++)
            {
                int idx = r * n + c;
                if (idx >= CurrentFamily.members.Count) continue;
                Individual cell = CurrentFamily.members[idx];
                if (!string.IsNullOrEmpty(cell.genotype)) continue;

                List<string> cands;
                if (candidateMap.TryGetValue(cell, out cands) && cands != null && cands.Count > 0)
                {
                    hasCand = true;
                    int cMin = int.MaxValue;
                    int cMax = int.MinValue;
                    for (int k = 0; k < cands.Count; k++)
                    {
                        int d = CountDominant(CurrentFamily.gameMode, cands[k]);
                        if (d < cMin) cMin = d;
                        if (d > cMax) cMax = d;
                    }
                    minAdd += cMin;
                    maxAdd += cMax;
                }
            }

            ApplyCounterOverlayText(overlay, hasCand, formalSum + minAdd, formalSum + maxAdd, target);
        }

        private void ApplyCounterOverlayText(Text overlay, bool hasCand, int tMin, int tMax, int target)
        {
            if (!hasCand)
            {
                overlay.text = string.Empty;
                return;
            }

            overlay.text = (tMin == tMax)
                ? string.Format("({0})", tMin)
                : string.Format("({0}~{1})", tMin, tMax);

            if (tMin > target)
            {
                overlay.color = NativeStyle.Darken(style.PalRed, 0.90f);
            }
            else if (tMin == target && tMax == target)
            {
                overlay.color = NativeStyle.Darken(style.PalGreen, 0.80f);
            }
            else
            {
                overlay.color = NativeStyle.Darken(style.PalBlue, 0.82f);
            }
        }

        private int CountDominant(GameMode mode, string genotype)
        {
            if (string.IsNullOrEmpty(genotype)) return 0;
            int count = 0;
            for (int i = 0; i < genotype.Length; i++)
            {
                char ch = genotype[i];
                if (mode == GameMode.Monogenic)
                {
                    if (ch == 'R') count++;
                }
                else if (mode == GameMode.Maternal_effect)
                {
                    if (ch == 'D') count++;
                }
                else if (mode == GameMode.X_linked)
                {
                    if (ch == 'B') count++;
                }
                else if (mode == GameMode.Digenic)
                {
                    if (ch == 'R' || ch == 'G') count++;
                }
            }
            return count;
        }

        private void SortCandidates(List<string> list)
        {
            list.Sort(delegate (string a, string b)
            {
                int ia = Array.IndexOf(CanonicalOrder, a);
                int ib = Array.IndexOf(CanonicalOrder, b);
                if (ia < 0) ia = 999;
                if (ib < 0) ib = 999;
                if (ia != ib) return ia.CompareTo(ib);
                return string.Compare(a, b, StringComparison.Ordinal);
            });
        }

        private void RefreshAllCandidateDisplays()
        {
            if (CurrentFamily == null || CurrentFamily.members == null) return;
            for (int i = 0; i < CurrentFamily.members.Count; i++)
            {
                UpdateCandidateDisplay(CurrentFamily.members[i]);
            }
        }

        private void UpdateCandidateDisplay(Individual cell)
        {
            Text txt;
            if (cell == null || !candidateTexts.TryGetValue(cell, out txt) || txt == null) return;

            List<string> cands;
            if (!string.IsNullOrEmpty(cell.genotype)
                || !candidateMap.TryGetValue(cell, out cands)
                || cands == null || cands.Count == 0)
            {
                txt.text = string.Empty;
                txt.gameObject.SetActive(false);
                return;
            }

            SortCandidates(cands);
            int maxLen = 0;
            for (int i = 0; i < cands.Count; i++)
            {
                string trimmed = cands[i].Trim();
                if (trimmed.Length > maxLen) maxLen = trimmed.Length;
            }

            int perLine;
            if (maxLen <= 2) perLine = 2;
            else if (cands.Count <= 2) perLine = 1;
            else if (cands.Count <= 4) perLine = 2;
            else perLine = 3;

            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < cands.Count; i++)
            {
                if (i > 0)
                {
                    sb.Append((i % perLine == 0) ? "\n" : " ");
                }
                sb.Append(cands[i].Trim());
            }

            txt.text = sb.ToString();

            Image img = cell.GetComponent<Image>();
            Color bg = img != null ? img.color : Color.white;
            float lum = NativeStyle.Luminance(bg);
            Outline ol = txt.GetComponent<Outline>();
            if (lum > 0.55f)
            {
                txt.color = NativeStyle.Darken(style.PalBlue, 0.72f);
                if (ol != null) ol.effectColor = new Color(1f, 1f, 1f, 0.70f);
            }
            else
            {
                txt.color = new Color(1f, 1f, 1f, 0.97f);
                if (ol != null) ol.effectColor = new Color(0f, 0f, 0f, 0.50f);
            }

            txt.gameObject.SetActive(true);
        }

        // --- Decoupled Board Undo / Redo ---

        private void PushBoardUndo(List<CellSnapshot> before, List<CellSnapshot> after)
        {
            BoardUndoStep step = new BoardUndoStep();
            step.BeforeCells = before;
            step.AfterCells = after;
            boardUndoStack.Add(step);
            if (boardUndoStack.Count > MaxBoardUndoSteps)
            {
                boardUndoStack.RemoveAt(0);
            }
            boardRedoStack.Clear();
            UpdateUIState();
        }

        private void UndoBoard()
        {
            ClearButtonFocus();
            if (boardUndoStack.Count == 0) return;
            BoardUndoStep step = boardUndoStack[boardUndoStack.Count - 1];
            boardUndoStack.RemoveAt(boardUndoStack.Count - 1);
            boardRedoStack.Add(step);

            ApplyCellSnapshots(step.BeforeCells);
            PlaySafeSound("Drums/Hat1", 0.4f);
            UpdateUIState();
        }

        private void RedoBoard()
        {
            ClearButtonFocus();
            if (boardRedoStack.Count == 0) return;
            BoardUndoStep step = boardRedoStack[boardRedoStack.Count - 1];
            boardRedoStack.RemoveAt(boardRedoStack.Count - 1);
            boardUndoStack.Add(step);

            ApplyCellSnapshots(step.AfterCells);
            PlaySafeSound("Drums/Snare1", 0.4f);
            UpdateUIState();
        }

        private void ApplyCellSnapshots(List<CellSnapshot> snaps)
        {
            if (snaps == null || snaps.Count == 0) return;
            suppressClearAllHook = true;
            try
            {
                for (int i = 0; i < snaps.Count; i++)
                {
                    CellSnapshot s = snaps[i];
                    if (s.Cell == null) continue;
                    s.Cell.genotype = s.Genotype;
                    if (s.Cell.genotypeText != null) s.Cell.genotypeText.text = s.DisplayText;
                    Image img = s.Cell.GetComponent<Image>();
                    if (img != null) img.color = s.CellColor;

                    if (s.Candidates != null && s.Candidates.Count > 0)
                    {
                        candidateMap[s.Cell] = new List<string>(s.Candidates);
                    }
                    else
                    {
                        candidateMap.Remove(s.Cell);
                    }
                    UpdateCandidateDisplay(s.Cell);
                }
                RefreshBoardAfterChange(snaps);
            }
            finally
            {
                suppressClearAllHook = false;
            }
        }

        // --- Decoupled Paint Undo ---

        private void PushPaintUndo(List<DrawStroke> beforeStrokes)
        {
            PaintUndoStep step = new PaintUndoStep();
            step.BeforeStrokes = beforeStrokes;
            paintUndoStack.Add(step);
            if (paintUndoStack.Count > MaxPaintUndoSteps)
            {
                paintUndoStack.RemoveAt(0);
            }
            UpdateUIState();
        }

        private void UndoPaint()
        {
            ClearButtonFocus();
            if (paintUndoStack.Count == 0) return;
            PaintUndoStep step = paintUndoStack[paintUndoStack.Count - 1];
            paintUndoStack.RemoveAt(paintUndoStack.Count - 1);

            strokes.Clear();
            strokes.AddRange(step.BeforeStrokes);
            RebuildDrawTexture();

            PlaySafeSound("Drums/Hat1", 0.35f);
            UpdateUIState();
        }

        // --- Freehand Pencil Drawing ---

        private void HandlePaintInput()
        {
            bool leftDown = Input.GetMouseButtonDown(0);
            bool rightDown = Input.GetMouseButtonDown(1);

            if (!isDrawing && (leftDown || rightDown))
            {
                if (IsPointerOverQoLUI()) return;
                Vector2 uv;
                if (TryGetDrawUV(Input.mousePosition, out uv))
                {
                    isDrawing = true;
                    strokeBeforeDrag = new List<DrawStroke>(strokes);
                    activeStroke = new DrawStroke();
                    activeStroke.IsEraser = rightDown;
                    activeStroke.Color = rightDown ? new Color32(0, 0, 0, 0) : paintPalette[activeColorIndex];
                    activeStroke.Radius = rightDown ? EraserRadius : PenRadius;
                    activeStroke.Points.Add(uv);
                    lastDrawUV = uv;
                    RasterizeDiskUV(uv, activeStroke.Color, activeStroke.Radius);
                    drawTextureDirty = true;
                }
            }

            if (isDrawing && activeStroke != null)
            {
                int btn = activeStroke.IsEraser ? 1 : 0;
                if (Input.GetMouseButton(btn))
                {
                    Vector2 uv;
                    if (TryGetDrawUV(Input.mousePosition, out uv))
                    {
                        if ((uv - lastDrawUV).sqrMagnitude > 0.0000005f)
                        {
                            activeStroke.Points.Add(uv);
                            RasterizeSegmentUV(lastDrawUV, uv, activeStroke.Color, activeStroke.Radius);
                            lastDrawUV = uv;
                            drawTextureDirty = true;
                        }
                    }
                }
                else
                {
                    FinishActiveStrokeIfAny();
                }
            }
        }

        private void FinishActiveStrokeIfAny()
        {
            if (!isDrawing || activeStroke == null) return;
            strokes.Add(activeStroke);
            PushPaintUndo(strokeBeforeDrag);
            activeStroke = null;
            strokeBeforeDrag = null;
            isDrawing = false;
        }

        private void ClearPaintWithUndo()
        {
            ClearButtonFocus();
            if (strokes.Count == 0) return;
            List<DrawStroke> before = new List<DrawStroke>(strokes);
            strokes.Clear();
            PushPaintUndo(before);
            ClearPixelBuffer();
            drawTextureDirty = true;
            PlaySafeSound("Drums/Hat1", 0.35f);
            UpdateUIState();
        }

        private bool TryGetDrawUV(Vector3 screenPos, out Vector2 uv)
        {
            uv = Vector2.zero;
            if (drawRect == null) return false;
            Vector2 localPt;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(drawRect, screenPos, GetCanvasCamera(), out localPt))
            {
                return false;
            }
            Rect r = drawRect.rect;
            if (r.width <= 0f || r.height <= 0f) return false;
            uv.x = Mathf.Clamp01((localPt.x - r.xMin) / r.width);
            uv.y = Mathf.Clamp01((localPt.y - r.yMin) / r.height);
            return true;
        }

        private void ClearPixelBuffer()
        {
            if (pixelBuffer == null) return;
            Color32 zero = new Color32(0, 0, 0, 0);
            for (int i = 0; i < pixelBuffer.Length; i++)
            {
                pixelBuffer[i] = zero;
            }
        }

        private void RebuildDrawTexture()
        {
            if (pixelBuffer == null || drawTexture == null) return;
            ClearPixelBuffer();
            for (int s = 0; s < strokes.Count; s++)
            {
                DrawStroke st = strokes[s];
                if (st.Points.Count == 0) continue;
                RasterizeDiskUV(st.Points[0], st.Color, st.Radius);
                for (int p = 1; p < st.Points.Count; p++)
                {
                    RasterizeSegmentUV(st.Points[p - 1], st.Points[p], st.Color, st.Radius);
                }
            }
            drawTextureDirty = true;
        }

        private void RasterizeSegmentUV(Vector2 uvA, Vector2 uvB, Color32 color, int radius)
        {
            float ax = uvA.x * (DrawTexWidth - 1);
            float ay = uvA.y * (DrawTexHeight - 1);
            float bx = uvB.x * (DrawTexWidth - 1);
            float by = uvB.y * (DrawTexHeight - 1);

            float dx = bx - ax;
            float dy = by - ay;
            float dist = Mathf.Sqrt(dx * dx + dy * dy);
            int steps = Mathf.Max(1, Mathf.CeilToInt(dist / Mathf.Max(1f, radius * 0.45f)));

            for (int i = 0; i <= steps; i++)
            {
                float t = (float)i / steps;
                RasterizeDiskPx(Mathf.RoundToInt(ax + dx * t), Mathf.RoundToInt(ay + dy * t), color, radius);
            }
        }

        private void RasterizeDiskUV(Vector2 uv, Color32 color, int radius)
        {
            int cx = Mathf.RoundToInt(uv.x * (DrawTexWidth - 1));
            int cy = Mathf.RoundToInt(uv.y * (DrawTexHeight - 1));
            RasterizeDiskPx(cx, cy, color, radius);
        }

        private void RasterizeDiskPx(int cx, int cy, Color32 color, int radius)
        {
            if (pixelBuffer == null) return;
            int r2 = radius * radius;
            int minY = Mathf.Max(0, cy - radius);
            int maxY = Mathf.Min(DrawTexHeight - 1, cy + radius);
            int minX = Mathf.Max(0, cx - radius);
            int maxX = Mathf.Min(DrawTexWidth - 1, cx + radius);

            for (int y = minY; y <= maxY; y++)
            {
                int dy = y - cy;
                int dy2 = dy * dy;
                int rowOffset = y * DrawTexWidth;
                for (int x = minX; x <= maxX; x++)
                {
                    int dx = x - cx;
                    if (dx * dx + dy2 <= r2)
                    {
                        pixelBuffer[rowOffset + x] = color;
                    }
                }
            }
        }

        private void PlaySafeSound(string path, float volume)
        {
            try
            {
                if (SoundManager.instance != null)
                {
                    SoundManager.instance.PlaySound(path, volume);
                }
            }
            catch (Exception)
            {
            }
        }
    }
}
