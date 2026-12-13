using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
#endif

namespace Bouncebound.UI
{
    /// <summary>
    /// Main Menu controller for "Bounce Bound":
    /// - Title / Logo ("Bounce Bound")
    /// - Play -> Opens optional Tutorial confirmation modal ("Do you want to start tutorial?"):
    ///     * YES -> Loads Tutorial_Level
    ///     * NO  -> Loads Level_01_Main
    /// - Settings (Master Volume slider controlling AudioListener.volume + PlayerPrefs)
    /// - Quit (exits application / stops Play Mode in Editor)
    /// </summary>
    public class MainMenuController : MonoBehaviour
    {
        public const string VolumePrefKey = "Bouncebound_MasterVolume";
        public const string TutorialSceneName = "Tutorial_Level";
        public const string FirstLevelSceneName = "Level_01_Main";

        [Header("Scene Navigation")]
        [SerializeField] private string tutorialSceneName = TutorialSceneName;
        [SerializeField] private string gameplaySceneName = FirstLevelSceneName;

        [Header("Panels")]
        [SerializeField] private GameObject mainPanel;
        [SerializeField] private GameObject settingsPanel;
        [SerializeField] private GameObject tutorialPromptPanel;

        [Header("Buttons")]
        [SerializeField] private Button playButton;
        [SerializeField] private Button settingsButton;
        [SerializeField] private Button quitButton;
        [SerializeField] private Button settingsBackButton;
        [SerializeField] private Button tutorialYesButton;
        [SerializeField] private Button tutorialNoButton;

        [Header("Audio Settings UI")]
        [SerializeField] private Slider volumeSlider;
        [SerializeField] private Text volumeValueText;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void ApplySavedVolumeOnBoot()
        {
            float saved = PlayerPrefs.GetFloat(VolumePrefKey, 1.0f);
            AudioListener.volume = Mathf.Clamp01(saved);
        }

        private void Awake()
        {
            Time.timeScale = 1f;
            EnsureEventSystemExists();

            if (volumeValueText != null && volumeValueText.font != null &&
                volumeValueText.font.material != null && volumeValueText.font.material.mainTexture != null)
            {
                volumeValueText.font.material.mainTexture.filterMode = FilterMode.Point;
            }

            float savedVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(VolumePrefKey, 1.0f));
            AudioListener.volume = savedVolume;

            ResolveMissingButtonReferences();
            WireButtons();

            if (volumeSlider != null)
            {
                volumeSlider.minValue = 0f;
                volumeSlider.maxValue = 1f;
                volumeSlider.SetValueWithoutNotify(savedVolume);
                volumeSlider.onValueChanged.RemoveListener(OnVolumeChanged);
                volumeSlider.onValueChanged.AddListener(OnVolumeChanged);
            }

            UpdateVolumeLabel(savedVolume);
            ShowMainPanel();
        }

        private void Update()
        {
            // Allow Escape to close Tutorial Prompt or Settings Panel cleanly back to Main Panel
#if ENABLE_INPUT_SYSTEM
            bool escPressed = Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
            bool escPressed = Input.GetKeyDown(KeyCode.Escape);
#else
            bool escPressed = false;
#endif
            if (escPressed)
            {
                if ((tutorialPromptPanel != null && tutorialPromptPanel.activeSelf) ||
                    (settingsPanel != null && settingsPanel.activeSelf))
                {
                    ShowMainPanel();
                }
            }
        }

        private void ResolveMissingButtonReferences()
        {
            if (tutorialPromptPanel == null)
            {
                Transform tp = transform.Find("TutorialPromptPanel");
                if (tp != null) tutorialPromptPanel = tp.gameObject;
            }

            if (playButton == null)
            {
                Transform t = transform.Find("Main_Panel/PlayButton");
                if (t != null) playButton = t.GetComponent<Button>();
            }
            if (settingsButton == null)
            {
                Transform t = transform.Find("Main_Panel/SettingsButton");
                if (t != null) settingsButton = t.GetComponent<Button>();
            }
            if (quitButton == null)
            {
                Transform t = transform.Find("Main_Panel/QuitButton");
                if (t != null) quitButton = t.GetComponent<Button>();
            }
            if (settingsBackButton == null)
            {
                Transform t = transform.Find("Settings_Panel/BackButton");
                if (t != null) settingsBackButton = t.GetComponent<Button>();
            }
            if (tutorialYesButton == null)
            {
                Transform t = transform.Find("TutorialPromptPanel/TutorialPrompt_Card/TutorialYesButton");
                if (t != null) tutorialYesButton = t.GetComponent<Button>();
            }
            if (tutorialNoButton == null)
            {
                Transform t = transform.Find("TutorialPromptPanel/TutorialPrompt_Card/TutorialNoButton");
                if (t != null) tutorialNoButton = t.GetComponent<Button>();
            }
        }

