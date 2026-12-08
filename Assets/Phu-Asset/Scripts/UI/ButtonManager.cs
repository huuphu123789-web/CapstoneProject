
using System;
using System.Collections;
using BloodlinesUI;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem.Controls;
using UnityEngine.SceneManagement;

public class ButtonManager : MonoBehaviour
{
   [SerializeField] public GameObject settingPanel;
   [SerializeField] private GameObject mainmenuPanel;
   [SerializeField] private GameObject startGameButtonObject;
   [SerializeField] private GameObject continueButtonObject;
   [SerializeField] private TextMeshProUGUI jumpScareText;

   private bool hasCachedMenuButtonPositions = false;
   private Vector2 startButtonPosWithContinue;
   private Vector2 startButtonPosWithoutContinue;

   [Header("=== Scene Transition (Fade) ===")]
   [Tooltip("Thời gian mờ tối màn hình khi nhấn Play (giây)")]
   [SerializeField] private float fadeOutDuration = 1.0f;
   [Tooltip("Thời gian mở sáng dần màn hình khi vào Night-1 (giây)")]
   [SerializeField] private float fadeInDuration = 2.0f;
   [Tooltip("Tên scene cần nạp khi Play (để trống sẽ dùng build index 1)")]
   [SerializeField] private string targetSceneName = "Night-1 (new)";


    public static ButtonManager instance;

    void Awake()
    {
        instance = this;
    }

    void Start()
    {
        if (mainmenuPanel == null)
        {
            Transform mm = transform.parent != null ? transform.parent.Find("MainMenu") : null;
            if (mm == null) mm = GameObject.Find("MainMenu")?.transform;
            if (mm != null) mainmenuPanel = mm.gameObject;
        }

        if (settingPanel == null)
        {
            Transform sp = transform.parent != null ? transform.parent.Find("SettingPanel") : null;
            if (sp == null) sp = GameObject.Find("SettingPanel")?.transform;
            if (sp != null) settingPanel = sp.gameObject;
        }

        DisableButtonNavigation();
        RefreshContinueButtonVisibility();
    }

    /// <summary>
    /// Chỉ hiện nút Continues khi người chơi đã có ít nhất 1 file save; xóa hết save -> tự ẩn ngay
    /// và tự hạ vị trí nút Start Game xuống nằm ngay trên Setting (có save lại đẩy Start Game lên).
    /// </summary>
    public void RefreshContinueButtonVisibility()
    {
        if (mainmenuPanel != null && (continueButtonObject == null || startGameButtonObject == null))
        {
            UnityEngine.UI.Button[] buttons = mainmenuPanel.GetComponentsInChildren<UnityEngine.UI.Button>(true);
            for (int i = 0; i < buttons.Length; i++)
            {
                if (buttons[i] == null) continue;
                string n = buttons[i].gameObject.name.ToLowerInvariant();
                TextMeshProUGUI lbl = buttons[i].GetComponentInChildren<TextMeshProUGUI>(true);
                string t = (lbl != null && !string.IsNullOrEmpty(lbl.text)) ? lbl.text.Trim().ToLowerInvariant() : "";

                if (continueButtonObject == null &&
                    (n.Contains("continue") || t == "continue" || t == "continues" || t == "tiếp tục"))
                {
                    continueButtonObject = buttons[i].gameObject;
                }

                if (startGameButtonObject == null &&
                    (n.Contains("start") || n.Contains("play") || t == "start game" || t == "bắt đầu" || t == "play" || t == "new game" || t == "chơi mới"))
                {
                    startGameButtonObject = buttons[i].gameObject;
                }
            }
        }

        if (continueButtonObject == null) return;

        bool hasSave = SaveSlotManager.HasAnySave();
        continueButtonObject.SetActive(hasSave);

        // Nếu có nút Start Game -> tự đẩy lên khi có Continues và hạ xuống đúng vị trí trên Setting khi không có Continues
        if (startGameButtonObject != null)
        {
            RectTransform startRT = startGameButtonObject.GetComponent<RectTransform>();
            RectTransform contRT = continueButtonObject.GetComponent<RectTransform>();

            if (startRT != null && contRT != null)
            {
                // Nếu không dùng VerticalLayoutGroup thì chủ động chỉnh anchoredPosition cho chuẩn khít
                UnityEngine.UI.VerticalLayoutGroup vlg = startRT.parent != null
                    ? startRT.parent.GetComponent<UnityEngine.UI.VerticalLayoutGroup>()
                    : null;

                if (vlg != null && vlg.enabled)
                {
                    UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate(startRT.parent as RectTransform);
                }
                else
                {
                    if (!hasCachedMenuButtonPositions)
                    {
                        startButtonPosWithContinue = startRT.anchoredPosition;
                        startButtonPosWithoutContinue = new Vector2(startRT.anchoredPosition.x, contRT.anchoredPosition.y);
                        hasCachedMenuButtonPositions = true;
                    }

                    startRT.anchoredPosition = hasSave ? startButtonPosWithContinue : startButtonPosWithoutContinue;
                }
            }
        }
    }

