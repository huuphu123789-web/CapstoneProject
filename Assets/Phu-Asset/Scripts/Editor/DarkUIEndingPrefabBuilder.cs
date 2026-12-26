#if UNITY_EDITOR
using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Tự động dựng Prefab bảng thông báo Good/Bad Ending sử dụng bộ sprite Dark UI
/// tại Assets/Phu-Asset/Resources/UI/DarkUI_EndingCard.prefab.
/// Chỉ tự tạo nếu file chưa tồn tại (không ghi đè chỉnh sửa tay của em).
/// Có thể dựng lại bất kỳ lúc nào qua menu: Tools -> CapStone -> Rebuild Dark UI Ending Prefab.
/// </summary>
[InitializeOnLoad]
public static class DarkUIEndingPrefabBuilder
{
    private const string PREFAB_DIR = "Assets/Phu-Asset/Resources/UI";
    private const string PREFAB_PATH = "Assets/Phu-Asset/Resources/UI/DarkUI_EndingCard.prefab";

    private const string DARK_UI_FREE = "Assets/Phu-Asset/ASSETSTORE/UI/Dark UI/Free/";
    private const string DARK_UI_ICONS = "Assets/Phu-Asset/ASSETSTORE/UI/Dark UI/New Icons/";

    static DarkUIEndingPrefabBuilder()
    {
        EditorApplication.delayCall += EnsurePrefabExists;
    }

    private static void EnsurePrefabExists()
    {
        if (Application.isPlaying || EditorApplication.isUpdating || EditorApplication.isCompiling)
            return;

        if (AssetDatabase.LoadAssetAtPath<GameObject>(PREFAB_PATH) != null)
            return;

        BuildPrefab();
    }