        private void WireButtons()
        {
            if (playButton != null)
            {
                playButton.onClick.RemoveAllListeners();
                playButton.onClick.AddListener(OnPlayClicked);
            }

            if (settingsButton != null)
            {
                settingsButton.onClick.RemoveAllListeners();
                settingsButton.onClick.AddListener(OnSettingsClicked);
            }

            if (quitButton != null)
            {
                quitButton.onClick.RemoveAllListeners();
                quitButton.onClick.AddListener(OnQuitClicked);
            }

            if (settingsBackButton != null)
            {
                settingsBackButton.onClick.RemoveAllListeners();
                settingsBackButton.onClick.AddListener(ShowMainPanel);
            }

            if (tutorialYesButton != null)
            {
                tutorialYesButton.onClick.RemoveAllListeners();
                tutorialYesButton.onClick.AddListener(OnTutorialYesClicked);
            }

            if (tutorialNoButton != null)
            {
                tutorialNoButton.onClick.RemoveAllListeners();
                tutorialNoButton.onClick.AddListener(OnTutorialNoClicked);
            }
        }

        public void BindUI(
            GameObject mainMenuPanel,
            GameObject settingsMenuPanel,
            Slider masterVolumeSlider,
            Text masterVolumeText,
            Button playBtn,
            Button settingsBtn,
            Button quitBtn,
            Button settingsBackBtn,
            GameObject tutorialModalPanel = null,
            Button tutYesBtn = null,
            Button tutNoBtn = null)
        {
            mainPanel = mainMenuPanel;
            settingsPanel = settingsMenuPanel;
            tutorialPromptPanel = tutorialModalPanel;
            volumeSlider = masterVolumeSlider;
            volumeValueText = masterVolumeText;
            playButton = playBtn;
            settingsButton = settingsBtn;
            quitButton = quitBtn;
            settingsBackButton = settingsBackBtn;
            tutorialYesButton = tutYesBtn;
            tutorialNoButton = tutNoBtn;

            WireButtons();

            if (volumeSlider != null)
            {
                volumeSlider.onValueChanged.RemoveAllListeners();
                volumeSlider.onValueChanged.AddListener(OnVolumeChanged);
            }
        }

        public void OnPlayClicked()
        {
            if (tutorialPromptPanel != null)
            {
                if (settingsPanel != null) settingsPanel.SetActive(false);
                tutorialPromptPanel.transform.SetAsLastSibling();
                tutorialPromptPanel.SetActive(true);
                return;
            }

            OnTutorialNoClicked();
        }

        public void OnTutorialYesClicked()
        {
            Time.timeScale = 1f;
            string targetScene = string.IsNullOrWhiteSpace(tutorialSceneName) ? TutorialSceneName : tutorialSceneName;
            SceneManager.LoadScene(targetScene);
        }

        public void OnTutorialNoClicked()
        {
            Time.timeScale = 1f;
            string targetScene = string.IsNullOrWhiteSpace(gameplaySceneName) ? FirstLevelSceneName : gameplaySceneName;
            SceneManager.LoadScene(targetScene);
        }

        public void OnSettingsClicked()
        {
            if (tutorialPromptPanel != null) tutorialPromptPanel.SetActive(false);
            if (mainPanel != null) mainPanel.SetActive(false);
            if (settingsPanel != null) settingsPanel.SetActive(true);

            float vol = Mathf.Clamp01(PlayerPrefs.GetFloat(VolumePrefKey, AudioListener.volume));
            if (volumeSlider != null)
            {
                volumeSlider.SetValueWithoutNotify(vol);
            }

            UpdateVolumeLabel(vol);
        }

        public void ShowMainPanel()
        {
            if (mainPanel != null) mainPanel.SetActive(true);
            if (settingsPanel != null) settingsPanel.SetActive(false);
            if (tutorialPromptPanel != null) tutorialPromptPanel.SetActive(false);
        }

        public void OnVolumeChanged(float value)
        {
            float clamped = Mathf.Clamp01(value);
            AudioListener.volume = clamped;
            PlayerPrefs.SetFloat(VolumePrefKey, clamped);
            PlayerPrefs.Save();
            UpdateVolumeLabel(clamped);
        }

        public void OnQuitClicked()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void UpdateVolumeLabel(float value)
        {
            if (volumeValueText != null)
            {
                volumeValueText.text = $"{Mathf.RoundToInt(value * 100f)}%";
            }
        }

        public static void EnsureEventSystemExists()
        {
            if (FindFirstObjectByType<UnityEngine.EventSystems.EventSystem>() != null)
            {
                return;
            }

            var esGo = new GameObject("EventSystem");
            esGo.AddComponent<UnityEngine.EventSystems.EventSystem>();
#if ENABLE_INPUT_SYSTEM
            esGo.AddComponent<InputSystemUIInputModule>();
#else
            esGo.AddComponent<UnityEngine.EventSystems.StandaloneInputModule>();
#endif
        }
    }
}
