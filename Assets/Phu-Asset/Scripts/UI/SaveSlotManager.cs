using System;
using System.IO;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[Serializable]
public class SaveSlotData
{
    public int slotIndex;
    public string sceneName;
    public string displayTitle;
    public string savedAt;
    public int npcIndex;
}

/// <summary>
/// Quản lý 3 ô Save File (JSON trong Application.persistentDataPath/Saves/)
/// và giao diện chọn Save File khi người chơi bấm Continue ở Main Menu.
/// </summary>
public static class SaveSlotManager
{
    public const int MAX_SLOTS = 3;
    public static int ActiveSlotIndex = 1;

    private static string SaveFolderPath => Path.Combine(Application.persistentDataPath, "Saves");

    private static string GetSlotFilePath(int slotIndex)
    {
        return Path.Combine(SaveFolderPath, $"save_slot_{slotIndex}.json");
    }

    public static bool HasSave(int slotIndex)
    {
        return File.Exists(GetSlotFilePath(slotIndex));
    }

    public static SaveSlotData LoadSlotData(int slotIndex)
    {
        string path = GetSlotFilePath(slotIndex);
        if (!File.Exists(path)) return null;

        try
        {
            string json = File.ReadAllText(path);
            return JsonUtility.FromJson<SaveSlotData>(json);
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[SaveSlotManager] Không đọc được save slot {slotIndex}: {ex.Message}");
            return null;
        }
    }

    public static void SaveSlot(int slotIndex, string sceneName, string displayTitle = "", int npcIndex = 0)
    {
        slotIndex = Mathf.Clamp(slotIndex, 1, MAX_SLOTS);
        ActiveSlotIndex = slotIndex;

        if (!Directory.Exists(SaveFolderPath))
        {
            Directory.CreateDirectory(SaveFolderPath);
        }

        SaveSlotData data = new SaveSlotData
        {
            slotIndex = slotIndex,
            sceneName = sceneName,
            displayTitle = string.IsNullOrEmpty(displayTitle) ? sceneName : displayTitle,
            savedAt = DateTime.Now.ToString("dd/MM/yyyy  HH:mm"),
            npcIndex = npcIndex
        };

        File.WriteAllText(GetSlotFilePath(slotIndex), JsonUtility.ToJson(data, true));
        Debug.Log($"[SaveSlotManager] Đã lưu Slot {slotIndex}: {data.displayTitle} ({data.sceneName})");
    }

    public static void SaveCurrentGame()
    {
        string currentScene = SceneManager.GetActiveScene().name;
        if (currentScene.ToLowerInvariant().Contains("menu")) return;

        int npcIdx = NPCInspectionManager.instance != null ? Mathf.Max(0, NPCInspectionManager.instance.currentNPCIndex) : 0;
        string title = LevelManager.Instance != null ? LevelManager.Instance.GetLevelDisplayTitle(currentScene) : currentScene;
        SaveSlot(ActiveSlotIndex, currentScene, title, npcIdx);
    }

    public static void DeleteSlot(int slotIndex)
    {
        string path = GetSlotFilePath(slotIndex);
        if (File.Exists(path))
        {
            File.Delete(path);
            Debug.Log($"[SaveSlotManager] Đã xóa Save Slot {slotIndex}.");
        }
    }

    public static bool HasAnySave()
    {
        for (int i = 1; i <= MAX_SLOTS; i++)
        {
            if (HasSave(i)) return true;
        }
        return false;
    }

    public static bool AreAllSlotsFull()
    {
        for (int i = 1; i <= MAX_SLOTS; i++)
        {
            if (!HasSave(i)) return false;
        }
        return true;
    }

    public static int PickSlotForNewGame()
    {
        for (int i = 1; i <= MAX_SLOTS; i++)
        {
            if (!HasSave(i)) return i;
        }
        return 1;
    }
}

/// <summary>
/// Giao diện chọn File Save (3 Slots) hiện lên khi bấm Continue ở Main Menu.
/// Tự dựng UI sạch đẹp đồng bộ phong cách SettingPanel, có nút Load, Delete và Back.
/// </summary>
public class SaveSlotSelectionUI : MonoBehaviour
{
    public static SaveSlotSelectionUI Instance { get; private set; }

