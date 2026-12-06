using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace Babel.Gameplay
{
    /// <summary>
    /// エモートのラジアルメニュー。PC のローカルリグに付ける。
    /// <see cref="PCControls.EmoteWheel"/>（既定 B / パッドの十字キー上）を押している間開き、マウスを動かした方向
    /// （パッドは右スティック）のエモートを、キーを離すと再生する。真ん中で離すと何もしない。
    /// すぐ離したときは開いたままになり、クリックかもう一度キーを押すと決定、右クリックで閉じる。
    /// 項目は <see cref="EmoteSet"/> の並び順（最大 <see cref="EmoteSet.k_MaxCount"/> 個）で上から時計回り。
    /// 開いている間は視点が動かない（<see cref="PCInputRouter"/> が <see cref="IsOpen"/> を見る）。
    /// </summary>
    public class PCEmoteWheel : MonoBehaviour
    {
        [Tooltip("外側の半径（画面の高さが 1080 のときのピクセル数。画面の大きさに合わせて伸び縮みする）")]
        [SerializeField] float m_OuterRadius = 260f;
        [SerializeField] float m_InnerRadius = 80f;
        [Tooltip("隣の項目とのすき間（度）")]
        [SerializeField] float m_GapDegrees = 1.5f;
        [Tooltip("中心からこの割合（外側の半径に対して）より外に向けると選ばれる")]
        [SerializeField, Range(0.05f, 0.9f)] float m_SelectThreshold = 0.25f;
        [Tooltip("マウスの移動量を、メニューのカーソルの移動に変える倍率")]
        [SerializeField] float m_MouseScale = 1f;
        [Tooltip("これより短く押して離したら、開いたままにする（秒）")]
        [SerializeField] float m_TapSeconds = 0.25f;
        [SerializeField] Color m_SlotColor = new(0.07f, 0.08f, 0.11f, 0.78f);
        [SerializeField] Color m_HighlightColor = new(1f, 0.76f, 0.28f, 0.92f);
        [SerializeField] Color m_PlayingColor = new(0.35f, 0.75f, 1f, 0.55f);
        [Tooltip("開いている間、画面全体を暗くする濃さ")]
        [SerializeField, Range(0f, 1f)] float m_Dim = 0.25f;
        [Tooltip("アイコンの大きさ（画面の高さが 1080 のときのピクセル数）")]
        [SerializeField] float m_IconSize = 56f;

        /// <summary>このクライアントでメニューが開いているか。</summary>
        public static bool IsOpen { get; private set; }

        bool m_Open, m_Sticky;
        float m_OpenedAt;
        Vector2 m_Pointer; // 中心からのカーソルの位置（基準ピクセル、上が +y）

        /// <summary>カーソルが指している項目（EmoteSet の番号）。無ければ -1。</summary>
        public int Highlighted { get; private set; } = -1;

        static Material s_Material;
        GUIStyle m_Label, m_Title, m_Hint;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => IsOpen = false;

        static EmoteSet CurrentSet => PCEmoteController.Local != null ? PCEmoteController.Local.Set : null;

        void OnDisable() => Close();

        // ------------------------------------------------------------------
        // 操作（テストからも呼ぶ）
        // ------------------------------------------------------------------

        public void Open()
        {
            var set = CurrentSet;
            if (set == null || set.Count == 0) return;
            m_Open = IsOpen = true;
            m_Sticky = false;
            m_OpenedAt = Time.unscaledTime;
            m_Pointer = Vector2.zero;
            Highlighted = -1;
        }

        public void Close()
        {
            if (!m_Open) return;
            m_Open = IsOpen = false;
            m_Sticky = false;
            Highlighted = -1;
        }

        /// <summary><paramref name="slot"/> 番目の方向へカーソルを向ける（テスト用）。</summary>
        public void PointAtSlot(int slot)
        {
            var set = CurrentSet;
            if (set == null) return;
            int n = set.Count;
            if (n <= 0) return;
            float a = slot * (360f / n) * Mathf.Deg2Rad;
            m_Pointer = new Vector2(Mathf.Sin(a), Mathf.Cos(a)) * m_OuterRadius * 0.7f;
            UpdateHighlight(set);
        }

        /// <summary>指している項目を再生して閉じる。何も指していなければ閉じるだけ。</summary>
        public bool Confirm()
        {
            int index = Highlighted;
            Close();
            var emote = PCEmoteController.Local;
            return index >= 0 && emote != null && emote.Request(index);
        }

        // ------------------------------------------------------------------

        void Update()
        {
            var set = CurrentSet;
            if (PCSettingsMenu.IsOpen || set == null || set.Count == 0)
            {
                Close();
                return;
            }

            var action = PCControls.EmoteWheel;
            if (!m_Open)
            {
                if (action.WasPressedThisFrame()) Open();
                return;
            }

            ReadPointer();
            UpdateHighlight(set);

            var mouse = Mouse.current;
            if (mouse != null && mouse.rightButton.wasPressedThisFrame)
            {
                Close();
                return;
            }
            if (mouse != null && mouse.leftButton.wasPressedThisFrame && Highlighted >= 0)
            {
                Confirm();
                return;
            }

            if (m_Sticky)
            {
                if (action.WasPressedThisFrame()) Confirm();
                return;
            }
            if (action.WasReleasedThisFrame())
            {
                if (Highlighted >= 0) Confirm();
                else if (Time.unscaledTime - m_OpenedAt < m_TapSeconds) m_Sticky = true;
                else Close();
            }
        }

        void ReadPointer()
        {
            float scale = Mathf.Max(0.01f, Screen.height / 1080f);
            var mouse = Mouse.current;
            if (mouse != null) m_Pointer += mouse.delta.ReadValue() * (m_MouseScale / scale);

            var pad = Gamepad.current;
            if (pad != null)
            {
                var stick = pad.rightStick.ReadValue();
                // スティックは倒した方向をそのまま使う。戻したときは最後の向きを残す（離して決定できるように）
                if (stick.sqrMagnitude > 0.25f) m_Pointer = stick.normalized * m_OuterRadius * Mathf.Clamp01(stick.magnitude);
            }
            m_Pointer = Vector2.ClampMagnitude(m_Pointer, m_OuterRadius);
        }

        void UpdateHighlight(EmoteSet set)
        {
            int n = set.Count;
            if (n <= 0 || m_Pointer.magnitude < m_OuterRadius * m_SelectThreshold)
            {
                Highlighted = -1;
                return;
            }
            Highlighted = SlotAt(m_Pointer, n);
        }

        /// <summary>方向 <paramref name="dir"/>（上が +y）が何番目の項目か。上が 0 で時計回り。</summary>
        static int SlotAt(Vector2 dir, int n)
        {
            float angle = Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg; // 上 0、右 90
            float step = 360f / n;
            return Mathf.FloorToInt(Mathf.Repeat(angle + step * 0.5f, 360f) / step) % n;
        }

        // ------------------------------------------------------------------
        // 表示（IMGUI。扇形は GL で描く）
        // ------------------------------------------------------------------

        void OnGUI()
        {
            if (!m_Open || Event.current.type != EventType.Repaint) return;
            var set = CurrentSet;
            if (set == null) return;
            GUI.depth = -10; // HUD より手前
            EnsureStyles();

            float scale = Screen.height / 1080f;
            var center = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
            float outer = m_OuterRadius * scale, inner = m_InnerRadius * scale;
            int n = set.Count;
            var playing = PCEmoteController.Local != null ? PCEmoteController.Local.CurrentIndex : -1;

            if (m_Dim > 0f)
            {
                var prev = GUI.color;
                GUI.color = new Color(0f, 0f, 0f, m_Dim);
                GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
                GUI.color = prev;
            }

            // 扇形
            if (EnsureMaterial())
            {
                s_Material.SetPass(0);
                GL.PushMatrix();
                GL.LoadPixelMatrix(0, Screen.width, Screen.height, 0); // IMGUI と同じく左上が原点
                GL.Begin(GL.TRIANGLES);
                float step = 360f / n;
                for (int i = 0; i < n; i++)
                {
                    int index = i;
                    var color = index == Highlighted ? m_HighlightColor : index == playing ? m_PlayingColor : m_SlotColor;
                    float grow = index == Highlighted ? 8f * scale : 0f;
                    Sector(center, inner, outer + grow, i * step - step * 0.5f + m_GapDegrees * 0.5f, i * step + step * 0.5f - m_GapDegrees * 0.5f, color);
                }
                // 真ん中の円とカーソル
                Sector(center, 0f, inner - 4f * scale, 0f, 360f, new Color(0.05f, 0.06f, 0.08f, 0.6f));
                var p = center + new Vector2(m_Pointer.x, -m_Pointer.y) * scale;
                Sector(p, 0f, 6f * scale, 0f, 360f, new Color(1f, 1f, 1f, 0.9f));
                GL.End();
                GL.PopMatrix();
            }

            // 名前とアイコン
            float mid = (inner + outer) * 0.5f;
            float iconSize = m_IconSize * scale;
            m_Label.fontSize = Mathf.RoundToInt(18 * scale);
            for (int i = 0; i < n; i++)
            {
                int index = i;
                var entry = set.Get(index);
                float a = i * (360f / n) * Mathf.Deg2Rad;
                var pos = center + new Vector2(Mathf.Sin(a), -Mathf.Cos(a)) * mid;
                bool hasIcon = entry.icon != null;
                if (hasIcon) DrawSprite(new Rect(pos.x - iconSize * 0.5f, pos.y - iconSize * 0.5f - 10f * scale, iconSize, iconSize), entry.icon);
                var labelRect = hasIcon
                    ? new Rect(pos.x - 80f * scale, pos.y + iconSize * 0.5f - 10f * scale, 160f * scale, 26f * scale)
                    : new Rect(pos.x - 80f * scale, pos.y - 13f * scale, 160f * scale, 26f * scale);
                string label = index == Highlighted ? $"<color=#1a1206>{entry.displayName}</color>" : entry.displayName;
                Shadowed(labelRect, label, m_Label, index != Highlighted);
            }

            // 真ん中: 選んでいるものと案内
            m_Title.fontSize = Mathf.RoundToInt(22 * scale);
            m_Hint.fontSize = Mathf.RoundToInt(14 * scale);
            var sel = set.Get(Highlighted);
            Shadowed(new Rect(center.x - inner, center.y - 22f * scale, inner * 2f, 30f * scale), sel != null ? sel.displayName : "エモート", m_Title, true);
            string key = PCControls.KeyLabel(PCControls.EmoteWheel);
            string hint = m_Sticky ? $"クリック / [{key}] で決定" : "離して決定";
            Shadowed(new Rect(center.x - inner, center.y + 6f * scale, inner * 2f, 22f * scale), hint, m_Hint, true);

            // 下: 閉じ方
            Shadowed(new Rect(0, center.y + outer + 16f * scale, Screen.width, 24f * scale), "右クリックで閉じる", m_Hint, true);
        }

        static void Sector(Vector2 c, float r0, float r1, float fromDeg, float toDeg, Color color)
        {
            int segments = Mathf.Max(2, Mathf.CeilToInt((toDeg - fromDeg) / 4f));
            GL.Color(color);
            for (int s = 0; s < segments; s++)
            {
                float a0 = Mathf.Lerp(fromDeg, toDeg, s / (float)segments) * Mathf.Deg2Rad;
                float a1 = Mathf.Lerp(fromDeg, toDeg, (s + 1) / (float)segments) * Mathf.Deg2Rad;
                // 上が 0 度、時計回り（画面は下が +y）
                var d0 = new Vector2(Mathf.Sin(a0), -Mathf.Cos(a0));
                var d1 = new Vector2(Mathf.Sin(a1), -Mathf.Cos(a1));
                Vector2 i0 = c + d0 * r0, i1 = c + d1 * r0, o0 = c + d0 * r1, o1 = c + d1 * r1;
                GL.Vertex3(i0.x, i0.y, 0f); GL.Vertex3(o0.x, o0.y, 0f); GL.Vertex3(o1.x, o1.y, 0f);
                if (r0 > 0f) { GL.Vertex3(i0.x, i0.y, 0f); GL.Vertex3(o1.x, o1.y, 0f); GL.Vertex3(i1.x, i1.y, 0f); }
            }
        }

        static bool EnsureMaterial()
        {
            if (s_Material != null) return true;
            var shader = Shader.Find("Hidden/Internal-Colored");
            if (shader == null) return false;
            s_Material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            s_Material.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            s_Material.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            s_Material.SetInt("_Cull", (int)CullMode.Off);
            s_Material.SetInt("_ZWrite", 0);
            s_Material.SetInt("_ZTest", (int)CompareFunction.Always);
            return true;
        }

        static void DrawSprite(Rect r, Sprite sprite)
        {
            var tex = sprite.texture;
            var tr = sprite.textureRect;
            var uv = new Rect(tr.x / tex.width, tr.y / tex.height, tr.width / tex.width, tr.height / tex.height);
            GUI.DrawTextureWithTexCoords(r, tex, uv);
        }

        void EnsureStyles()
        {
            if (m_Label != null) return;
            m_Label = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, richText = true, fontStyle = FontStyle.Bold, wordWrap = false };
            m_Label.normal.textColor = Color.white;
            m_Title = new GUIStyle(m_Label);
            m_Hint = new GUIStyle(m_Label) { fontStyle = FontStyle.Normal };
            m_Hint.normal.textColor = new Color(1f, 1f, 1f, 0.8f);
        }

        static void Shadowed(Rect r, string text, GUIStyle style, bool shadow)
        {
            if (shadow)
            {
                var prev = style.normal.textColor;
                style.normal.textColor = new Color(0, 0, 0, 0.8f);
                GUI.Label(new Rect(r.x + 2, r.y + 2, r.width, r.height), System.Text.RegularExpressions.Regex.Replace(text, "<color=[^>]+>|</color>", ""), style);
                style.normal.textColor = prev;
            }
            GUI.Label(r, text, style);
        }
    }
}
