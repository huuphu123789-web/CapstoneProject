using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Controller cho Prefab bảng thông báo kết thúc Good Ending / Bad Ending theo phong cách Dark UI.
/// Gắn trên Prefab Assets/Phu-Asset/Resources/UI/DarkUI_EndingCard.prefab.
/// Em có thể mở Prefab này trong Unity để tự đổi màu, cỡ chữ, font, hoặc thay sprite từ Dark UI thoải mái!
/// </summary>
public class EndingResultDarkUI : MonoBehaviour
{
    [Header("=== KHUNG & VIỀN DARK UI ===")]
    public CanvasGroup canvasGroup;
    public Image cardBackground;
    public Image cardBorder;
    public Image topAccentBar;
    public Image iconCircleBorder;
    public Image statusIcon;
    public Image topDivider;
    public Image bottomDivider;

    [Header("=== VĂN BẢN THÔNG BÁO ===")]
    public TextMeshProUGUI badgeText;
    public TextMeshProUGUI titleText;
    public TextMeshProUGUI storyText;
    public TextMeshProUGUI summaryHeaderText;

    [Header("=== 4 Ô THỐNG KÊ TỔNG KẾT 3 ĐÊM ===")]
    public Image[] statBoxBackgrounds;
    public Image[] statBoxBorders;
    public TextMeshProUGUI statSavedLabel;
    public TextMeshProUGUI statSavedValue;
    public TextMeshProUGUI statBlockedLabel;
    public TextMeshProUGUI statBlockedValue;
    public TextMeshProUGUI statBreachesLabel;
    public TextMeshProUGUI statBreachesValue;
    public TextMeshProUGUI statExecutedLabel;
    public TextMeshProUGUI statExecutedValue;

    [Header("=== NÚT HÀNH ĐỘNG ===")]
    public Button playAgainButton;
    public Image playAgainBg;
    public Image playAgainBorder;
    public TextMeshProUGUI playAgainLabel;

    public Button mainMenuButton;
    public Image mainMenuBg;
    public Image mainMenuBorder;
    public TextMeshProUGUI mainMenuLabel;

    [Header("=== ICON GOOD / BAD ENDING (DARK UI) ===")]
    public Sprite goodEndingIcon;
    public Sprite badEndingIcon;

    [Header("=== BẢNG MÀU GOOD ENDING ===")]
    public Color goodCardBgColor = new Color(0.055f, 0.085f, 0.080f, 0.96f);
    public Color goodAccentColor = new Color(0.30f, 0.88f, 0.56f, 1.0f);
    public Color goodButtonFillColor = new Color(0.11f, 0.34f, 0.23f, 0.98f);

    [Header("=== BẢNG MÀU BAD ENDING ===")]
    public Color badCardBgColor = new Color(0.095f, 0.045f, 0.050f, 0.96f);
    public Color badAccentColor = new Color(0.92f, 0.24f, 0.26f, 1.0f);
    public Color badButtonFillColor = new Color(0.42f, 0.11f, 0.13f, 0.98f);

    [Header("=== MÀU CHUNG DARK UI ===")]
    public Color statBoxFillColor = new Color(0.08f, 0.095f, 0.12f, 0.90f);
    public Color secondaryButtonFillColor = new Color(0.13f, 0.15f, 0.19f, 0.96f);
    public Color secondaryButtonBorderColor = new Color(0.45f, 0.50f, 0.58f, 0.65f);