    private void DisableButtonNavigation()
    {
        if (mainmenuPanel != null)
        {
            UnityEngine.UI.Selectable[] selectables = mainmenuPanel.GetComponentsInChildren<UnityEngine.UI.Selectable>(true);
            foreach (var s in selectables)
            {
                var nav = s.navigation;
                nav.mode = UnityEngine.UI.Navigation.Mode.None;
                s.navigation = nav;
            }
        }
        if (settingPanel != null)
        {
            UnityEngine.UI.Selectable[] selectables = settingPanel.GetComponentsInChildren<UnityEngine.UI.Selectable>(true);
            foreach (var s in selectables)
            {
                var nav = s.navigation;
                nav.mode = UnityEngine.UI.Navigation.Mode.None;
                s.navigation = nav;
            }
        }
    }

    // Update is called once per frame
    void Update()
    {
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            if (settingPanel != null && settingPanel.activeSelf)
            {
                CloseSetting();
            }
        }
    }

    public void StartGame()
    {
        string sceneToLoad = !string.IsNullOrEmpty(targetSceneName) ? targetSceneName : "Night-1 (new)";

        // Nếu cả 3 ô Save đều đã có dữ liệu -> mở bảng hỏi người chơi muốn xóa ô nào để bắt đầu game mới
        if (SaveSlotManager.AreAllSlotsFull())
        {
            ResetSelectables(mainmenuPanel);
            if (mainmenuPanel != null) mainmenuPanel.SetActive(false);

            SaveSlotSelectionUI.GetOrCreate().OpenForOverwriteNewGame(sceneToLoad, () =>
            {
                if (mainmenuPanel != null) mainmenuPanel.SetActive(true);
                RefreshContinueButtonVisibility();
                ResetSelectables(mainmenuPanel);
                StartCoroutine(ClearSelectionNextFrame());
            });
            return;
        }

        // Còn ít nhất 1 ô trống -> tự động lưu vào ô trống đầu tiên và load màn chơi luôn
        LevelManager.Instance.StartNewGame(sceneToLoad);
    }

    public void Continue()
    {
        ResetSelectables(mainmenuPanel);
        if (mainmenuPanel != null) mainmenuPanel.SetActive(false);

        SaveSlotSelectionUI.GetOrCreate().Open(() =>
        {
            if (mainmenuPanel != null) mainmenuPanel.SetActive(true);
            RefreshContinueButtonVisibility();
            ResetSelectables(mainmenuPanel);
            StartCoroutine(ClearSelectionNextFrame());
        });
    }

     public void OpenSetting()
     {
         ResetSelectables(mainmenuPanel);
         if (settingPanel != null) settingPanel.SetActive(true);
         if (mainmenuPanel != null) mainmenuPanel.SetActive(false);
     }

     public void CloseSetting()
     {
         if (settingPanel != null) settingPanel.SetActive(false);
         if (mainmenuPanel != null) mainmenuPanel.SetActive(true);
         ResetSelectables(mainmenuPanel);
         StartCoroutine(ClearSelectionNextFrame());
     }

     private void ResetSelectables(GameObject panel)
     {
         if (panel == null) return;
         UnityEngine.UI.Selectable[] selectables = panel.GetComponentsInChildren<UnityEngine.UI.Selectable>(true);
         foreach (var s in selectables)
         {
             s.OnPointerExit(new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current));
             
             Animator anim = s.GetComponent<Animator>();
             if (anim != null && anim.isActiveAndEnabled)
             {
                 anim.Play("Normal", 0, 0f);
                 anim.Update(0f);
             }
             
             if (s.targetGraphic != null)
             {
                 s.targetGraphic.canvasRenderer.SetColor(s.colors.normalColor);
                 s.targetGraphic.CrossFadeColor(s.colors.normalColor, 0f, true, true);
             }
         }
     }

     private IEnumerator ClearSelectionNextFrame()
     {
         yield return null;
         if (UnityEngine.EventSystems.EventSystem.current != null)
         {
             UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null);
         }
     }

  
    public void ExitGame()
    {
        Debug.Log("Thoát game!");
        #if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false; // Tắt chế độ Play trong Unity Editor
        #else
            Application.Quit(); // Thoát game thực tế trên máy tính
        #endif
    }
    public void JumpScare()
    {
        jumpScareText.text="Off";
        StartCoroutine(ChangeText());
    }
    IEnumerator ChangeText()
    {
        yield return new WaitForSeconds(0.5f);
        jumpScareText.text="On";
    }
    public void BackToMainMenu()
{
    // Xóa Player trước khi về menu
    GameObject player = GameObject.FindWithTag("Player");
    if (player != null) Destroy(player);

    // Xóa Main Camera persistent
    Camera cam = Camera.main;
    if (cam != null) Destroy(cam.gameObject);

    SceneManager.LoadScene("MainMenu");
}
}
