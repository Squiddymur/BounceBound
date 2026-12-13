using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Bouncebound.UI
{
    /// <summary>
    /// In-Game Pause Menu (Escape / P or Pause HUD button):
    /// - Resume (restores Time.timeScale = 1f)
    /// - Restart (reloads active level scene)
    /// - Quit to Main Menu (loads MainMenu scene)
    /// </summary>
    public class PauseMenuController : MonoBehaviour
    {
        public const string MainMenuSceneName = "MainMenu";

        [Header("UI References")]
        [SerializeField] private GameObject pauseOverlayPanel;
        [SerializeField] private Button resumeButton;
        [SerializeField] private Button restartButton;
        [SerializeField] private Button quitToMenuButton;
        [SerializeField] private Button hudPauseButton;

        [Header("Custom Flat UI Sprites (Optional)")]
        [SerializeField] private Font customFont;
        [SerializeField] private Sprite panelFrameSprite;
        [SerializeField] private Sprite pauseIconSprite;
        [SerializeField] private Sprite emeraldButtonSprite;
        [SerializeField] private Sprite slateButtonSprite;
        [SerializeField] private Sprite crimsonButtonSprite;
        [SerializeField] private Sprite hoverHighlightButtonSprite;

        private bool m_IsPaused;
        private Bouncebound.Gameplay.HealthUI m_HealthUI;

        public bool IsPaused => m_IsPaused;

        public void ConfigureUIFont(Font font)
        {
            customFont = font;
        }

        public void ConfigureUISprites(
            Sprite panelFrame,
            Sprite pauseIcon,
            Sprite emeraldBtn,
            Sprite slateBtn,
            Sprite crimsonBtn,
            Sprite hoverBtn)
        {
            panelFrameSprite = panelFrame;
            pauseIconSprite = pauseIcon;
            emeraldButtonSprite = emeraldBtn;
            slateButtonSprite = slateBtn;
            crimsonButtonSprite = crimsonBtn;
            hoverHighlightButtonSprite = hoverBtn;
        }

        private void Awake()
        {
            m_HealthUI = GetComponent<Bouncebound.Gameplay.HealthUI>();
            MainMenuController.EnsureEventSystemExists();
            EnsurePauseUIExists();
            WireButtons();
            SetPaused(false);
        }

        private void OnDestroy()
        {
            if (m_IsPaused)
            {
                Time.timeScale = 1f;
            }
        }

        private void Update()
        {
            if (IsVictoryScreenActive())
            {
                return;
            }

            if (WasPauseKeyPressed())
            {
                TogglePause();
            }
        }

        public void TogglePause()
        {
            if (IsVictoryScreenActive())
            {
                return;
            }

            SetPaused(!m_IsPaused);
        }

        public void ForceCloseAndHideHudButtonForVictory()
        {
            m_IsPaused = false;
            if (pauseOverlayPanel != null)
            {
                pauseOverlayPanel.SetActive(false);
            }

            if (hudPauseButton != null)
            {
                hudPauseButton.gameObject.SetActive(false);
            }
        }

        private bool IsVictoryScreenActive()
        {
            if (m_HealthUI == null)
            {
                m_HealthUI = GetComponent<Bouncebound.Gameplay.HealthUI>();
            }

            return m_HealthUI != null && m_HealthUI.IsVictoryShowing;
        }

        public void ResumeGame()
        {
            SetPaused(false);
        }

        public void RestartLevel()
        {
            m_IsPaused = false;
            Time.timeScale = 1f;
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }

        public void QuitToMainMenu()
        {
            m_IsPaused = false;
            Time.timeScale = 1f;
            SceneManager.LoadScene(MainMenuSceneName);
        }

        private void SetPaused(bool paused)
        {
            m_IsPaused = paused;
            Time.timeScale = paused ? 0f : 1f;
            if (pauseOverlayPanel != null)
            {
                pauseOverlayPanel.SetActive(paused);
            }
        }

        private static bool WasPauseKeyPressed()
        {
#if ENABLE_INPUT_SYSTEM
            Keyboard kb = Keyboard.current;
            return kb != null && (kb.escapeKey.wasPressedThisFrame || kb.pKey.wasPressedThisFrame);
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.P);
#else
            return false;
#endif
        }

        private void WireButtons()
        {
            if (resumeButton != null)
            {
                resumeButton.onClick.RemoveAllListeners();
                resumeButton.onClick.AddListener(ResumeGame);
            }

            if (restartButton != null)
            {
                restartButton.onClick.RemoveAllListeners();
                restartButton.onClick.AddListener(RestartLevel);
            }

            if (quitToMenuButton != null)
            {
                quitToMenuButton.onClick.RemoveAllListeners();
                quitToMenuButton.onClick.AddListener(QuitToMainMenu);
            }

            if (hudPauseButton != null)
            {
                hudPauseButton.onClick.RemoveAllListeners();
                hudPauseButton.onClick.AddListener(TogglePause);
            }
        }

        private void EnsurePauseUIExists()
        {
            if (pauseOverlayPanel != null)
            {
                return;
            }

            Font uiFont = customFont != null ? customFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (uiFont == null)
            {
                uiFont = Resources.GetBuiltinResource<Font>("Arial.ttf");
            }

            if (uiFont != null && uiFont.material != null && uiFont.material.mainTexture != null)
            {
                uiFont.material.mainTexture.filterMode = FilterMode.Point;
            }

            // Small Pause Button in Top-Right corner
            var pauseBtnGo = new GameObject("HUD_PauseButton");
            pauseBtnGo.transform.SetParent(transform, false);
            var pauseBtnRt = pauseBtnGo.AddComponent<RectTransform>();
            pauseBtnRt.anchorMin = new Vector2(1f, 1f);
            pauseBtnRt.anchorMax = new Vector2(1f, 1f);
            pauseBtnRt.pivot = new Vector2(1f, 1f);
            pauseBtnRt.anchoredPosition = new Vector2(-28f, -24f);
            var pauseBtnImg = pauseBtnGo.AddComponent<Image>();
            if (pauseIconSprite != null)
            {
                pauseBtnRt.sizeDelta = new Vector2(56f, 56f);
                pauseBtnImg.sprite = pauseIconSprite;
                pauseBtnImg.preserveAspect = true;
                pauseBtnImg.color = Color.white;
            }
            else
            {
                pauseBtnRt.sizeDelta = new Vector2(118f, 44f);
                pauseBtnImg.color = new Color32(0x1E, 0x29, 0x3B, 0xCC);
            }

            hudPauseButton = pauseBtnGo.AddComponent<Button>();
            hudPauseButton.targetGraphic = pauseBtnImg;

            if (pauseIconSprite == null)
            {
                var pauseBtnLabelGo = new GameObject("Label");
                pauseBtnLabelGo.transform.SetParent(pauseBtnGo.transform, false);
                var pauseLabelRt = pauseBtnLabelGo.AddComponent<RectTransform>();
                pauseLabelRt.anchorMin = Vector2.zero;
                pauseLabelRt.anchorMax = Vector2.one;
                pauseLabelRt.offsetMin = Vector2.zero;
                pauseLabelRt.offsetMax = Vector2.zero;
                var pauseLabel = pauseBtnLabelGo.AddComponent<Text>();
                pauseLabel.font = uiFont;
                pauseLabel.fontSize = 20;
                pauseLabel.fontStyle = FontStyle.Bold;
                pauseLabel.alignment = TextAnchor.MiddleCenter;
                pauseLabel.color = new Color32(0xF8, 0xFA, 0xFC, 0xFF);
                pauseLabel.text = "PAUSE (ESC)";
            }

            // Fullscreen Dimmed Overlay
            pauseOverlayPanel = new GameObject("Pause_OverlayPanel");
            pauseOverlayPanel.transform.SetParent(transform, false);
            var overlayRt = pauseOverlayPanel.AddComponent<RectTransform>();
            overlayRt.anchorMin = Vector2.zero;
            overlayRt.anchorMax = Vector2.one;
            overlayRt.offsetMin = Vector2.zero;
            overlayRt.offsetMax = Vector2.zero;
            var overlayImg = pauseOverlayPanel.AddComponent<Image>();
            overlayImg.color = new Color32(0x0B, 0x0F, 0x19, 0xCC);

            // Center Card
            var cardGo = new GameObject("Pause_Card");
            cardGo.transform.SetParent(pauseOverlayPanel.transform, false);
            var cardRt = cardGo.AddComponent<RectTransform>();
            cardRt.anchorMin = new Vector2(0.5f, 0.5f);
            cardRt.anchorMax = new Vector2(0.5f, 0.5f);
            cardRt.pivot = new Vector2(0.5f, 0.5f);
            cardRt.sizeDelta = panelFrameSprite != null ? new Vector2(400f, 520f) : new Vector2(420f, 380f);
            var cardImg = cardGo.AddComponent<Image>();
            if (panelFrameSprite != null)
            {
                cardImg.sprite = panelFrameSprite;
                cardImg.color = Color.white;
            }
            else
            {
                cardImg.color = new Color32(0x1E, 0x29, 0x3B, 0xF5);
            }

            var titleGo = new GameObject("Pause_Title");
            titleGo.transform.SetParent(cardGo.transform, false);
            var titleRt = titleGo.AddComponent<RectTransform>();
            titleRt.anchorMin = new Vector2(0.5f, 1f);
            titleRt.anchorMax = new Vector2(0.5f, 1f);
            titleRt.pivot = new Vector2(0.5f, 1f);
            titleRt.anchoredPosition = new Vector2(0f, -44f);
            titleRt.sizeDelta = new Vector2(360f, 56f);
            var titleTxt = titleGo.AddComponent<Text>();
            titleTxt.font = uiFont;
            titleTxt.fontSize = 44;
            titleTxt.fontStyle = customFont != null ? FontStyle.Normal : FontStyle.Bold;
            titleTxt.alignment = TextAnchor.MiddleCenter;
            titleTxt.color = new Color32(0x22, 0xD3, 0xEE, 0xFF);
            titleTxt.text = "PAUSED";

            resumeButton = CreateFlatMenuButton(cardGo.transform, "ResumeButton", "RESUME", new Vector2(0f, 54f), new Color32(0x10, 0xB9, 0x81, 0xFF), uiFont, emeraldButtonSprite, hoverHighlightButtonSprite);
            restartButton = CreateFlatMenuButton(cardGo.transform, "RestartButton", "RESTART", new Vector2(0f, -42f), new Color32(0x33, 0x41, 0x55, 0xFF), uiFont, slateButtonSprite, hoverHighlightButtonSprite);
            quitToMenuButton = CreateFlatMenuButton(cardGo.transform, "QuitToMainMenuButton", "QUIT TO MAIN MENU", new Vector2(0f, -138f), new Color32(0xEF, 0x44, 0x44, 0xFF), uiFont, crimsonButtonSprite, hoverHighlightButtonSprite);
        }

        public static Button CreateFlatMenuButton(
            Transform parent,
            string name,
            string label,
            Vector2 anchoredPos,
            Color32 bgColor,
            Font font,
            Sprite buttonSprite = null,
            Sprite hoverSprite = null)
        {
            var btnGo = new GameObject(name);
            btnGo.transform.SetParent(parent, false);
            var rt = btnGo.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = buttonSprite != null ? new Vector2(288f, 76f) : new Vector2(300f, 58f);

            var img = btnGo.AddComponent<Image>();
            if (buttonSprite != null)
            {
                img.sprite = buttonSprite;
                img.preserveAspect = true;
                img.color = Color.white;
            }
            else
            {
                img.color = bgColor;
            }

            var btn = btnGo.AddComponent<Button>();
            btn.targetGraphic = img;
            if (buttonSprite != null && hoverSprite != null)
            {
                btn.transition = Selectable.Transition.SpriteSwap;
                SpriteState ss = btn.spriteState;
                ss.highlightedSprite = hoverSprite;
                ss.selectedSprite = hoverSprite;
                ss.pressedSprite = buttonSprite;
                btn.spriteState = ss;
            }
            else
            {
                ColorBlock colors = btn.colors;
                colors.normalColor = Color.white;
                colors.highlightedColor = new Color(1.08f, 1.08f, 1.08f, 1f);
                colors.pressedColor = new Color(0.82f, 0.82f, 0.82f, 1f);
                btn.colors = colors;
            }

            var txtGo = new GameObject("Text");
            txtGo.transform.SetParent(btnGo.transform, false);
            var txtRt = txtGo.AddComponent<RectTransform>();
            txtRt.anchorMin = Vector2.zero;
            txtRt.anchorMax = Vector2.one;
            txtRt.offsetMin = Vector2.zero;
            txtRt.offsetMax = Vector2.zero;

            var txt = txtGo.AddComponent<Text>();
            txt.font = font;
            txt.fontSize = 25;
            txt.fontStyle = FontStyle.Normal;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.color = Color.white;
            txt.text = label;

            return btn;
        }
    }
}