    public void Configure(
        bool isGoodEnding,
        string failReasonCode,
        bool isVi,
        int totalSaved,
        int minSavedRequired,
        int totalBlocked,
        int totalBreaches,
        int maxBreachesAllowed,
        int totalExecuted,
        Action onPlayAgain,
        Action onMainMenu)
    {
        Color accent = isGoodEnding ? goodAccentColor : badAccentColor;
        Color cardBg = isGoodEnding ? goodCardBgColor : badCardBgColor;
        Color primaryBtnFill = isGoodEnding ? goodButtonFillColor : badButtonFillColor;

        // 1. Áp bảng màu Dark UI theo Good / Bad Ending
        if (cardBackground != null) cardBackground.color = cardBg;
        if (cardBorder != null) cardBorder.color = new Color(accent.r, accent.g, accent.b, 0.72f);
        if (topAccentBar != null) topAccentBar.color = accent;
        if (iconCircleBorder != null) iconCircleBorder.color = new Color(accent.r, accent.g, accent.b, 0.85f);
        if (topDivider != null) topDivider.color = new Color(accent.r, accent.g, accent.b, 0.28f);
        if (bottomDivider != null) bottomDivider.color = new Color(accent.r, accent.g, accent.b, 0.24f);

        if (statusIcon != null)
        {
            Sprite chosenIcon = isGoodEnding ? goodEndingIcon : badEndingIcon;
            if (chosenIcon != null) statusIcon.sprite = chosenIcon;
            statusIcon.color = accent;
        }

        if (statBoxBackgrounds != null)
        {
            for (int i = 0; i < statBoxBackgrounds.Length; i++)
            {
                if (statBoxBackgrounds[i] != null) statBoxBackgrounds[i].color = statBoxFillColor;
            }
        }
        if (statBoxBorders != null)
        {
            Color boxBorderCol = new Color(accent.r, accent.g, accent.b, 0.25f);
            for (int i = 0; i < statBoxBorders.Length; i++)
            {
                if (statBoxBorders[i] != null) statBoxBorders[i].color = boxBorderCol;
            }
        }

        // 2. Đổ tiêu đề & lời kể kết cục (song ngữ Anh / Việt)
        if (badgeText != null)
        {
            badgeText.text = isGoodEnding
                ? (isVi ? "NHIỆM VỤ HOÀN THÀNH  •  CHỐT AN TOÀN" : "MISSION ACCOMPLISHED  •  POST SECURED")
                : (isVi ? "QUY TRÌNH CÁCH LY  •  KẾT THÚC NHIỆM VỤ" : "CONTAINMENT PROTOCOL  •  MISSION FAILED");
            badgeText.color = new Color(accent.r, accent.g, accent.b, 0.92f);
        }

        if (titleText != null)
        {
            titleText.text = isGoodEnding
                ? (isVi ? "GOOD ENDING — SƯƠNG TAN" : "GOOD ENDING — THE FOG CLEARS")
                : (isVi ? "BAD ENDING — BỊ THỦ TIÊU" : "BAD ENDING — TERMINATED");
            titleText.color = accent;
        }

        if (storyText != null)
        {
            if (isGoodEnding)
            {
                storyText.text = isVi
                    ? "Sau 3 đêm nghẹt thở, màn sương đã tan. Đội giải cứu của Chỉ Huy tới nơi an toàn, đưa bạn cùng toàn bộ người sống sót rời khỏi chốt biên giới."
                    : "After three grueling nights, the fog finally lifts. Command's rescue team arrives safely, evacuating you and the survivors you protected.";
            }
            else
            {
                storyText.text = failReasonCode switch
                {
                    "innocent_killed" => isVi
                        ? "Bạn đã xử bắn nhầm quá nhiều người dân vô tội. Đội giải cứu kết luận tâm trí bạn đã bị tha hóa — nghi ngờ bạn là Đột Biến và ra lệnh thủ tiêu ngay tại chỗ."
                        : "Too many innocent civilians were executed at your post. The extraction squad concluded you were compromised — suspected of being an Anomaly, and eliminated on sight.",
                    "too_few_saved" => isVi
                        ? "Khu trú ẩn gần như trống không vì quá ít người được cứu. Đội giải cứu nghi ngờ bạn đã bị Đột Biến thay thế nên kích hoạt lệnh thủ tiêu ngay lập tức."
                        : "The shelter stood nearly empty. Suspecting you had been replaced by an Anomaly, the extraction team executed containment protocol and terminated you on sight.",
                    _ => isVi
                        ? "Quá nhiều sinh vật đột biến đã lọt qua cổng khiến căn cứ thất thủ. Khi đội giải cứu tới, họ nghi ngờ chính bạn cũng đã bị biến đổi thành Đột Biến và lập tức thủ tiêu."
                        : "Too many anomalies breached the checkpoint and overran the shelter. Upon arrival, the rescue squad suspected you were an Anomaly too — and terminated you on sight."
                };
            }
        }

        // 3. Đổ 4 ô thống kê tổng kết 3 đêm
        if (summaryHeaderText != null)
        {
            summaryHeaderText.text = isVi ? "TỔNG KẾT 3 ĐÊM TRỰC" : "3-NIGHT SHIFT SUMMARY";
        }

        if (statSavedLabel != null) statSavedLabel.text = isVi ? "NGƯỜI THẬT ĐÃ CỨU" : "HUMANS SAVED";
        if (statSavedValue != null)
        {
            statSavedValue.text = $"{totalSaved}  <size=17><color=#9AA5B4>/ ≥ {minSavedRequired}</color></size>";
            statSavedValue.color = totalSaved >= minSavedRequired
                ? new Color(0.40f, 0.94f, 0.62f)
                : new Color(0.96f, 0.42f, 0.38f);
        }

        if (statBlockedLabel != null) statBlockedLabel.text = isVi ? "ĐỘT BIẾN ĐÃ CHẶN" : "ANOMALIES STOPPED";
        if (statBlockedValue != null)
        {
            statBlockedValue.text = totalBlocked.ToString();
            statBlockedValue.color = new Color(0.55f, 0.85f, 0.98f);
        }

        if (statBreachesLabel != null) statBreachesLabel.text = isVi ? "ĐỘT BIẾN LỌT VÀO" : "MUTANT BREACHES";
        if (statBreachesValue != null)
        {
            statBreachesValue.text = $"{totalBreaches}  <size=17><color=#9AA5B4>/ ≤ {maxBreachesAllowed}</color></size>";
            statBreachesValue.color = totalBreaches <= maxBreachesAllowed
                ? new Color(0.86f, 0.90f, 0.95f)
                : new Color(0.96f, 0.30f, 0.30f);
        }

        if (statExecutedLabel != null) statExecutedLabel.text = isVi ? "XỬ BẮN NHẦM DÂN" : "HUMANS EXECUTED";
        if (statExecutedValue != null)
        {
            statExecutedValue.text = totalExecuted.ToString();
            statExecutedValue.color = totalExecuted == 0
                ? new Color(0.86f, 0.90f, 0.95f)
                : new Color(0.96f, 0.62f, 0.28f);
        }

        // 4. Nút hành động Play Again & Main Menu
        if (playAgainBg != null) playAgainBg.color = primaryBtnFill;
        if (playAgainBorder != null) playAgainBorder.color = accent;
        if (playAgainLabel != null) playAgainLabel.text = isVi ? "CHƠI LẠI" : "PLAY AGAIN";
        if (playAgainButton != null)
        {
            playAgainButton.onClick.RemoveAllListeners();
            playAgainButton.onClick.AddListener(() => onPlayAgain?.Invoke());
        }

        if (mainMenuBg != null) mainMenuBg.color = secondaryButtonFillColor;
        if (mainMenuBorder != null) mainMenuBorder.color = secondaryButtonBorderColor;
        if (mainMenuLabel != null) mainMenuLabel.text = isVi ? "MENU CHÍNH" : "MAIN MENU";
        if (mainMenuButton != null)
        {
            mainMenuButton.onClick.RemoveAllListeners();
            mainMenuButton.onClick.AddListener(() => onMainMenu?.Invoke());
        }

        // 5. Hiệu ứng mở bảng mượt mà (không phụ thuộc Time.timeScale)
        if (isActiveAndEnabled)
        {
            StopAllCoroutines();
            StartCoroutine(AnimateOpenRoutine());
        }
    }

    private IEnumerator AnimateOpenRoutine()
    {
        if (canvasGroup == null) canvasGroup = GetComponent<CanvasGroup>();
        RectTransform rt = transform as RectTransform;

        float dur = 0.35f;
        float t = 0f;
        while (t < dur)
        {
            t += Time.unscaledDeltaTime;
            float p = Mathf.Clamp01(t / dur);
            float ease = 1f - Mathf.Pow(1f - p, 3f);
            if (canvasGroup != null) canvasGroup.alpha = ease;
            if (rt != null) rt.localScale = Vector3.one * Mathf.Lerp(0.93f, 1f, ease);
            yield return null;
        }

        if (canvasGroup != null) canvasGroup.alpha = 1f;
        if (rt != null) rt.localScale = Vector3.one;
    }
}