    [MenuItem("Tools/CapStone/Rebuild Dark UI Ending Prefab")]
    public static void RebuildFromMenu()
    {
        BuildPrefab();
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PREFAB_PATH);
        if (prefab != null)
        {
            Selection.activeObject = prefab;
            EditorGUIUtility.PingObject(prefab);
        }
    }

    private static void BuildPrefab()
    {
        if (!Directory.Exists(PREFAB_DIR))
        {
            Directory.CreateDirectory(PREFAB_DIR);
            AssetDatabase.Refresh();
        }

        // Load các sprite chính hãng từ bộ Dark UI trong ASSETSTORE
        Sprite panelFill = LoadSprite(DARK_UI_FREE + "128.png");
        Sprite panelBorder = LoadSprite(DARK_UI_FREE + "128 Light.png");
        Sprite circleBorder = LoadSprite(DARK_UI_FREE + "CIRCLE4PXLAR.png");
        Sprite dividerSprite = LoadSprite(DARK_UI_FREE + "Divider.png");

        Sprite goodIcon = LoadSprite(DARK_UI_ICONS + "White Shield 1.png");
        Sprite badIcon = LoadSprite(DARK_UI_ICONS + "White Skull.png");
        Sprite replayIcon = LoadSprite(DARK_UI_ICONS + "White Return.png");
        Sprite homeIcon = LoadSprite(DARK_UI_ICONS + "White Home.png");

        // Tạo Root Card (940 x 630)
        GameObject root = new GameObject("DarkUI_EndingCard", typeof(RectTransform), typeof(CanvasGroup), typeof(Image), typeof(EndingResultDarkUI));
        RectTransform rootRT = root.GetComponent<RectTransform>();
        rootRT.anchorMin = new Vector2(0.5f, 0.5f);
        rootRT.anchorMax = new Vector2(0.5f, 0.5f);
        rootRT.sizeDelta = new Vector2(940f, 630f);
        rootRT.anchoredPosition = Vector2.zero;

        EndingResultDarkUI ui = root.GetComponent<EndingResultDarkUI>();
        ui.canvasGroup = root.GetComponent<CanvasGroup>();
        ui.goodEndingIcon = goodIcon;
        ui.badEndingIcon = badIcon;

        // Nền chính Dark UI (bo tròn 9-slice)
        Image bgImg = root.GetComponent<Image>();
        bgImg.sprite = panelFill;
        bgImg.type = panelFill != null ? Image.Type.Sliced : Image.Type.Simple;
        bgImg.pixelsPerUnitMultiplier = 3.6f;
        bgImg.color = ui.goodCardBgColor;
        ui.cardBackground = bgImg;

        // Viền phát sáng Dark UI (bo tròn 9-slice khớp khít nền)
        GameObject borderGO = CreateFullStretchChild("CardBorder", root.transform);
        Image borderImg = borderGO.AddComponent<Image>();
        borderImg.sprite = panelBorder;
        borderImg.type = panelBorder != null ? Image.Type.Sliced : Image.Type.Simple;
        borderImg.pixelsPerUnitMultiplier = 3.6f;
        borderImg.color = new Color(0.30f, 0.88f, 0.56f, 0.72f);
        borderImg.raycastTarget = false;
        ui.cardBorder = borderImg;

        // Thanh nhấn màu ngang trên đỉnh card
        GameObject accentGO = new GameObject("TopAccentBar", typeof(RectTransform), typeof(Image));
        accentGO.transform.SetParent(root.transform, false);
        RectTransform accentRT = accentGO.GetComponent<RectTransform>();
        accentRT.anchorMin = new Vector2(0.28f, 1f);
        accentRT.anchorMax = new Vector2(0.72f, 1f);
        accentRT.pivot = new Vector2(0.5f, 1f);
        accentRT.anchoredPosition = new Vector2(0f, -10f);
        accentRT.sizeDelta = new Vector2(0f, 4f);
        Image accentImg = accentGO.GetComponent<Image>();
        accentImg.sprite = dividerSprite;
        accentImg.color = ui.goodAccentColor;
        accentImg.raycastTarget = false;
        ui.topAccentBar = accentImg;

        // Container nội dung dọc
        GameObject contentGO = CreateFullStretchChild("Content", root.transform);
        VerticalLayoutGroup vlg = contentGO.AddComponent<VerticalLayoutGroup>();
        vlg.padding = new RectOffset(52, 52, 34, 34);
        vlg.spacing = 14f;
        vlg.childAlignment = TextAnchor.UpperCenter;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        // --- HEADER ROW: Icon tròn Dark UI + Badge + Title ---
        GameObject iconWrapper = new GameObject("StatusIconBadge", typeof(RectTransform), typeof(LayoutElement));
        iconWrapper.transform.SetParent(contentGO.transform, false);
        iconWrapper.GetComponent<LayoutElement>().preferredHeight = 76f;

        GameObject circleGO = new GameObject("IconCircle", typeof(RectTransform), typeof(Image));
        circleGO.transform.SetParent(iconWrapper.transform, false);
        RectTransform circleRT = circleGO.GetComponent<RectTransform>();
        circleRT.anchorMin = new Vector2(0.5f, 0.5f);
        circleRT.anchorMax = new Vector2(0.5f, 0.5f);
        circleRT.sizeDelta = new Vector2(72f, 72f);
        Image circleImg = circleGO.GetComponent<Image>();
        circleImg.sprite = circleBorder;
        circleImg.preserveAspect = true;
        circleImg.color = ui.goodAccentColor;
        circleImg.raycastTarget = false;
        ui.iconCircleBorder = circleImg;

        GameObject iconGO = new GameObject("Icon", typeof(RectTransform), typeof(Image));
        iconGO.transform.SetParent(circleGO.transform, false);
        RectTransform iconRT = iconGO.GetComponent<RectTransform>();
        iconRT.anchorMin = new Vector2(0.5f, 0.5f);
        iconRT.anchorMax = new Vector2(0.5f, 0.5f);
        iconRT.sizeDelta = new Vector2(38f, 38f);
        Image iconImg = iconGO.GetComponent<Image>();
        iconImg.sprite = goodIcon;
        iconImg.preserveAspect = true;
        iconImg.color = ui.goodAccentColor;
        iconImg.raycastTarget = false;
        ui.statusIcon = iconImg;

        ui.badgeText = CreateTMP(contentGO.transform, "BadgeText", "MISSION ACCOMPLISHED  •  POST SECURED", 15f, FontStyles.Bold, new Color(0.30f, 0.88f, 0.56f, 0.9f), 22f, TextAlignmentOptions.Center);
        ui.badgeText.characterSpacing = 3.5f;

        ui.titleText = CreateTMP(contentGO.transform, "TitleText", "GOOD ENDING — THE FOG CLEARS", 38f, FontStyles.Bold, ui.goodAccentColor, 48f, TextAlignmentOptions.Center);

        ui.topDivider = CreateDivider(contentGO.transform, "TopDivider", dividerSprite, new Color(0.30f, 0.88f, 0.56f, 0.28f));

        // --- LỜI KỂ KẾT CỤC ---
        ui.storyText = CreateTMP(
            contentGO.transform,
            "StoryText",
            "After three grueling nights, the fog finally lifts. Command's rescue team arrives safely, evacuating you and the survivors you protected.",
            19.5f,
            FontStyles.Normal,
            new Color(0.89f, 0.92f, 0.95f, 0.95f),
            76f,
            TextAlignmentOptions.Center
        );

        // --- TIÊU ĐỀ THỐNG KÊ ---
        ui.summaryHeaderText = CreateTMP(contentGO.transform, "SummaryHeader", "3-NIGHT SHIFT SUMMARY", 14f, FontStyles.Bold, new Color(0.62f, 0.68f, 0.76f, 0.95f), 20f, TextAlignmentOptions.Center);
        ui.summaryHeaderText.characterSpacing = 4f;

        // --- LƯỚI 2x2 Ô THỐNG KÊ DARK UI ---
        GameObject gridGO = new GameObject("StatsGrid", typeof(RectTransform), typeof(LayoutElement), typeof(GridLayoutGroup));
        gridGO.transform.SetParent(contentGO.transform, false);
        gridGO.GetComponent<LayoutElement>().preferredHeight = 162f;
        GridLayoutGroup grid = gridGO.GetComponent<GridLayoutGroup>();
        grid.cellSize = new Vector2(410f, 74f);
        grid.spacing = new Vector2(16f, 12f);
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = 2;
        grid.childAlignment = TextAnchor.MiddleCenter;

        ui.statBoxBackgrounds = new Image[4];
        ui.statBoxBorders = new Image[4];

        CreateStatBox(gridGO.transform, "Stat_Saved", panelFill, panelBorder, ui.statBoxFillColor, "HUMANS SAVED", "14 / ≥ 12", out ui.statBoxBackgrounds[0], out ui.statBoxBorders[0], out ui.statSavedLabel, out ui.statSavedValue);
        CreateStatBox(gridGO.transform, "Stat_Blocked", panelFill, panelBorder, ui.statBoxFillColor, "ANOMALIES STOPPED", "11", out ui.statBoxBackgrounds[1], out ui.statBoxBorders[1], out ui.statBlockedLabel, out ui.statBlockedValue);
        CreateStatBox(gridGO.transform, "Stat_Breaches", panelFill, panelBorder, ui.statBoxFillColor, "MUTANT BREACHES", "0 / ≤ 2", out ui.statBoxBackgrounds[2], out ui.statBoxBorders[2], out ui.statBreachesLabel, out ui.statBreachesValue);
        CreateStatBox(gridGO.transform, "Stat_Executed", panelFill, panelBorder, ui.statBoxFillColor, "HUMANS EXECUTED", "0", out ui.statBoxBackgrounds[3], out ui.statBoxBorders[3], out ui.statExecutedLabel, out ui.statExecutedValue);

        ui.bottomDivider = CreateDivider(contentGO.transform, "BottomDivider", dividerSprite, new Color(0.30f, 0.88f, 0.56f, 0.24f));

        // --- HÀNG NÚT HÀNH ĐỘNG DARK UI ---
        GameObject btnRow = new GameObject("ButtonsRow", typeof(RectTransform), typeof(LayoutElement), typeof(HorizontalLayoutGroup));
        btnRow.transform.SetParent(contentGO.transform, false);
        btnRow.GetComponent<LayoutElement>().preferredHeight = 60f;
        HorizontalLayoutGroup hlg = btnRow.GetComponent<HorizontalLayoutGroup>();
        hlg.spacing = 24f;
        hlg.childAlignment = TextAnchor.MiddleCenter;
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = false;
        hlg.childForceExpandHeight = false;

        CreateDarkUIButton(
            btnRow.transform, "Btn_PlayAgain", "PLAY AGAIN", replayIcon,
            panelFill, panelBorder, ui.goodButtonFillColor, ui.goodAccentColor,
            265f, 56f,
            out ui.playAgainButton, out ui.playAgainBg, out ui.playAgainBorder, out ui.playAgainLabel
        );

        CreateDarkUIButton(
            btnRow.transform, "Btn_MainMenu", "MAIN MENU", homeIcon,
            panelFill, panelBorder, ui.secondaryButtonFillColor, ui.secondaryButtonBorderColor,
            265f, 56f,
            out ui.mainMenuButton, out ui.mainMenuBg, out ui.mainMenuBorder, out ui.mainMenuLabel
        );

        PrefabUtility.SaveAsPrefabAsset(root, PREFAB_PATH);
        Object.DestroyImmediate(root);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log($"[DarkUIEndingPrefabBuilder] ✅ Đã tạo Prefab Dark UI Ending tại: {PREFAB_PATH}");
    }

    private static Sprite LoadSprite(string assetPath)
    {
        return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
    }

    private static GameObject CreateFullStretchChild(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        return go;
    }

    private static TextMeshProUGUI CreateTMP(Transform parent, string name, string text, float fontSize, FontStyles style, Color color, float prefHeight, TextAlignmentOptions align)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(LayoutElement), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        go.GetComponent<LayoutElement>().preferredHeight = prefHeight;
        TextMeshProUGUI tmp = go.GetComponent<TextMeshProUGUI>();
        tmp.text = text;
        tmp.fontSize = fontSize;
        tmp.fontStyle = style;
        tmp.color = color;
        tmp.alignment = align;
        tmp.textWrappingMode = TMPro.TextWrappingModes.Normal;
        tmp.raycastTarget = false;
        return tmp;
    }

    private static Image CreateDivider(Transform parent, string name, Sprite sprite, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(LayoutElement), typeof(Image));
        go.transform.SetParent(parent, false);
        go.GetComponent<LayoutElement>().preferredHeight = 2f;
        Image img = go.GetComponent<Image>();
        img.sprite = sprite;
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    private static void CreateStatBox(
        Transform parent,
        string name,
        Sprite fillSprite,
        Sprite borderSprite,
        Color fillColor,
        string defaultLabel,
        string defaultVal,
        out Image bgImg,
        out Image borderImg,
        out TextMeshProUGUI labelTMP,
        out TextMeshProUGUI valueTMP)
    {
        GameObject box = new GameObject(name, typeof(RectTransform), typeof(Image));
        box.transform.SetParent(parent, false);
        bgImg = box.GetComponent<Image>();
        bgImg.sprite = fillSprite;
        bgImg.type = fillSprite != null ? Image.Type.Sliced : Image.Type.Simple;
        bgImg.pixelsPerUnitMultiplier = 6.5f;
        bgImg.color = fillColor;
        bgImg.raycastTarget = false;

        GameObject borderGO = CreateFullStretchChild("Border", box.transform);
        borderImg = borderGO.AddComponent<Image>();
        borderImg.sprite = borderSprite;
        borderImg.type = borderSprite != null ? Image.Type.Sliced : Image.Type.Simple;
        borderImg.pixelsPerUnitMultiplier = 6.5f;
        borderImg.color = new Color(0.30f, 0.88f, 0.56f, 0.25f);
        borderImg.raycastTarget = false;

        GameObject inner = CreateFullStretchChild("Inner", box.transform);
        VerticalLayoutGroup v = inner.AddComponent<VerticalLayoutGroup>();
        v.padding = new RectOffset(20, 20, 8, 8);
        v.spacing = 2f;
        v.childAlignment = TextAnchor.MiddleLeft;
        v.childControlWidth = true;
        v.childControlHeight = true;
        v.childForceExpandWidth = true;
        v.childForceExpandHeight = false;

        labelTMP = CreateTMP(inner.transform, "Label", defaultLabel, 13f, FontStyles.Bold, new Color(0.62f, 0.68f, 0.76f, 0.95f), 20f, TextAlignmentOptions.Left);
        labelTMP.characterSpacing = 1.8f;

        valueTMP = CreateTMP(inner.transform, "Value", defaultVal, 26f, FontStyles.Bold, Color.white, 34f, TextAlignmentOptions.Left);
    }

    private static void CreateDarkUIButton(
        Transform parent,
        string name,
        string label,
        Sprite iconSprite,
        Sprite fillSprite,
        Sprite borderSprite,
        Color fillColor,
        Color borderColor,
        float w,
        float h,
        out Button button,
        out Image bgImg,
        out Image borderImg,
        out TextMeshProUGUI labelTMP)
    {
        GameObject btnGO = new GameObject(name, typeof(RectTransform), typeof(LayoutElement), typeof(Image), typeof(Button));
        btnGO.transform.SetParent(parent, false);
        LayoutElement le = btnGO.GetComponent<LayoutElement>();
        le.preferredWidth = w;
        le.preferredHeight = h;

        bgImg = btnGO.GetComponent<Image>();
        bgImg.sprite = fillSprite;
        bgImg.type = fillSprite != null ? Image.Type.Sliced : Image.Type.Simple;
        bgImg.pixelsPerUnitMultiplier = 7.0f;
        bgImg.color = fillColor;

        button = btnGO.GetComponent<Button>();
        ColorBlock cb = button.colors;
        cb.normalColor = Color.white;
        cb.highlightedColor = new Color(1.18f, 1.18f, 1.18f, 1f);
        cb.pressedColor = new Color(0.82f, 0.82f, 0.82f, 1f);
        cb.selectedColor = Color.white;
        button.colors = cb;

        GameObject borderGO = CreateFullStretchChild("Border", btnGO.transform);
        borderImg = borderGO.AddComponent<Image>();
        borderImg.sprite = borderSprite;
        borderImg.type = borderSprite != null ? Image.Type.Sliced : Image.Type.Simple;
        borderImg.pixelsPerUnitMultiplier = 7.0f;
        borderImg.color = borderColor;
        borderImg.raycastTarget = false;

        GameObject content = CreateFullStretchChild("Content", btnGO.transform);
        HorizontalLayoutGroup hlg = content.AddComponent<HorizontalLayoutGroup>();
        hlg.padding = new RectOffset(22, 22, 6, 6);
        hlg.spacing = 12f;
        hlg.childAlignment = TextAnchor.MiddleCenter;
        hlg.childControlWidth = false;
        hlg.childControlHeight = false;
        hlg.childForceExpandWidth = false;
        hlg.childForceExpandHeight = false;

        if (iconSprite != null)
        {
            GameObject iconGO = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            iconGO.transform.SetParent(content.transform, false);
            iconGO.GetComponent<RectTransform>().sizeDelta = new Vector2(22f, 22f);
            Image ic = iconGO.GetComponent<Image>();
            ic.sprite = iconSprite;
            ic.preserveAspect = true;
            ic.color = Color.white;
            ic.raycastTarget = false;
        }

        GameObject txtGO = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
        txtGO.transform.SetParent(content.transform, false);
        txtGO.GetComponent<RectTransform>().sizeDelta = new Vector2(175f, 36f);
        labelTMP = txtGO.GetComponent<TextMeshProUGUI>();
        labelTMP.text = label;
        labelTMP.fontSize = 20f;
        labelTMP.fontStyle = FontStyles.Bold;
        labelTMP.characterSpacing = 1.5f;
        labelTMP.alignment = TextAlignmentOptions.Center;
        labelTMP.color = Color.white;
        labelTMP.raycastTarget = false;
    }
}
#endif
