using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MazeCollector
{
    /// <summary>Small helpers for building the interface in code: soft sprites, fonts, text, buttons and sliders.</summary>
    public static class UiKit
    {
        public static readonly Color Ink = new Color(0.96f, 0.95f, 1f, 1f);
        public static readonly Color Gold = new Color(1f, 0.80f, 0.46f, 1f);
        public static readonly Color Mint = new Color(0.46f, 1f, 0.88f, 1f);
        public static readonly Color Lavender = new Color(0.72f, 0.68f, 1f, 1f);
        public static readonly Color Night = new Color(0.04f, 0.035f, 0.11f, 1f);

        static Font _light, _regular;
        static Sprite _rounded, _circle, _softCircle, _gradient;

        public static Font LightFont
        {
            get
            {
                if (_light == null) _light = Load(new[] { "Avenir Next Ultra Light", "Helvetica Neue Light", "Avenir Next", "Helvetica Neue" });
                return _light;
            }
        }

        public static Font RegularFont
        {
            get
            {
                if (_regular == null) _regular = Load(new[] { "Avenir Next", "Helvetica Neue", "Arial" });
                return _regular;
            }
        }

        static Font Load(string[] names)
        {
            Font f = null;
            try { f = Font.CreateDynamicFontFromOSFont(names, 36); }
            catch { /* fall through to the built-in font */ }
            if (f == null) f = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            return f;
        }

        // ---- Sprites ------------------------------------------------------------------------------------------

        static Sprite MakeSprite(int size, System.Func<float, float, float> alphaAt, Vector4 border)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave
            };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float a = Mathf.Clamp01(alphaAt(x + 0.5f, y + 0.5f));
                px[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            var s = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
            s.hideFlags = HideFlags.HideAndDontSave;
            return s;
        }

        /// <summary>A pill-shaped, nine-sliceable rounded rectangle.</summary>
        public static Sprite Rounded
        {
            get
            {
                if (_rounded == null)
                {
                    const int size = 64;
                    const float r = 30f;
                    _rounded = MakeSprite(size, (x, y) =>
                    {
                        float cx = Mathf.Clamp(x, r, size - r), cy = Mathf.Clamp(y, r, size - r);
                        float d = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
                        return r - d + 0.5f;
                    }, new Vector4(r, r, r, r));
                }
                return _rounded;
            }
        }

        public static Sprite Circle
        {
            get
            {
                if (_circle == null)
                {
                    const int size = 64;
                    _circle = MakeSprite(size, (x, y) =>
                    {
                        float d = Mathf.Sqrt((x - size / 2f) * (x - size / 2f) + (y - size / 2f) * (y - size / 2f));
                        return size / 2f - d + 0.5f;
                    }, Vector4.zero);
                }
                return _circle;
            }
        }

        /// <summary>A radial falloff, for glows.</summary>
        public static Sprite SoftCircle
        {
            get
            {
                if (_softCircle == null)
                {
                    const int size = 128;
                    _softCircle = MakeSprite(size, (x, y) =>
                    {
                        float d = Mathf.Sqrt((x - size / 2f) * (x - size / 2f) + (y - size / 2f) * (y - size / 2f)) / (size / 2f);
                        return Mathf.Pow(Mathf.Clamp01(1f - d), 2.2f);
                    }, Vector4.zero);
                }
                return _softCircle;
            }
        }

        /// <summary>Opaque at the bottom, clear at the top.</summary>
        public static Sprite Gradient
        {
            get
            {
                if (_gradient == null)
                {
                    const int size = 64;
                    _gradient = MakeSprite(size, (x, y) =>
                    {
                        float t = y / size;
                        return (1f - t) * (1f - t);
                    }, Vector4.zero);
                }
                return _gradient;
            }
        }

        // ---- Layout helpers -------------------------------------------------------------------------------------

        public static RectTransform Node(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        public static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        public static void Place(RectTransform rt, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
        {
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.anchoredPosition = position;
            rt.sizeDelta = size;
        }

        public static Image Picture(Transform parent, string name, Sprite sprite, Color color, bool sliced = false)
        {
            var rt = Node(name, parent);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.type = sliced ? Image.Type.Sliced : Image.Type.Simple;
            img.raycastTarget = false;
            return img;
        }

        public static Text Label(Transform parent, string name, string content, int size, Color color, TextAnchor align, bool light = true)
        {
            var rt = Node(name, parent);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = light ? LightFont : RegularFont;
            t.text = content;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            t.supportRichText = false;
            return t;
        }

        /// <summary>A soft dark drop shadow so light text stays readable over a bright 3D backdrop.</summary>
        public static void SoftShadow(Text text)
        {
            var s = text.gameObject.AddComponent<Shadow>();
            s.effectColor = new Color(0f, 0f, 0.05f, 0.55f);
            s.effectDistance = new Vector2(0f, -3f);
        }

        /// <summary>Wide, airy letter spacing for headings (the legacy Text component has no tracking setting).</summary>
        public static string Spaced(string s)
        {
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c == ' ') sb.Append("  ");
                else
                {
                    sb.Append(c);
                    if (i < s.Length - 1 && s[i + 1] != ' ') sb.Append(' ');
                }
            }
            return sb.ToString();
        }

        // ---- Controls -----------------------------------------------------------------------------------------

        public static Button SoftButton(Transform parent, string label, UnityEngine.Events.UnityAction onClick, bool primary = false, float width = 320f, float height = 62f)
        {
            var rt = Node(label + "Button", parent);
            rt.sizeDelta = new Vector2(width, height);
            var le = rt.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = width;
            le.preferredHeight = height;

            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = Rounded;
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = 1.4f;

            var btn = rt.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            var colors = btn.colors;
            if (primary)
            {
                colors.normalColor = new Color(1f, 0.82f, 0.50f, 0.95f);
                colors.highlightedColor = new Color(1f, 0.90f, 0.66f, 1f);
                colors.selectedColor = new Color(1f, 0.90f, 0.66f, 1f);
                colors.pressedColor = new Color(0.95f, 0.74f, 0.40f, 1f);
            }
            else
            {
                colors.normalColor = new Color(1f, 1f, 1f, 0.09f);
                colors.highlightedColor = new Color(1f, 1f, 1f, 0.22f);
                colors.selectedColor = new Color(1f, 1f, 1f, 0.22f);
                colors.pressedColor = new Color(1f, 1f, 1f, 0.32f);
            }
            colors.fadeDuration = 0.12f;
            btn.colors = colors;
            btn.onClick.AddListener(onClick);
            btn.onClick.AddListener(() => { if (AudioDirector.Instance != null) AudioDirector.Instance.PlayTick(); });

            var text = Label(rt, "Label", Spaced(label), primary ? 26 : 24, primary ? new Color(0.16f, 0.1f, 0.24f) : Ink, TextAnchor.MiddleCenter, false);
            Stretch(text.rectTransform);

            rt.gameObject.AddComponent<HoverScale>();
            return btn;
        }

        public static Slider SoftSlider(Transform parent, float min, float max, float value, UnityEngine.Events.UnityAction<float> onChanged, float width = 320f)
        {
            var root = Node("Slider", parent);
            root.sizeDelta = new Vector2(width, 28f);
            var le = root.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = width;
            le.preferredHeight = 28f;

            var bg = Picture(root, "Track", Rounded, new Color(1f, 1f, 1f, 0.18f), true);
            bg.rectTransform.anchorMin = new Vector2(0f, 0.5f);
            bg.rectTransform.anchorMax = new Vector2(1f, 0.5f);
            bg.rectTransform.sizeDelta = new Vector2(0f, 6f);

            var fillArea = Node("Fill Area", root);
            fillArea.anchorMin = new Vector2(0f, 0.5f);
            fillArea.anchorMax = new Vector2(1f, 0.5f);
            fillArea.sizeDelta = new Vector2(0f, 6f);
            var fill = Picture(fillArea, "Fill", Rounded, Gold, true);
            fill.rectTransform.anchorMin = Vector2.zero;
            fill.rectTransform.anchorMax = new Vector2(0f, 1f);
            fill.rectTransform.sizeDelta = Vector2.zero;

            var handleArea = Node("Handle Slide Area", root);
            Stretch(handleArea);
            handleArea.offsetMin = new Vector2(11f, 0f);
            handleArea.offsetMax = new Vector2(-11f, 0f);
            var handle = Picture(handleArea, "Handle", Circle, Ink);
            handle.raycastTarget = true;
            handle.rectTransform.anchorMin = new Vector2(0f, 0.5f);
            handle.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            handle.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            // Slider stretches the handle vertically, so the height here is relative to the 28 px row.
            handle.rectTransform.sizeDelta = new Vector2(22f, -6f);

            var slider = root.gameObject.AddComponent<Slider>();
            slider.fillRect = fill.rectTransform;
            slider.handleRect = handle.rectTransform;
            slider.targetGraphic = handle;
            slider.direction = Slider.Direction.LeftToRight;
            slider.minValue = min;
            slider.maxValue = max;
            slider.SetValueWithoutNotify(value);
            slider.onValueChanged.AddListener(onChanged);
            return slider;
        }
    }

    /// <summary>Gently grows a control while it is hovered or selected.</summary>
    public sealed class HoverScale : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler
    {
        float _target = 1f;

        public void OnPointerEnter(PointerEventData e) { _target = 1.04f; if (AudioDirector.Instance != null) AudioDirector.Instance.PlayTick(); }
        public void OnPointerExit(PointerEventData e) => _target = 1f;
        public void OnSelect(BaseEventData e) => _target = 1.04f;
        public void OnDeselect(BaseEventData e) => _target = 1f;

        void Update()
        {
            float s = Mathf.Lerp(transform.localScale.x, _target, 1f - Mathf.Exp(-14f * Time.unscaledDeltaTime));
            transform.localScale = new Vector3(s, s, 1f);
        }

        void OnDisable() => transform.localScale = Vector3.one;
    }
}