    private GameObject panelRoot;
    private Transform slotsContainer;
    private TextMeshProUGUI panelTitleText;
    private TextMeshProUGUI backButtonText;
    private TextMeshProUGUI confirmCancelButtonText;
    private TextMeshProUGUI confirmDeleteButtonText;
    private GameObject confirmOverlay;
    private TextMeshProUGUI confirmMessageText;
    private int pendingDeleteSlot = -1;
    private bool isOverwriteNewGameMode = false;
    private string pendingNewGameScene = "";
    private TMP_FontAsset uiFont;
    private Action onClosedCallback;

    private readonly Color panelBgColor = new Color(0.03f, 0.04f, 0.06f, 0.94f);
    private readonly Color cardColor = new Color(0.08f, 0.09f, 0.12f, 0.92f);
    private readonly Color btnLoadColor = new Color(0.14f, 0.42f, 0.24f, 0.96f);
    private readonly Color btnLoadHover = new Color(0.20f, 0.56f, 0.32f, 1f);
    private readonly Color btnDeleteColor = new Color(0.55f, 0.16f, 0.16f, 0.95f);
    private readonly Color btnDeleteHover = new Color(0.72f, 0.22f, 0.22f, 1f);
    private readonly Color btnNeutralColor = new Color(0.16f, 0.17f, 0.20f, 0.95f);
    private readonly Color btnNeutralHover = new Color(0.26f, 0.28f, 0.33f, 1f);

    public bool IsOpen => panelRoot != null && panelRoot.activeSelf;

