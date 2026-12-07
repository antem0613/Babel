using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 起動のしかたを選ぶ画面（Steam の起動オプションの選択のようなもの）。「VR で遊ぶ」「デスクトップで遊ぶ」の 2 つ。
/// 起動引数 <c>-babelRole VR|PC</c>、エディタの Multiplayer Play Mode タグ、テストの指定があるときは出さない
/// （Steam の起動オプションにそれぞれの引数を登録すれば、この画面を飛ばして起動できる）。
/// アプリの起動中に一度だけ出す。デスクトップの画面に重ねて出す（VR を選ぶまで HMD には何も出ない）。
/// Lobby UI のルートに付ける。
/// </summary>
public class LaunchModeScreen : MonoBehaviour
{
    [SerializeField] TMP_FontAsset m_Font;

    [Header("Colors")]
    [SerializeField] Color m_Background = new Color(0.08f, 0.09f, 0.12f, 1f);
    [SerializeField] Color m_Button = new Color(0.22f, 0.24f, 0.3f);
    [SerializeField] Color m_ButtonPrimary = new Color(0.95f, 0.72f, 0.25f);

    /// <summary>このアプリの起動中に選び終えたか（ゲームから戻ってきたときは出さない）。</summary>
    static bool s_Chosen;

    Canvas m_Canvas;
    TMP_Text m_Status;

    /// <summary>今この画面を出しているか。</summary>
    public static bool IsOpen { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { s_Chosen = false; IsOpen = false; }

    void Start()
    {
        if (s_Chosen || !RoleResolver.NeedsLaunchChoice || DebugFlags.Enabled) return;
        Build();
        IsOpen = true;
    }

    void Update()
    {
        // テストやエディタの操作で外からロールが決まったら閉じる
        if (IsOpen && !RoleResolver.NeedsLaunchChoice) Close();
    }

    void OnDestroy()
    {
        if (m_Canvas != null) Destroy(m_Canvas.gameObject);
        IsOpen = false;
    }

    void ChooseVR()
    {
        if (!RoleResolver.IsXRDeviceActive && !RoleResolver.TryStartXR())
        {
            m_Status.text = "VR 機器が見つかりません。HMD をつないで（Quest Link などを起動して）から、もう一度選んでください。";
            return;
        }
        RoleResolver.SetOverride(PlayerRole.VR);
        Close();
    }

    void ChooseDesktop()
    {
        RoleResolver.StopXRIfRunning();
        RoleResolver.SetOverride(PlayerRole.PC);
        Close();
    }

    void Close()
    {
        s_Chosen = true;
        IsOpen = false;
        if (m_Canvas != null) Destroy(m_Canvas.gameObject);
        m_Canvas = null;
    }

    // ------------------------------------------------------------------
    // UI
    // ------------------------------------------------------------------

    void Build()
    {
        var canvasGo = new GameObject("Launch Mode", typeof(RectTransform));
        m_Canvas = canvasGo.AddComponent<Canvas>();
        m_Canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        m_Canvas.sortingOrder = 1000;
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1600, 1000);
        canvasGo.AddComponent<GraphicRaycaster>();

        // 後ろのロビーを隠し、クリックも通さない
        var backdrop = NewRect("Backdrop", canvasGo.transform, Vector2.zero);
        backdrop.anchorMin = Vector2.zero;
        backdrop.anchorMax = Vector2.one;
        backdrop.offsetMin = backdrop.offsetMax = Vector2.zero;
        backdrop.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.9f);

        var panel = NewRect("Panel", canvasGo.transform, new Vector2(820, 520));
        panel.gameObject.AddComponent<Image>().color = m_Background;
        var layout = panel.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(48, 48, 40, 40);
        layout.spacing = 18;
        layout.childControlHeight = true;
        layout.childControlWidth = true;
        layout.childForceExpandHeight = false;

        MakeText(panel, "バベル", 56, FontStyles.Bold, 76);
        MakeText(panel, "遊び方を選んでください", 26, FontStyles.Normal, 40);

        MakeButton(panel, "VR でプレイ", null, ChooseVR, m_ButtonPrimary, Color.black);
        MakeButton(panel, "デスクトップPCでプレイ", null, ChooseDesktop, m_Button, Color.white);

        m_Status = MakeText(panel, "", 20, FontStyles.Normal, 56);
        m_Status.color = new Color(1f, 0.85f, 0.55f);
    }

    RectTransform NewRect(string name, Transform parent, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        rt.sizeDelta = size;
        return rt;
    }

    TMP_Text MakeText(Transform parent, string text, float size, FontStyles style, float height)
    {
        var rt = NewRect("Text", parent, new Vector2(0, height));
        rt.gameObject.AddComponent<LayoutElement>().preferredHeight = height;
        var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
        if (m_Font != null) t.font = m_Font;
        t.text = text;
        t.fontSize = size;
        t.fontStyle = style;
        t.color = Color.white;
        t.alignment = TextAlignmentOptions.MidlineLeft;
        t.textWrappingMode = TextWrappingModes.Normal;
        return t;
    }

    Button MakeButton(Transform parent, string label, string detail, UnityEngine.Events.UnityAction onClick, Color color, Color textColor)
    {
        var rt = NewRect(label, parent, new Vector2(0, 110));
        rt.gameObject.AddComponent<LayoutElement>().preferredHeight = 110;
        var img = rt.gameObject.AddComponent<Image>();
        img.color = color;
        var b = rt.gameObject.AddComponent<Button>();
        b.targetGraphic = img;
        b.onClick.AddListener(onClick);

        var v = rt.gameObject.AddComponent<VerticalLayoutGroup>();
        v.padding = new RectOffset(28, 28, 14, 14);
        v.childControlHeight = true;
        v.childControlWidth = true;
        v.childForceExpandHeight = false;
        var title = MakeText(rt, label, 32, FontStyles.Bold, 46);
        title.color = textColor;
        if (!string.IsNullOrEmpty(detail))
        {
            var sub = MakeText(rt, detail, 20, FontStyles.Normal, 30);
            sub.color = new Color(textColor.r, textColor.g, textColor.b, 0.75f);
        }
        else
        {
            v.childAlignment = TextAnchor.MiddleLeft;
        }
        return b;
    }
}
