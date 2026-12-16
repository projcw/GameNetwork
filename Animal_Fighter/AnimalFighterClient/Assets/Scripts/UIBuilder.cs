using UnityEngine;
using UnityEngine.UI;

namespace BattleArena
{
    /// <summary>
    /// 코드로 UI를 만들어주는 유틸리티
    /// Canvas, Text 등을 런타임에 생성합니다.
    /// </summary>
    public static class UIBuilder
    {
        private static Font _defaultFont;

        public static Font DefaultFont
        {
            get
            {
                if (_defaultFont == null)
                {
                    // Unity 6 내장 폰트
                    _defaultFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

                    // 구버전 대응
                    if (_defaultFont == null)
                        _defaultFont = Resources.GetBuiltinResource<Font>("Arial.ttf");

                    // 그래도 없으면 OS 폰트
                    if (_defaultFont == null)
                        _defaultFont = Font.CreateDynamicFontFromOSFont("Arial", 16);
                }
                return _defaultFont;
            }
        }

        /// <summary>화면 전체를 덮는 Canvas 생성</summary>
        public static Canvas CreateCanvas(string name)
        {
            GameObject go = new GameObject(name);

            Canvas canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;

            // 1920x1080 기준. 가로세로 반반 맞춰서 해상도 바뀌어도 비율 유지
            CanvasScaler scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode         = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.screenMatchMode     = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight  = 0.5f;

            go.AddComponent<GraphicRaycaster>();

            return canvas;
        }

        /// <summary>텍스트 생성</summary>
        public static Text CreateText(
            Transform parent, string name, string content,
            int fontSize, Color color,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot,
            Vector2 anchoredPos, Vector2 sizeDelta,
            TextAnchor alignment = TextAnchor.MiddleLeft,
            FontStyle style = FontStyle.Normal)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);

            RectTransform rt = go.AddComponent<RectTransform>();
            rt.anchorMin        = anchorMin;
            rt.anchorMax        = anchorMax;
            rt.pivot            = pivot;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta        = sizeDelta;

            Text text = go.AddComponent<Text>();
            text.text      = content;
            text.font      = DefaultFont;
            text.fontSize  = fontSize;
            text.color     = color;
            text.alignment = alignment;
            text.fontStyle = style;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow   = VerticalWrapMode.Overflow;
            text.raycastTarget = false;

            return text;
        }

        /// <summary>배경 패널 생성</summary>
        public static Image CreatePanel(
            Transform parent, string name, Color color,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot,
            Vector2 anchoredPos, Vector2 sizeDelta)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);

            RectTransform rt = go.AddComponent<RectTransform>();
            rt.anchorMin        = anchorMin;
            rt.anchorMax        = anchorMax;
            rt.pivot            = pivot;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta        = sizeDelta;

            Image img = go.AddComponent<Image>();
            img.color = color;

            return img;
        }

        // ── 기말 디자인용 추가 ─────────────────────────

        /// <summary>그림 이미지 (sliced=true 면 9-slice 패널)</summary>
        public static Image CreateImage(
            Transform parent, string name, Sprite sprite, Color color,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot,
            Vector2 anchoredPos, Vector2 sizeDelta, bool sliced = false)
        {
            Image img = CreatePanel(parent, name, color, anchorMin, anchorMax, pivot, anchoredPos, sizeDelta);
            img.sprite = sprite;
            if (sliced)
            {
                img.type = Image.Type.Sliced;
                img.pixelsPerUnitMultiplier = 1f;
            }
            else
            {
                img.preserveAspect = true;
            }
            img.raycastTarget = false;
            return img;
        }

        /// <summary>글자 테두리 (가독성)</summary>
        public static void AddOutline(Text text, Color color, float size = 2f)
        {
            Outline o = text.gameObject.AddComponent<Outline>();
            o.effectColor = color;
            o.effectDistance = new Vector2(size, -size);
        }

        /// <summary>버튼 (그림 패널 + 글자)</summary>
        public static Button CreateButton(
            Transform parent, string name, string label, string spriteName,
            Vector2 anchor, Vector2 pos, Vector2 size, int fontSize,
            UnityEngine.Events.UnityAction action)
        {
            Image img = CreateImage(parent, name, SpriteFactory.LoadUI(spriteName), Color.white,
                anchor, anchor, new Vector2(0.5f, 0.5f), pos, size, true);
            img.raycastTarget = true;

            Text t = CreateText(img.transform, "Label", label, fontSize, new Color(0.18f, 0.10f, 0.08f),
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(0, 2), Vector2.zero,
                TextAnchor.MiddleCenter, FontStyle.Bold);

            Button b = img.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            ColorBlock cb = b.colors;
            cb.highlightedColor = new Color(1f, 0.95f, 0.85f);
            cb.pressedColor = new Color(0.8f, 0.75f, 0.7f);
            cb.disabledColor = new Color(0.6f, 0.6f, 0.6f, 0.8f);
            b.colors = cb;
            if (action != null) b.onClick.AddListener(action);
            return b;
        }
    }
}