    public static SaveSlotSelectionUI GetOrCreate()
    {
        if (Instance != null) return Instance;
        Instance = FindAnyObjectByType<SaveSlotSelectionUI>(FindObjectsInactive.Include);
        if (Instance != null) return Instance;

        GameObject go = new GameObject("SaveSlotSelectionUI");
        Instance = go.AddComponent<SaveSlotSelectionUI>();
        return Instance;
    }

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        EnsureBuilt();
    }

    void Update()
    {
        if (!IsOpen) return;
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            if (confirmOverlay != null && confirmOverlay.activeSelf)
            {
                HideDeleteConfirm();
            }
            else
            {
                Close();
            }
        }
    }

    public void Open(Action onClosed = null)
    {
        isOverwriteNewGameMode = false;
        pendingNewGameScene = "";
        onClosedCallback = onClosed;
        EnsureBuilt();
        HideDeleteConfirm();
        RefreshSlots();
        if (panelRoot != null) panelRoot.SetActive(true);
    }

    /// <summary>
    /// Mở bảng chọn ô lưu khi cả 3 ô đã đầy và người chơi bấm Start Game -> hỏi chọn 1 ô để xóa & chơi mới.
    /// </summary>
    public void OpenForOverwriteNewGame(string firstLevelOverride = "", Action onClosed = null)
    {
        isOverwriteNewGameMode = true;
        pendingNewGameScene = firstLevelOverride ?? "";
        onClosedCallback = onClosed;
        EnsureBuilt();
        HideDeleteConfirm();
        RefreshSlots();
        if (panelRoot != null) panelRoot.SetActive(true);
    }

    public void Close()
    {
        isOverwriteNewGameMode = false;
        pendingNewGameScene = "";
        HideDeleteConfirm();
        if (panelRoot != null) panelRoot.SetActive(false);
        onClosedCallback?.Invoke();
        onClosedCallback = null;
    }

    private void EnsureBuilt()
    {
        if (panelRoot != null) return;

        PauseMenuController.EnsureEventSystem();

        Canvas targetCanvas = FindAnyObjectByType<Canvas>();
        if (targetCanvas == null)
        {
            GameObject cGO = new GameObject("SaveSlotCanvas");
            targetCanvas = cGO.AddComponent<Canvas>();
            targetCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            targetCanvas.sortingOrder = 120;
            CanvasScaler cs = cGO.AddComponent<CanvasScaler>();
            cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            cs.referenceResolution = new Vector2(1920f, 1080f);
            cGO.AddComponent<GraphicRaycaster>();
        }

        uiFont = TMP_Settings.defaultFontAsset;
        if (uiFont == null) uiFont = Resources.Load<TMP_FontAsset>("Fonts & Materials/Roboto-Bold SDF");

        panelRoot = new GameObject("SaveSlotPanel");
        panelRoot.transform.SetParent(targetCanvas.transform, false);
        RectTransform rootRT = panelRoot.AddComponent<RectTransform>();
        rootRT.anchorMin = Vector2.zero;
        rootRT.anchorMax = Vector2.one;
        rootRT.offsetMin = Vector2.zero;
        rootRT.offsetMax = Vector2.zero;
        Image rootImg = panelRoot.AddComponent<Image>();
        rootImg.color = panelBgColor;

        // Container chính giữa
        GameObject container = new GameObject("Content");
        container.transform.SetParent(panelRoot.transform, false);
        RectTransform cRT = container.AddComponent<RectTransform>();
        cRT.anchorMin = new Vector2(0.18f, 0.14f);
        cRT.anchorMax = new Vector2(0.82f, 0.86f);
        cRT.offsetMin = Vector2.zero;
        cRT.offsetMax = Vector2.zero;

        VerticalLayoutGroup vlg = container.AddComponent<VerticalLayoutGroup>();
        vlg.spacing = 20f;
        vlg.childAlignment = TextAnchor.UpperCenter;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        // Tiêu đề
        GameObject titleGO = new GameObject("Title");
        titleGO.transform.SetParent(container.transform, false);
        LayoutElement titleLE = titleGO.AddComponent<LayoutElement>();
        titleLE.preferredHeight = 60f;
        panelTitleText = titleGO.AddComponent<TextMeshProUGUI>();
        panelTitleText.text = "SELECT SAVE FILE";
        panelTitleText.fontSize = 42f;
        panelTitleText.fontStyle = FontStyles.Bold;
        panelTitleText.alignment = TextAlignmentOptions.Center;
        panelTitleText.color = Color.white;
        if (uiFont != null) panelTitleText.font = uiFont;

        // Khung chứa 3 slot
        GameObject slotsGO = new GameObject("SlotsList");
        slotsGO.transform.SetParent(container.transform, false);
        LayoutElement slotsLE = slotsGO.AddComponent<LayoutElement>();
        slotsLE.flexibleHeight = 1f;
        VerticalLayoutGroup slotsVLG = slotsGO.AddComponent<VerticalLayoutGroup>();
        slotsVLG.spacing = 16f;
        slotsVLG.childAlignment = TextAnchor.UpperCenter;
        slotsVLG.childControlWidth = true;
        slotsVLG.childControlHeight = true;
        slotsVLG.childForceExpandWidth = true;
        slotsVLG.childForceExpandHeight = false;
        slotsContainer = slotsGO.transform;

        // Nút Back ở dưới cùng (hình chữ nhật ngang 180x48)
        GameObject backRow = new GameObject("BackRow");
        backRow.transform.SetParent(container.transform, false);
        LayoutElement backRowLE = backRow.AddComponent<LayoutElement>();
        backRowLE.preferredHeight = 56f;
        HorizontalLayoutGroup backHLG = backRow.AddComponent<HorizontalLayoutGroup>();
        backHLG.childAlignment = TextAnchor.MiddleLeft;
        backHLG.childControlWidth = true;
        backHLG.childControlHeight = true;
        backHLG.childForceExpandWidth = false;
        backHLG.childForceExpandHeight = false;

        backButtonText = CreateButton(backRow.transform, "BACK", 190f, 48f, btnNeutralColor, btnNeutralHover, () =>
        {
            PlayClickSound();
            Close();
        });

        BuildDeleteConfirmPopup();
        panelRoot.SetActive(false);
    }

    private void BuildDeleteConfirmPopup()
    {
        confirmOverlay = new GameObject("DeleteConfirmOverlay");
        confirmOverlay.transform.SetParent(panelRoot.transform, false);
        RectTransform ovRT = confirmOverlay.AddComponent<RectTransform>();
        ovRT.anchorMin = Vector2.zero;
        ovRT.anchorMax = Vector2.one;
        ovRT.offsetMin = Vector2.zero;
        ovRT.offsetMax = Vector2.zero;
        Image ovBg = confirmOverlay.AddComponent<Image>();
        ovBg.color = new Color(0f, 0f, 0f, 0.72f);

        // Hộp thoại xác nhận ở chính giữa màn hình
        GameObject dialog = new GameObject("ConfirmBox");
        dialog.transform.SetParent(confirmOverlay.transform, false);
        RectTransform dlgRT = dialog.AddComponent<RectTransform>();
        dlgRT.anchorMin = new Vector2(0.5f, 0.5f);
        dlgRT.anchorMax = new Vector2(0.5f, 0.5f);
        dlgRT.sizeDelta = new Vector2(620f, 250f);
        Image dlgBg = dialog.AddComponent<Image>();
        dlgBg.color = new Color(0.08f, 0.09f, 0.12f, 0.98f);

        VerticalLayoutGroup vlg = dialog.AddComponent<VerticalLayoutGroup>();
        vlg.padding = new RectOffset(32, 32, 28, 26);
        vlg.spacing = 24f;
        vlg.childAlignment = TextAnchor.MiddleCenter;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        GameObject msgGO = new GameObject("Message");
        msgGO.transform.SetParent(dialog.transform, false);
        LayoutElement msgLE = msgGO.AddComponent<LayoutElement>();
        msgLE.preferredHeight = 95f;
        confirmMessageText = msgGO.AddComponent<TextMeshProUGUI>();
        confirmMessageText.fontSize = 26f;
        confirmMessageText.alignment = TextAlignmentOptions.Center;
        confirmMessageText.color = Color.white;
        confirmMessageText.textWrappingMode = TMPro.TextWrappingModes.Normal;
        if (uiFont != null) confirmMessageText.font = uiFont;

        GameObject btnsRow = new GameObject("ButtonsRow");
        btnsRow.transform.SetParent(dialog.transform, false);
        LayoutElement btnsLE = btnsRow.AddComponent<LayoutElement>();
        btnsLE.preferredHeight = 52f;
        HorizontalLayoutGroup hlg = btnsRow.AddComponent<HorizontalLayoutGroup>();
        hlg.spacing = 24f;
        hlg.childAlignment = TextAnchor.MiddleCenter;
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = false;
        hlg.childForceExpandHeight = false;

        confirmCancelButtonText = CreateButton(btnsRow.transform, "CANCEL", 170f, 48f, btnNeutralColor, btnNeutralHover, () =>
        {
            PlayClickSound();
            HideDeleteConfirm();
        });

        confirmDeleteButtonText = CreateButton(btnsRow.transform, "DELETE", 190f, 48f, btnDeleteColor, btnDeleteHover, () =>
        {
            PlayClickSound();
            int slotToDelete = pendingDeleteSlot;
            bool startNewAfterDelete = isOverwriteNewGameMode;
            string sceneForNewGame = pendingNewGameScene;

            if (slotToDelete > 0)
            {
                SaveSlotManager.DeleteSlot(slotToDelete);
            }
            HideDeleteConfirm();

            if (startNewAfterDelete && slotToDelete > 0)
            {
                // Đóng panel (không cần gọi onClosed mở lại MainMenu vì chuẩn bị load sang màn chơi mới!)
                isOverwriteNewGameMode = false;
                pendingNewGameScene = "";
                onClosedCallback = null;
                if (panelRoot != null) panelRoot.SetActive(false);
                LevelManager.Instance.StartNewGameInSlot(slotToDelete, sceneForNewGame);
                return;
            }

            RefreshSlots();
        });

        confirmOverlay.SetActive(false);
    }

    private void ShowDeleteConfirm(int slotIndex)
    {
        bool vi = LocalizationManager.Instance != null && LocalizationManager.Instance.IsVietnamese;
        pendingDeleteSlot = slotIndex;
        if (confirmMessageText != null)
        {
            if (isOverwriteNewGameMode)
            {
                confirmMessageText.text = vi
                    ? $"<b>XÓA Ô LƯU {slotIndex} ĐỂ CHƠI MỚI?</b>\n<size=20><color=#B0B5BE>File lưu cũ ở ô này sẽ bị xóa vĩnh viễn\nvà thay bằng màn chơi mới.</color></size>"
                    : $"<b>DELETE SAVE SLOT {slotIndex} & START NEW GAME?</b>\n<size=20><color=#B0B5BE>This existing save file will be permanently deleted\nand overwritten with a new game.</color></size>";
            }
            else
            {
                confirmMessageText.text = vi
                    ? $"<b>XÓA Ô LƯU {slotIndex}?</b>\n<size=20><color=#B0B5BE>Bạn có chắc chắn muốn xóa file lưu này không?\nHành động này không thể hoàn tác.</color></size>"
                    : $"<b>DELETE SAVE SLOT {slotIndex}?</b>\n<size=20><color=#B0B5BE>Are you sure you want to delete this save file?\nThis action cannot be undone.</color></size>";
            }
        }
        if (confirmCancelButtonText != null) confirmCancelButtonText.text = vi ? "HỦY" : "CANCEL";
        if (confirmDeleteButtonText != null)
        {
            confirmDeleteButtonText.text = isOverwriteNewGameMode
                ? (vi ? "XÓA & CHƠI" : "DELETE & PLAY")
                : (vi ? "XÓA" : "DELETE");
        }
        if (confirmOverlay != null) confirmOverlay.SetActive(true);
    }

    private void HideDeleteConfirm()
    {
        pendingDeleteSlot = -1;
        if (confirmOverlay != null) confirmOverlay.SetActive(false);
    }

    public void RefreshSlots()
    {
        bool vi = LocalizationManager.Instance != null && LocalizationManager.Instance.IsVietnamese;
        if (panelTitleText != null)
        {
            if (isOverwriteNewGameMode)
            {
                panelTitleText.fontSize = 30f;
                panelTitleText.text = vi
                    ? "ĐÃ ĐẦY 3 Ô LƯU\n<size=20><color=#E8C55A>Chọn 1 file lưu để xóa và bắt đầu game mới</color></size>"
                    : "ALL 3 SAVE SLOTS FULL\n<size=20><color=#E8C55A>Choose a save file to delete and start a new game</color></size>";
            }
            else
            {
                panelTitleText.fontSize = 42f;
                panelTitleText.text = vi ? "CHỌN FILE LƯU" : "SELECT SAVE FILE";
            }
        }
        if (backButtonText != null) backButtonText.text = vi ? "QUAY LẠI" : "BACK";

        if (slotsContainer == null) return;
        for (int i = slotsContainer.childCount - 1; i >= 0; i--)
        {
            Destroy(slotsContainer.GetChild(i).gameObject);
        }

        for (int slot = 1; slot <= SaveSlotManager.MAX_SLOTS; slot++)
        {
            CreateSlotCard(slot, SaveSlotManager.LoadSlotData(slot));
        }
    }

    private void CreateSlotCard(int slotIndex, SaveSlotData data)
    {
        GameObject card = new GameObject($"SaveSlot_{slotIndex}");
        card.transform.SetParent(slotsContainer, false);
        Image cardBg = card.AddComponent<Image>();
        cardBg.color = cardColor;

        LayoutElement cardLE = card.AddComponent<LayoutElement>();
        cardLE.preferredHeight = 128f;

        HorizontalLayoutGroup hlg = card.AddComponent<HorizontalLayoutGroup>();
        hlg.padding = new RectOffset(28, 22, 16, 16);
        hlg.spacing = 16f;
        hlg.childAlignment = TextAnchor.MiddleLeft;
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = false;
        hlg.childForceExpandHeight = false;

        // Thông tin Slot bên trái (chia 3 dòng gọn gàng để không bao giờ bị nút LOAD che chữ)
        GameObject infoGO = new GameObject("Info");
        infoGO.transform.SetParent(card.transform, false);
        LayoutElement infoLE = infoGO.AddComponent<LayoutElement>();
        infoLE.flexibleWidth = 1f;
        infoLE.preferredHeight = 96f;

        TextMeshProUGUI infoTxt = infoGO.AddComponent<TextMeshProUGUI>();
        infoTxt.fontSize = 24f;
        infoTxt.lineSpacing = 8f;
        infoTxt.alignment = TextAlignmentOptions.MidlineLeft;
        infoTxt.textWrappingMode = TMPro.TextWrappingModes.Normal;
        infoTxt.overflowMode = TextOverflowModes.Ellipsis;
        infoTxt.color = Color.white;
        if (uiFont != null) infoTxt.font = uiFont;

        bool vi = LocalizationManager.Instance != null && LocalizationManager.Instance.IsVietnamese;
        if (data != null)
        {
            string slotLabel = vi ? $"Ô LƯU {slotIndex}" : $"SAVE SLOT {slotIndex}";
            string savedLabel = vi ? "Đã lưu:" : "Saved:";
            infoTxt.text =
                $"<b>{slotLabel}</b>\n" +
                $"<size=21><color=#E8C55A>{data.displayTitle}</color></size>\n" +
                $"<size=18><color=#B0B5BE>{savedLabel} {data.savedAt}</color></size>";
        }
        else
        {
            string slotLabel = vi ? $"Ô LƯU {slotIndex}" : $"SAVE SLOT {slotIndex}";
            string emptyLabel = vi ? "Ô Trống" : "Empty Slot";
            infoTxt.text =
                $"<b>{slotLabel}</b>\n" +
                $"<size=20><color=#888D96>{emptyLabel}</color></size>";
        }

        // Các nút hành động bên phải
        int capturedSlot = slotIndex;
        if (isOverwriteNewGameMode)
        {
            if (data != null)
            {
                CreateButton(card.transform, vi ? "XÓA & CHƠI MỚI" : "DELETE & START", 220f, 54f, btnDeleteColor, btnDeleteHover, () =>
                {
                    PlayClickSound();
                    ShowDeleteConfirm(capturedSlot);
                });
            }
            else
            {
                CreateButton(card.transform, vi ? "CHƠI MỚI" : "START HERE", 190f, 54f, btnLoadColor, btnLoadHover, () =>
                {
                    PlayClickSound();
                    string sceneForNewGame = pendingNewGameScene;
                    isOverwriteNewGameMode = false;
                    pendingNewGameScene = "";
                    onClosedCallback = null;
                    if (panelRoot != null) panelRoot.SetActive(false);
                    LevelManager.Instance.StartNewGameInSlot(capturedSlot, sceneForNewGame);
                });
            }
        }
        else if (data != null)
        {
            CreateButton(card.transform, vi ? "TẢI" : "LOAD", 150f, 54f, btnLoadColor, btnLoadHover, () =>
            {
                PlayClickSound();
                SaveSlotManager.ActiveSlotIndex = capturedSlot;
                Close();
                LevelManager.Instance.LoadLevel(data.sceneName);
            });

            CreateButton(card.transform, vi ? "XÓA" : "DELETE", 140f, 54f, btnDeleteColor, btnDeleteHover, () =>
            {
                PlayClickSound();
                ShowDeleteConfirm(capturedSlot);
            });
        }
        else
        {
            CreateButton(card.transform, vi ? "LƯU MỚI" : "NEW SAVE", 180f, 54f, btnNeutralColor, btnNeutralHover, () =>
            {
                PlayClickSound();
                SaveSlotManager.ActiveSlotIndex = capturedSlot;
                Close();
                LevelManager.Instance.StartNewGameInSlot(capturedSlot);
            });
        }
    }

    private TextMeshProUGUI CreateButton(Transform parent, string label, float width, float height, Color normalCol, Color hoverCol, Action onClick)
    {
        GameObject btnGO = new GameObject("Btn_" + label);
        btnGO.transform.SetParent(parent, false);
        RectTransform btnRT = btnGO.AddComponent<RectTransform>();
        btnRT.sizeDelta = new Vector2(width, height);
        LayoutElement le = btnGO.AddComponent<LayoutElement>();
        le.preferredWidth = width;
        le.minWidth = width;
        le.preferredHeight = height;
        le.minHeight = height;

        Image img = btnGO.AddComponent<Image>();
        img.color = normalCol;

        Button btn = btnGO.AddComponent<Button>();
        btn.targetGraphic = img;
        btn.onClick.AddListener(() => onClick?.Invoke());

        EventTrigger trigger = btnGO.AddComponent<EventTrigger>();
        EventTrigger.Entry enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
        enter.callback.AddListener(_ =>
        {
            img.color = hoverCol;
            if (AudioManager.instance != null && AudioManager.instance.buttonHoverSFX != null)
                AudioManager.instance.PlaySFX(AudioManager.instance.buttonHoverSFX);
        });
        trigger.triggers.Add(enter);

        EventTrigger.Entry exit = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
        exit.callback.AddListener(_ => img.color = normalCol);
        trigger.triggers.Add(exit);

        GameObject txtGO = new GameObject("Text");
        txtGO.transform.SetParent(btnGO.transform, false);
        RectTransform rt = txtGO.AddComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;

        TextMeshProUGUI txt = txtGO.AddComponent<TextMeshProUGUI>();
        txt.text = label;
        txt.fontSize = 22f;
        txt.fontStyle = FontStyles.Bold;
        txt.alignment = TextAlignmentOptions.Center;
        txt.color = Color.white;
        if (uiFont != null) txt.font = uiFont;
        return txt;
    }

    private void PlayClickSound()
    {
        if (AudioManager.instance != null && AudioManager.instance.buttonclickSFX != null)
            AudioManager.instance.PlaySFX(AudioManager.instance.buttonclickSFX);
    }
}
