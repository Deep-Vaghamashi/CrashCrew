using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

// Runtime uGUI builder. No external assets or manually wired button events.
public static class Day12UI
{
    public static readonly Color Accent = new Color32(255, 193, 64, 255);
    public static readonly Color Blue = new Color32(43, 115, 183, 255);
    public static readonly Color Secondary = new Color32(46, 57, 73, 255);
    public static readonly Color Muted = new Color32(177, 190, 205, 255);
    private static readonly Color Background = new Color32(14, 19, 27, 255);
    private static readonly Color PanelColor = new Color32(25, 33, 45, 255);

    public static void EnsureEventSystem()
    {
        if (Object.FindFirstObjectByType<EventSystem>() == null)
            new GameObject("Day12EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
    }

    public static GameObject CanvasRoot(string name)
    {
        var root = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 20;
        var scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1000, 700);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        var background = new GameObject("Background", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        background.transform.SetParent(root.transform, false);
        Stretch(background.GetComponent<RectTransform>(), 0);
        background.GetComponent<Image>().color = Background;
        return root;
    }

    public static RectTransform Panel(Transform parent, float width, float height)
    {
        var go = new GameObject("Panel", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        RectTransform r = Place(go, parent, 0, 0, width, height);
        go.GetComponent<Image>().color = PanelColor;
        return r;
    }

    public static TMP_Text Label(Transform parent, string text, float size, float x, float y, float width, float height, Color color)
    {
        var go = new GameObject("Label", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        Place(go, parent, x, y, width, height);
        var label = go.GetComponent<TextMeshProUGUI>();
        if (TMP_Settings.defaultFontAsset != null) label.font = TMP_Settings.defaultFontAsset;
        label.text = text; label.fontSize = size; label.color = color;
        label.alignment = TextAlignmentOptions.Center;
        label.raycastTarget = false; label.richText = false;
        label.enableAutoSizing = true; label.fontSizeMin = Mathf.Min(12, size); label.fontSizeMax = size;
        return label;
    }

    public static Button Button(Transform parent, string text, float x, float y, float width, float height, Color color, UnityAction click)
    { return Button(parent, text, x, y, width, height, color, click, out _); }

    public static Button Button(Transform parent, string text, float x, float y, float width, float height, Color color, UnityAction click, out TMP_Text label)
    {
        var go = new GameObject(text, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
        Place(go, parent, x, y, width, height);
        var image = go.GetComponent<Image>(); image.color = color;
        var button = go.GetComponent<Button>(); button.targetGraphic = image;
        var colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(0.92f, 0.94f, 1f);
        colors.pressedColor = new Color(0.68f, 0.72f, 0.78f);
        colors.disabledColor = new Color(0.4f, 0.4f, 0.4f, 0.65f);
        button.colors = colors;
        button.onClick.AddListener(click);
        label = Label(go.transform, text, 21, 0, 0, width - 16, height - 6, color == Accent ? Background : Color.white);
        return button;
    }

    public static TMP_InputField Input(Transform parent, string initial, string placeholder, int limit, float x, float y, float width, float height)
    {
        var go = new GameObject("InputField", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(TMP_InputField));
        Place(go, parent, x, y, width, height);
        var image = go.GetComponent<Image>(); image.color = Background;
        var viewport = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D));
        viewport.transform.SetParent(go.transform, false);
        RectTransform vr = viewport.GetComponent<RectTransform>(); Stretch(vr, 12);
        TMP_Text hint = Label(viewport.transform, placeholder, 23, 0, 0, width - 24, height - 10, Muted);
        TMP_Text text = Label(viewport.transform, "", 23, 0, 0, width - 24, height - 10, Color.white);
        Stretch(hint.rectTransform, 0); Stretch(text.rectTransform, 0);
        hint.alignment = text.alignment = TextAlignmentOptions.MidlineLeft;
        hint.enableAutoSizing = text.enableAutoSizing = false;
        var field = go.GetComponent<TMP_InputField>();
        field.targetGraphic = image; field.textViewport = vr;
        field.textComponent = text as TextMeshProUGUI; field.placeholder = hint;
        field.lineType = TMP_InputField.LineType.SingleLine;
        field.characterLimit = limit; field.text = initial;
        return field;
    }

    private static RectTransform Place(GameObject go, Transform parent, float x, float y, float width, float height)
    {
        go.transform.SetParent(parent, false);
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = new Vector2(x, y); rect.sizeDelta = new Vector2(width, height);
        return rect;
    }
    private static void Stretch(RectTransform rect, float padding)
    {
        rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(padding, padding); rect.offsetMax = new Vector2(-padding, -padding);
    }
}
