using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Bouncebound.Gameplay
{
    /// <summary>
    /// 5-Bar Flat-Color Health HUD (Screen Space - Overlay Canvas, Top-Left Corner),
    /// Death Screen Fade Overlay, and Level Completion / Victory Banner Panel.
    /// </summary>
    public class HealthUI : MonoBehaviour
    {
        public const string MainMenuSceneName = "MainMenu";

        [Header("Health Bar Segments (5 Bars)")]
        [SerializeField] private Image[] healthBarSegments = new Image[5];

        [Header("Flat Bar Colors")]
        [SerializeField] private Color activeBarColor = new Color32(0x10, 0xB9, 0x81, 0xFF);    // Flat Emerald (#10B981)
        [SerializeField] private Color lowHealthBarColor = new Color32(0xEF, 0x44, 0x44, 0xFF); // Flat Crimson (#EF4444) when <= 2 HP
        [SerializeField] private Color emptyBarColor = new Color32(0x1E, 0x29, 0x3B, 0xB8);     // Dimmed Slate (#1E293B)

        [Header("Goal Completion / Victory Panel & Death Screen Fade")]
        [SerializeField] private GameObject victoryBannerPanel;
        [SerializeField] private Button victoryPlayAgainButton;
        [SerializeField] private Button victoryMainMenuButton;
        [SerializeField] private string primaryVictoryTargetScene = string.Empty;
        [SerializeField] private Image screenFadeOverlay;

        private bool m_IsVictoryShowing;
        private AudioClip m_VictoryClip;

        public bool IsVictoryShowing => m_IsVictoryShowing;

        private void Awake()
        {
            m_IsVictoryShowing = false;
            EnsureHudHierarchyExists();
            ResolveAndWireVictoryButtons();

            if (victoryBannerPanel != null)
            {
                victoryBannerPanel.SetActive(false);
            }

            m_VictoryClip = GameJuice.CreateProceduralTone("SFX_LevelVictory", 440f, 990f, 0.38f, 0.30f);
        }

        private void OnDestroy()
        {
            if (m_IsVictoryShowing)
            {
                m_IsVictoryShowing = false;
                Time.timeScale = 1f;
            }
        }

        public void SetSegments(Image[] segments, GameObject victoryPanel = null)
        {
            if (segments != null && segments.Length > 0)
            {
                healthBarSegments = segments;
            }

            if (victoryPanel != null)
            {
                victoryBannerPanel = victoryPanel;
            }
        }

        public void ConfigureVictoryPanel(
            GameObject panel,
            Button playAgainBtn,
            Button mainMenuBtn,
            string targetSceneForPrimaryButton = "")
        {
            victoryBannerPanel = panel;
            victoryPlayAgainButton = playAgainBtn;
            victoryMainMenuButton = mainMenuBtn;
            primaryVictoryTargetScene = targetSceneForPrimaryButton ?? string.Empty;
            ResolveAndWireVictoryButtons();
            if (victoryBannerPanel != null)
            {
                victoryBannerPanel.SetActive(false);
            }
        }

        /// <summary>
        /// Updates the 5 health bar segments in the top-left HUD.
        /// </summary>
        public void UpdateHealthBars(int currentHealth, int maxHealth)
        {
            EnsureHudHierarchyExists();
            if (healthBarSegments == null)
            {
                return;
            }

            Color filledColor = currentHealth <= 2 ? lowHealthBarColor : activeBarColor;

            for (int i = 0; i < healthBarSegments.Length; i++)
            {
                Image bar = healthBarSegments[i];
                if (bar == null)
                {
                    continue;
                }

                bool isFilled = i < currentHealth;
                bar.color = isFilled ? filledColor : emptyBarColor;
                bar.rectTransform.localScale = isFilled ? Vector3.one : new Vector3(0.92f, 0.78f, 1f);
            }
        }

        /// <summary>
        /// Displays the Victory / Level Complete screen, freezes Time.timeScale = 0f,
        /// and locks player & pause menu input.
        /// </summary>
        public void ShowVictoryBanner()
        {
            if (m_IsVictoryShowing)
            {
                return;
            }

            EnsureHudHierarchyExists();
            ResolveAndWireVictoryButtons();

            m_IsVictoryShowing = true;

            if (TryGetComponent(out Bouncebound.UI.PauseMenuController pauseCtrl))
            {
                pauseCtrl.ForceCloseAndHideHudButtonForVictory();
            }

            PlayerController2D player = FindFirstObjectByType<PlayerController2D>();
            if (player != null && m_VictoryClip != null)
            {
                player.PlayExternalClip(m_VictoryClip);
            }

            if (victoryBannerPanel != null)
            {
                victoryBannerPanel.transform.SetAsLastSibling();
                victoryBannerPanel.SetActive(true);
            }

            Time.timeScale = 0f;
        }

        public void OnVictoryPlayAgainClicked()
        {
            m_IsVictoryShowing = false;
            Time.timeScale = 1f;
            string nextScene = string.IsNullOrWhiteSpace(primaryVictoryTargetScene)
                ? SceneManager.GetActiveScene().name
                : primaryVictoryTargetScene;
            SceneManager.LoadScene(nextScene);
        }

        public void OnVictoryMainMenuClicked()
        {
            m_IsVictoryShowing = false;
            Time.timeScale = 1f;
            SceneManager.LoadScene(MainMenuSceneName);
        }

        public void SetScreenFadeAlpha(float alpha)
        {
            EnsureHudHierarchyExists();
            if (screenFadeOverlay != null)
            {
                Color c = new Color(0.04f, 0.05f, 0.09f, Mathf.Clamp01(alpha));
                screenFadeOverlay.color = c;
                screenFadeOverlay.enabled = c.a > 0.005f;
            }
        }

        private void ResolveAndWireVictoryButtons()
        {
            if (victoryBannerPanel == null)
            {
                Transform foundPanel = transform.Find("VictoryBannerPanel");
                if (foundPanel != null)
                {
                    victoryBannerPanel = foundPanel.gameObject;
                }
            }

            if (victoryBannerPanel != null)
            {
                if (victoryPlayAgainButton == null)
                {
                    Transform t = victoryBannerPanel.transform.Find("Victory_Card/PlayAgainButton");
                    if (t != null) victoryPlayAgainButton = t.GetComponent<Button>();
                }

                if (victoryMainMenuButton == null)
                {
                    Transform t = victoryBannerPanel.transform.Find("Victory_Card/MainMenuButton");
                    if (t != null) victoryMainMenuButton = t.GetComponent<Button>();
                }
            }

            if (victoryPlayAgainButton != null)
            {
                victoryPlayAgainButton.onClick.RemoveAllListeners();
                victoryPlayAgainButton.onClick.AddListener(OnVictoryPlayAgainClicked);
            }

            if (victoryMainMenuButton != null)
            {
                victoryMainMenuButton.onClick.RemoveAllListeners();
                victoryMainMenuButton.onClick.AddListener(OnVictoryMainMenuClicked);
            }
        }

        private void EnsureHudHierarchyExists()
        {
            Canvas canvas = GetComponent<Canvas>();
            if (canvas == null)
            {
                canvas = gameObject.AddComponent<Canvas>();
            }
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.pixelPerfect = true;
            canvas.sortingOrder = 100;

            CanvasScaler scaler = GetComponent<CanvasScaler>();
            if (scaler == null)
            {
                scaler = gameObject.AddComponent<CanvasScaler>();
            }
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            if (GetComponent<GraphicRaycaster>() == null)
            {
                gameObject.AddComponent<GraphicRaycaster>();
            }

            bool hasAllSegments = healthBarSegments != null && healthBarSegments.Length == 5;
            if (hasAllSegments)
            {
                for (int i = 0; i < 5; i++)
                {
                    if (healthBarSegments[i] == null)
                    {
                        hasAllSegments = false;
                        break;
                    }
                }
            }

            if (!hasAllSegments)
            {
                Transform containerTransform = transform.Find("HealthBarContainer");
                RectTransform containerRect;
                if (containerTransform == null)
                {
                    var containerGo = new GameObject("HealthBarContainer", typeof(RectTransform), typeof(Image));
                    containerGo.transform.SetParent(transform, false);
                    containerRect = containerGo.GetComponent<RectTransform>();
                    containerRect.anchorMin = new Vector2(0f, 1f);
                    containerRect.anchorMax = new Vector2(0f, 1f);
                    containerRect.pivot = new Vector2(0f, 1f);
                    containerRect.anchoredPosition = new Vector2(32f, -28f);
                    containerRect.sizeDelta = new Vector2(316f, 44f);

                    var bgImage = containerGo.GetComponent<Image>();
                    bgImage.color = new Color32(0x0F, 0x17, 0x2A, 0xD8);
                }
                else
                {
                    containerRect = containerTransform.GetComponent<RectTransform>();
                }

                healthBarSegments = new Image[5];
                for (int i = 0; i < 5; i++)
                {
                    string barName = $"HP_Bar_{i + 1}";
                    Transform child = containerRect.Find(barName);
                    Image barImg;
                    if (child == null)
                    {
                        var barGo = new GameObject(barName, typeof(RectTransform), typeof(Image));
                        barGo.transform.SetParent(containerRect, false);
                        RectTransform rt = barGo.GetComponent<RectTransform>();
                        rt.anchorMin = new Vector2(0f, 0.5f);
                        rt.anchorMax = new Vector2(0f, 0.5f);
                        rt.pivot = new Vector2(0f, 0.5f);
                        rt.anchoredPosition = new Vector2(12f + i * 59f, 0f);
                        rt.sizeDelta = new Vector2(52f, 24f);
                        barImg = barGo.GetComponent<Image>();
                    }
                    else
                    {
                        barImg = child.GetComponent<Image>();
                    }

                    barImg.color = activeBarColor;
                    healthBarSegments[i] = barImg;
                }
            }

            if (screenFadeOverlay == null)
            {
                Transform fadeChild = transform.Find("DeathScreenFadeOverlay");
                if (fadeChild == null)
                {
                    var fadeGo = new GameObject("DeathScreenFadeOverlay", typeof(RectTransform), typeof(Image));
                    fadeGo.transform.SetParent(transform, false);
                    RectTransform fadeRt = fadeGo.GetComponent<RectTransform>();
                    fadeRt.anchorMin = Vector2.zero;
                    fadeRt.anchorMax = Vector2.one;
                    fadeRt.offsetMin = Vector2.zero;
                    fadeRt.offsetMax = Vector2.zero;
                    screenFadeOverlay = fadeGo.GetComponent<Image>();
                }
                else
                {
                    screenFadeOverlay = fadeChild.GetComponent<Image>();
                }

                if (screenFadeOverlay != null)
                {
                    screenFadeOverlay.raycastTarget = false;
                    screenFadeOverlay.color = new Color(0.04f, 0.05f, 0.09f, 0f);
                    screenFadeOverlay.enabled = false;
                }
            }

            if (victoryBannerPanel == null)
            {
                Transform existingVictory = transform.Find("VictoryBannerPanel");
                if (existingVictory != null)
                {
                    victoryBannerPanel = existingVictory.gameObject;
                }
                else
                {
                    BuildFallbackVictoryPanel();
                }
            }
        }

        private void BuildFallbackVictoryPanel()
        {
            Font uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (uiFont == null) uiFont = Resources.GetBuiltinResource<Font>("Arial.ttf");

            victoryBannerPanel = BuildVictoryPanelHierarchy(
                transform,
                uiFont,
                panelFrameSprite: null,
                emeraldBtnSprite: null,
                slateBtnSprite: null,
                hoverBtnSprite: null,
                out victoryPlayAgainButton,
                out victoryMainMenuButton);
            victoryBannerPanel.SetActive(false);
        }

        public static GameObject BuildVictoryPanelHierarchy(
            Transform canvasTransform,
            Font uiFont,
            Sprite panelFrameSprite,
            Sprite emeraldBtnSprite,
            Sprite slateBtnSprite,
            Sprite hoverBtnSprite,
            out Button playAgainBtn,
            out Button mainMenuBtn,
            string titleLabel = "LEVEL COMPLETE",
            string summaryLabel = "MONOLITH PORTAL REACHED\nALL 4 AREAS CONQUERED",
            string primaryButtonLabel = "PLAY AGAIN")
        {
            if (uiFont != null && uiFont.material != null && uiFont.material.mainTexture != null)
            {
                uiFont.material.mainTexture.filterMode = FilterMode.Point;
            }

            var overlayGo = new GameObject("VictoryBannerPanel");
            overlayGo.transform.SetParent(canvasTransform, false);
            var overlayRt = overlayGo.AddComponent<RectTransform>();
            overlayRt.anchorMin = Vector2.zero;
            overlayRt.anchorMax = Vector2.one;
            overlayRt.offsetMin = Vector2.zero;
            overlayRt.offsetMax = Vector2.zero;
            var overlayImg = overlayGo.AddComponent<Image>();
            overlayImg.color = new Color32(0x0B, 0x0F, 0x19, 0xD8);

            var cardGo = new GameObject("Victory_Card");
            cardGo.transform.SetParent(overlayGo.transform, false);
            var cardRt = cardGo.AddComponent<RectTransform>();
            cardRt.anchorMin = new Vector2(0.5f, 0.5f);
            cardRt.anchorMax = new Vector2(0.5f, 0.5f);
            cardRt.pivot = new Vector2(0.5f, 0.5f);
            cardRt.sizeDelta = panelFrameSprite != null ? new Vector2(440f, 520f) : new Vector2(460f, 420f);
            var cardImg = cardGo.AddComponent<Image>();
            if (panelFrameSprite != null)
            {
                cardImg.sprite = panelFrameSprite;
                cardImg.color = Color.white;
            }
            else
            {
                cardImg.color = new Color32(0x1E, 0x29, 0x3B, 0xF8);
            }

            var titleGo = new GameObject("Victory_Title");
            titleGo.transform.SetParent(cardGo.transform, false);
            var titleRt = titleGo.AddComponent<RectTransform>();
            titleRt.anchorMin = new Vector2(0.5f, 1f);
            titleRt.anchorMax = new Vector2(0.5f, 1f);
            titleRt.pivot = new Vector2(0.5f, 1f);
            titleRt.anchoredPosition = new Vector2(0f, -44f);
            titleRt.sizeDelta = new Vector2(410f, 60f);
            var titleTxt = titleGo.AddComponent<Text>();
            titleTxt.font = uiFont;
            titleTxt.fontSize = 40;
            titleTxt.fontStyle = FontStyle.Normal;
            titleTxt.alignment = TextAnchor.MiddleCenter;
            titleTxt.color = new Color32(0x22, 0xD3, 0xEE, 0xFF);
            titleTxt.text = titleLabel;

            var summaryGo = new GameObject("Victory_Summary");
            summaryGo.transform.SetParent(cardGo.transform, false);
            var summaryRt = summaryGo.AddComponent<RectTransform>();
            summaryRt.anchorMin = new Vector2(0.5f, 1f);
            summaryRt.anchorMax = new Vector2(0.5f, 1f);
            summaryRt.pivot = new Vector2(0.5f, 1f);
            summaryRt.anchoredPosition = new Vector2(0f, -118f);
            summaryRt.sizeDelta = new Vector2(380f, 84f);
            var summaryTxt = summaryGo.AddComponent<Text>();
            summaryTxt.font = uiFont;
            summaryTxt.fontSize = 22;
            summaryTxt.fontStyle = FontStyle.Normal;
            summaryTxt.alignment = TextAnchor.MiddleCenter;
            summaryTxt.color = new Color32(0xE2, 0xE8, 0xF0, 0xFF);
            summaryTxt.text = summaryLabel;

            playAgainBtn = Bouncebound.UI.PauseMenuController.CreateFlatMenuButton(
                cardGo.transform,
                "PlayAgainButton",
                primaryButtonLabel,
                new Vector2(0f, -20f),
                new Color32(0x10, 0xB9, 0x81, 0xFF),
                uiFont,
                emeraldBtnSprite,
                hoverBtnSprite);

            mainMenuBtn = Bouncebound.UI.PauseMenuController.CreateFlatMenuButton(
                cardGo.transform,
                "MainMenuButton",
                "MAIN MENU",
                new Vector2(0f, -118f),
                new Color32(0x33, 0x41, 0x55, 0xFF),
                uiFont,
                slateBtnSprite,
                hoverBtnSprite);

            return overlayGo;
        }
    }
}
