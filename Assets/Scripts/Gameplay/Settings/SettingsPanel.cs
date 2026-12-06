using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Babel.Gameplay
{
    /// <summary>
    /// 設定画面の見た目をコードで組み立てる（uGUI）。上にタブ、真ん中に項目、下に「初期値に戻す」と「閉じる」。
    /// PC は画面に（<see cref="PCSettingsMenu"/>）、VR は空間に（<see cref="VRSettingsMenu"/>）置く。
    /// 表示中は毎フレーム <see cref="Tick"/> を呼ぶと、各項目が今の値を表示し直す。
    /// </summary>
    public class SettingsPanel
    {
        public const float k_Width = 960f, k_Height = 760f;
        const float k_Margin = 40f, k_ContentTop = 140f, k_RowHeight = 56f, k_ControlHeight = 44f, k_ColumnGap = 40f;

        static readonly Color k_Background = new(0.07f, 0.08f, 0.10f, 1f);
        static readonly Color k_ButtonNormal = new(0.20f, 0.22f, 0.27f, 1f);
        static readonly Color k_ButtonHover = new(0.30f, 0.33f, 0.40f, 1f);
        static readonly Color k_ButtonPressed = new(0.36f, 0.55f, 0.85f, 1f);
        static readonly Color k_Accent = new(0.40f, 0.65f, 1f, 1f);
        static readonly Color k_TrackColor = new(0.16f, 0.17f, 0.21f, 1f);
        static readonly Color k_SubText = new(0.75f, 0.78f, 0.85f, 1f);

        public RectTransform Root { get; }
        public event Action CloseRequested;

        readonly TMP_FontAsset m_Font;
        readonly List<Page> m_Pages = new();
        readonly RectTransform m_TabBar;
        readonly TextMeshProUGUI m_Hint;
        Page m_Current;

        public Page Current => m_Current;

        public SettingsPanel(Transform parent, string hint)
        {
            m_Font = VisualSettings.Current.font;

            Root = NewRect("Settings Panel", parent);
            Root.anchorMin = Root.anchorMax = Root.pivot = new Vector2(0.5f, 0.5f);
            Root.sizeDelta = new Vector2(k_Width, k_Height);
            AddImage(Root, k_Background);

            var title = Text(Root, "設定", 40, TextAlignmentOptions.Left);
            Place(title.rectTransform, k_Margin, 24, 400, 56);
            m_Hint = Text(Root, hint, 22, TextAlignmentOptions.Right);
            m_Hint.color = k_SubText;
            Place(m_Hint.rectTransform, k_Width - k_Margin - 500, 34, 500, 40);

            m_TabBar = NewRect("Tabs", Root);
            Place(m_TabBar, k_Margin, 84, k_Width - k_Margin * 2, 46);

            var reset = Button(Root, "初期値に戻す", () => { m_Current?.Reset?.Invoke(); });
            Place((RectTransform)reset.transform, k_Margin, k_Height - 80, 260, 56);
            var close = Button(Root, "閉じる", () => CloseRequested?.Invoke());
            Place((RectTransform)close.transform, k_Width - k_Margin - 220, k_Height - 80, 220, 56);
        }

        /// <summary>タブを 1 つ足す。最初に足したタブが最初に表示される。</summary>
        public Page AddPage(string title, int columns = 1)
        {
            var root = NewRect(title, Root);
            Place(root, k_Margin, k_ContentTop, k_Width - k_Margin * 2, k_Height - k_ContentTop - 96);
            var page = new Page(this, title, root, columns);

            var tab = Button(m_TabBar, title, () => Show(page));
            // タブが多いと幅が狭くなるので、名前は入る大きさまで縮める
            var label = tab.GetComponentInChildren<TextMeshProUGUI>();
            label.enableAutoSizing = true;
            label.fontSizeMin = 16f;
            label.fontSizeMax = 26f;
            label.margin = new Vector4(6f, 0f, 6f, 0f);
            page.TabButton = tab;
            m_Pages.Add(page);
            LayoutTabs();
            if (m_Current == null) Show(page);
            else root.gameObject.SetActive(false);
            return page;
        }

        /// <summary>タブのボタンを横に並べる。数が多ければ幅を縮める。</summary>
        void LayoutTabs()
        {
            const float gap = 12f;
            float width = Mathf.Min(200f, (m_TabBar.sizeDelta.x - gap * (m_Pages.Count - 1)) / m_Pages.Count);
            for (int i = 0; i < m_Pages.Count; i++)
                Place((RectTransform)m_Pages[i].TabButton.transform, i * (width + gap), 0, width, 46);
        }

        public void Show(Page page)
        {
            m_Current = page;
            foreach (var p in m_Pages)
            {
                bool on = p == page;
                p.Root.gameObject.SetActive(on);
                var colors = p.TabButton.colors;
                colors.normalColor = on ? k_ButtonPressed : k_ButtonNormal;
                colors.selectedColor = colors.normalColor;
                p.TabButton.colors = colors;
            }
            page.Refresh();
        }

        /// <summary>タブを名前で表示する（テスト用）。</summary>
        public bool Show(string title)
        {
            var page = m_Pages.Find(p => p.Title == title);
            if (page == null) return false;
            Show(page);
            return true;
        }

        public void Tick() => m_Current?.Refresh();

        // ---- 項目 ----

        public class Page
        {
            readonly SettingsPanel m_Panel;
            readonly int m_Columns;
            readonly float[] m_Y;
            readonly List<Action> m_Refreshers = new();

            public string Title { get; }
            public RectTransform Root { get; }
            public Button TabButton { get; internal set; }

            /// <summary>「初期値に戻す」を押したときに、このタブの項目を戻す処理。</summary>
            public Action Reset;

            internal Page(SettingsPanel panel, string title, RectTransform root, int columns)
            {
                m_Panel = panel;
                Title = title;
                Root = root;
                m_Columns = Mathf.Max(1, columns);
                m_Y = new float[m_Columns];
            }

            float ColumnWidth => (Root.sizeDelta.x - k_ColumnGap * (m_Columns - 1)) / m_Columns;
            float LabelWidth => m_Columns == 1 ? 340f : ColumnWidth * 0.45f;

            internal void Refresh()
            {
                foreach (var r in m_Refreshers) r();
            }

            /// <summary>次の行。左に名前を置き、右の操作部分の場所を返す。</summary>
            RectTransform Row(string label, int column, out float controlWidth)
            {
                column = Mathf.Clamp(column, 0, m_Columns - 1);
                float x = column * (ColumnWidth + k_ColumnGap);
                float y = m_Y[column];
                m_Y[column] += k_RowHeight;

                var name = m_Panel.Text(Root, label, 26, TextAlignmentOptions.Left);
                Place(name.rectTransform, x, y, LabelWidth - 10, k_ControlHeight);

                var area = NewRect(label, Root);
                controlWidth = ColumnWidth - LabelWidth;
                Place(area, x + LabelWidth, y, controlWidth, k_ControlHeight);
                return area;
            }

            public void Slider(string label, float min, float max, Func<float> get, Action<float> set, Func<float, string> format, bool wholeNumbers = false)
            {
                var area = Row(label, 0, out float width);
                var slider = m_Panel.CreateSlider(area, width - 130);
                slider.minValue = min;
                slider.maxValue = max;
                slider.wholeNumbers = wholeNumbers;
                slider.SetValueWithoutNotify(get());
                var value = m_Panel.Text(area, format(get()), 24, TextAlignmentOptions.Right);
                Place(value.rectTransform, width - 120, 0, 120, k_ControlHeight);
                slider.onValueChanged.AddListener(v => set(v));
                m_Refreshers.Add(() =>
                {
                    float v = get();
                    if (!Mathf.Approximately(slider.value, v)) slider.SetValueWithoutNotify(v);
                    value.text = format(v);
                });
            }

            public void Toggle(string label, Func<bool> get, Action<bool> set, Func<bool> interactable = null)
            {
                var area = Row(label, 0, out _);
                var button = m_Panel.Button(area, "", () => set(!get()));
                Place((RectTransform)button.transform, 0, 0, 160, k_ControlHeight);
                var text = button.GetComponentInChildren<TextMeshProUGUI>();
                m_Refreshers.Add(() =>
                {
                    bool on = get();
                    text.text = on ? "ON" : "OFF";
                    text.color = on ? k_Accent : Color.white;
                    button.interactable = interactable == null || interactable();
                });
            }

            public void Choice(string label, Func<string[]> options, Func<int> get, Action<int> set)
            {
                var area = Row(label, 0, out float width);
                var prev = m_Panel.Button(area, "<", () => Step(-1));
                Place((RectTransform)prev.transform, 0, 0, 56, k_ControlHeight);
                var next = m_Panel.Button(area, ">", () => Step(1));
                Place((RectTransform)next.transform, width - 56, 0, 56, k_ControlHeight);
                var value = m_Panel.Text(area, "", 24, TextAlignmentOptions.Center);
                Place(value.rectTransform, 60, 0, width - 120, k_ControlHeight);
                m_Refreshers.Add(() =>
                {
                    var list = options();
                    int i = get();
                    value.text = i >= 0 && i < list.Length ? list[i] : "-";
                });

                void Step(int dir)
                {
                    var list = options();
                    if (list.Length == 0) return;
                    int i = get();
                    i = i < 0 ? 0 : (i + dir + list.Length) % list.Length;
                    set(i);
                }
            }

            /// <summary>押すと動くボタン。<paramref name="confirm"/> なら 1 回目で確認の表示にし、3 秒以内にもう一度押すと動く。</summary>
            public void ActionButton(string label, string buttonText, Action onClick, bool confirm = false, Func<bool> interactable = null)
            {
                var area = Row(label, 0, out float width);
                float armedUntil = -1f;
                Button button = null;
                button = m_Panel.Button(area, buttonText, () =>
                {
                    if (confirm && Time.unscaledTime > armedUntil)
                    {
                        armedUntil = Time.unscaledTime + 3f;
                        return;
                    }
                    armedUntil = -1f;
                    onClick();
                });
                Place((RectTransform)button.transform, 0, 0, Mathf.Min(width, 320), k_ControlHeight);
                var text = button.GetComponentInChildren<TextMeshProUGUI>();
                m_Refreshers.Add(() =>
                {
                    bool armed = Time.unscaledTime <= armedUntil;
                    text.text = armed ? "もう一度押すと実行" : buttonText;
                    text.color = armed ? new Color(1f, 0.75f, 0.4f) : Color.white;
                    button.interactable = interactable == null || interactable();
                });
            }

            /// <summary>説明や状態の 1 行（名前の列も使う）。</summary>
            public void Info(Func<string> text, int column = 0)
            {
                column = Mathf.Clamp(column, 0, m_Columns - 1);
                float x = column * (ColumnWidth + k_ColumnGap);
                float y = m_Y[column];
                m_Y[column] += k_RowHeight;
                var label = m_Panel.Text(Root, "", 22, TextAlignmentOptions.Left);
                label.color = k_SubText;
                Place(label.rectTransform, x, y, Root.sizeDelta.x - x, k_ControlHeight);
                m_Refreshers.Add(() => label.text = text());
            }

            /// <summary>複数行の説明文（折り返す。リッチテキスト可）。<paramref name="rows"/> 行分の高さを使う。</summary>
            public void Paragraph(Func<string> text, float rows, float fontSize = 21f)
            {
                float y = m_Y[0];
                for (int i = 0; i < m_Y.Length; i++) m_Y[i] = y + k_RowHeight * rows;
                var label = m_Panel.Text(Root, "", fontSize, TextAlignmentOptions.TopLeft);
                label.textWrappingMode = TextWrappingModes.Normal;
                label.richText = true;
                label.lineSpacing = 8f;
                Place(label.rectTransform, 0, y, Root.sizeDelta.x, k_RowHeight * rows);
                m_Refreshers.Add(() => label.text = text());
            }

            /// <summary>キーの割り当て。押すと <paramref name="begin"/> を呼ぶ（割り当て待ちの間は <paramref name="waiting"/> が true）。</summary>
            public void KeyBinding(string label, int column, Func<string> display, Func<bool> waiting, Action begin)
            {
                var area = Row(label, column, out float width);
                var button = m_Panel.Button(area, "", begin);
                Place((RectTransform)button.transform, 0, 0, width, k_ControlHeight);
                var text = button.GetComponentInChildren<TextMeshProUGUI>();
                m_Refreshers.Add(() =>
                {
                    bool w = waiting();
                    text.text = w ? "キーを押す…" : display();
                    text.color = w ? new Color(1f, 0.75f, 0.4f) : Color.white;
                });
            }

            /// <summary>行の位置を飛ばす（区切り用）。</summary>
            public void Space(float rows = 0.5f)
            {
                for (int i = 0; i < m_Y.Length; i++) m_Y[i] += k_RowHeight * rows;
            }

            /// <summary>全部の列の、次の行の位置をそろえる。</summary>
            public void AlignColumns()
            {
                float max = 0f;
                foreach (var y in m_Y) max = Mathf.Max(max, y);
                for (int i = 0; i < m_Y.Length; i++) m_Y[i] = max;
            }
        }

        // ---- 部品 ----

        static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            return rt;
        }

        /// <summary>親の左上を原点に、下向きを正として置く。</summary>
        static void Place(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, h);
        }

        static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        static Image AddImage(RectTransform rt, Color color)
        {
            var image = rt.gameObject.AddComponent<Image>();
            image.color = color;
            return image;
        }

        TextMeshProUGUI Text(Transform parent, string text, float size, TextAlignmentOptions align)
        {
            var rt = NewRect("Text", parent);
            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            if (m_Font != null) t.font = m_Font;
            t.text = text;
            t.fontSize = size;
            t.alignment = align;
            t.color = Color.white;
            t.raycastTarget = false;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.overflowMode = TextOverflowModes.Ellipsis;
            return t;
        }

        Button Button(Transform parent, string label, Action onClick)
        {
            var rt = NewRect("Button", parent);
            var image = AddImage(rt, Color.white);
            var button = rt.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.colors = Colors();
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(() =>
            {
                // 選んだままだと Space / Enter でもう一度押されるので外す（キーの割り当て中に困る）
                if (UnityEngine.EventSystems.EventSystem.current != null) UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null);
                onClick();
            });
            var text = Text(rt, label, 26, TextAlignmentOptions.Center);
            Stretch(text.rectTransform);
            return button;
        }

        static ColorBlock Colors() => new()
        {
            normalColor = k_ButtonNormal,
            highlightedColor = k_ButtonHover,
            pressedColor = k_ButtonPressed,
            selectedColor = k_ButtonNormal,
            disabledColor = new Color(0.14f, 0.15f, 0.18f, 1f),
            colorMultiplier = 1f,
            fadeDuration = 0.08f,
        };

        Slider CreateSlider(RectTransform area, float width)
        {
            var rt = NewRect("Slider", area);
            Place(rt, 0, 0, width, k_ControlHeight);
            var slider = rt.gameObject.AddComponent<Slider>();
            slider.navigation = new Navigation { mode = Navigation.Mode.None };

            // 当たり判定を太くするため、透明な背景を全体に敷く
            AddImage(rt, new Color(0f, 0f, 0f, 0f));

            var track = NewRect("Track", rt);
            track.anchorMin = new Vector2(0f, 0.5f);
            track.anchorMax = new Vector2(1f, 0.5f);
            track.sizeDelta = new Vector2(0f, 12f);
            AddImage(track, k_TrackColor).raycastTarget = false;

            var fillArea = NewRect("Fill Area", rt);
            fillArea.anchorMin = new Vector2(0f, 0.5f);
            fillArea.anchorMax = new Vector2(1f, 0.5f);
            fillArea.sizeDelta = new Vector2(-24f, 12f);
            var fill = NewRect("Fill", fillArea);
            fill.sizeDelta = new Vector2(24f, 0f);
            AddImage(fill, k_Accent).raycastTarget = false;

            var handleArea = NewRect("Handle Area", rt);
            Stretch(handleArea);
            handleArea.offsetMin = new Vector2(12f, 0f);
            handleArea.offsetMax = new Vector2(-12f, 0f);
            var handle = NewRect("Handle", handleArea);
            handle.sizeDelta = new Vector2(24f, -6f);
            var handleImage = AddImage(handle, Color.white);

            slider.fillRect = fill;
            slider.handleRect = handle;
            slider.targetGraphic = handleImage;
            slider.direction = UnityEngine.UI.Slider.Direction.LeftToRight;
            var colors = Colors();
            colors.normalColor = Color.white;
            colors.selectedColor = Color.white;
            colors.highlightedColor = new Color(0.85f, 0.92f, 1f);
            slider.colors = colors;
            return slider;
        }
    }
}
