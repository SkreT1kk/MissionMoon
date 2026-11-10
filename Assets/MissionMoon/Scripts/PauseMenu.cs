using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MissionMoon
{
    [DefaultExecutionOrder(-100)]
    public sealed class PauseMenu : MonoBehaviour
    {
        const string MenuScenePath = "Assets/MissionMoon/Scenes/Main Menu.unity";

        [SerializeField] GameObject dialog;
        [SerializeField] Button closeButton;
        [SerializeField] Button mainMenuButton;
        [SerializeField] Button restartButton;
        [SerializeField] Slider volumeSlider;
        [SerializeField] TMP_Text volumeValue;
        [SerializeField] FirstPersonPlayer player;
        Button continueButton;
        const float ContinueButtonSpacing = 59;

        static PauseMenu instance;
        bool paused;
        bool defeated;
        bool loading;
        int inputBlockedFrame = -1;
        float previousTimeScale;
        bool previousAudioPause;

        internal static bool IsPaused => instance && instance.paused;
        internal static bool ShowDefeat(string reason)
        {
            if (!instance) return false;
            instance.PresentDefeat(reason);
            return true;
        }
        internal static bool BlocksGameplayInput => instance &&
            (instance.paused || instance.loading || instance.inputBlockedFrame == Time.frameCount);

        void Awake()
        {
            instance = this;
            BuildContinueButton();
            closeButton.onClick.AddListener(Resume);
            mainMenuButton.onClick.AddListener(ReturnToMenu);
            restartButton.onClick.AddListener(Restart);
            volumeSlider.onValueChanged.AddListener(ChangeVolume);
        }

        void BuildContinueButton()
        {
            continueButton = Instantiate(mainMenuButton, mainMenuButton.transform.parent);
            continueButton.name = "Continue";
            continueButton.transform.SetSiblingIndex(mainMenuButton.transform.GetSiblingIndex());
            continueButton.GetComponentInChildren<TMP_Text>(true).text = "Продолжить";
            continueButton.onClick = new Button.ButtonClickedEvent();
            continueButton.onClick.AddListener(Resume);
            ShiftButton(mainMenuButton, -ContinueButtonSpacing);
            ShiftButton(restartButton, -ContinueButtonSpacing);
            ResizePanel(ContinueButtonSpacing);
        }

        static void ShiftButton(Button button, float offset)
        {
            ((RectTransform)button.transform).anchoredPosition += Vector2.up * offset;
        }

        void ResizePanel(float offset)
        {
            var frame = (RectTransform)mainMenuButton.transform.parent.parent;
            frame.sizeDelta += Vector2.up * offset;
            var shadow = frame.parent.Find("Panel Shadow") as RectTransform;
            if (shadow) shadow.sizeDelta += Vector2.up * offset;
        }

        void Update()
        {
            if (loading || defeated || MissionIntroSequence.Running || !Application.isFocused) return;
            var keyboard = Keyboard.current;
            if (keyboard?.escapeKey.wasPressedThisFrame == true)
            {
                if (paused) Resume();
                else Open();
                return;
            }

        }

        void OnApplicationFocus(bool focused)
        {
            if (!isActiveAndEnabled) return;
            if (!focused || paused || defeated || loading) ShowCursor();
            else RestoreGameplayCursor();
        }

        void Open()
        {
            if (paused || loading || defeated || MissionIntroSequence.Running) return;
            previousTimeScale = Time.timeScale;
            previousAudioPause = AudioListener.pause;
            paused = true;
            Time.timeScale = 0;
            AudioListener.pause = true;
            ShowCursor();
            if (player) player.CancelJumpCharge();

            float volume = Mathf.RoundToInt(GamePreferences.Instance.VolumeLevel * 100);
            volumeSlider.SetValueWithoutNotify(volume);
            volumeValue.text = $"{volume:0}%";
            dialog.SetActive(true);
            EventSystem.current?.SetSelectedGameObject(volumeSlider.gameObject);
        }

        void Resume()
        {
            if (!paused || loading || defeated) return;
            EndPause();
            RestoreGameplayCursor();
            dialog.SetActive(false);
            EventSystem.current?.SetSelectedGameObject(null);
            PlayerPrefs.Save();
        }

        void EndPause()
        {
            paused = false;
            inputBlockedFrame = Time.frameCount;
            Time.timeScale = previousTimeScale;
            AudioListener.pause = previousAudioPause;
        }

        void ChangeVolume(float value)
        {
            GamePreferences.Instance.SetVolume(value / 100f);
            volumeValue.text = $"{value:0}%";
        }

        void ReturnToMenu()
        {
            int index = SceneUtility.GetBuildIndexByScenePath(MenuScenePath);
            if (PrepareSceneChange(index)) SceneManager.LoadScene(index);
        }

        void Restart()
        {
            if (defeated)
            {
                bool hasSave = MissionCheckpoint.TryGetResumeScene(out int savedIndex);
                int target = hasSave ? savedIndex : gameObject.scene.buildIndex;
                if (!PrepareSceneChange(target)) return;
                if (hasSave) SceneManager.LoadScene(target);
                else MissionCheckpoint.RestartFromBeginning(target);
                return;
            }
            int index = gameObject.scene.buildIndex;
            if (PrepareSceneChange(index)) MissionCheckpoint.RestartFromBeginning(index);
        }

        void PresentDefeat(string reason)
        {
            if (defeated || loading) return;
            if (!paused) Open();
            defeated = true;
            continueButton.gameObject.SetActive(false);
            ShiftButton(mainMenuButton, ContinueButtonSpacing);
            ShiftButton(restartButton, ContinueButtonSpacing);
            ResizePanel(-ContinueButtonSpacing);
            bool hasSave = MissionCheckpoint.TryGetResumeScene(out _);
            var surface = volumeSlider.transform.parent;
            surface.Find("Title").GetComponent<TMP_Text>().text = "Вы погибли";
            closeButton.gameObject.SetActive(false);
            volumeSlider.gameObject.SetActive(false);
            volumeValue.gameObject.SetActive(false);
            var cause = surface.Find("Volume Label").GetComponent<TMP_Text>();
            cause.text = reason;
            cause.fontSize = 22;
            cause.enableAutoSizing = true; cause.fontSizeMin = 18; cause.fontSizeMax = 22;

            var note = Instantiate(cause, surface);
            note.name = "Recovery note";
            note.text = hasSave ? "Продолжите с последнего сохранённого задания." : "Сохранений пока нет. Можно начать заново.";
            note.fontStyle = FontStyles.Normal;
            note.fontSize = 16; note.enableAutoSizing = false;
            note.color = new Color32(183, 197, 197, 255);
            note.textWrappingMode = TextWrappingModes.Normal;
            note.raycastTarget = false;
            note.rectTransform.anchoredPosition = new Vector2(28, -139);
            note.rectTransform.sizeDelta = new Vector2(440, 42);

            var first = (RectTransform)mainMenuButton.transform;
            var second = (RectTransform)restartButton.transform;
            var firstPosition = first.anchoredPosition;
            first.anchoredPosition = second.anchoredPosition;
            second.anchoredPosition = firstPosition;
            var label = restartButton.GetComponentInChildren<TMP_Text>(true);
            label.text = hasSave ? "Продолжить с сохранения" : "Начать заново";
            label.enableAutoSizing = true; label.fontSizeMin = 18; label.fontSizeMax = 22;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            EventSystem.current?.SetSelectedGameObject(restartButton.gameObject);
        }

        bool PrepareSceneChange(int buildIndex)
        {
            if (loading || buildIndex < 0) return false;
            loading = true;
            if (paused) EndPause();
            ShowCursor();
            PlayerPrefs.Save();
            return true;
        }

        static void ShowCursor()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        void RestoreGameplayCursor()
        {
            var tablet = FindAnyObjectByType<SupplyTablet>();
            if (tablet && tablet.IsOpen)
            {
                ShowCursor();
                return;
            }
            var director = FindAnyObjectByType<MoonCrashDirector>();
            if (director) director.RecaptureCursor();
            else if (player && player.isActiveAndEnabled) player.Capture(true);
            else { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; }
        }

        void OnDisable()
        {
            if (paused)
            {
                EndPause();
                ShowCursor();
                dialog.SetActive(false);
                PlayerPrefs.Save();
            }
        }

        void OnDestroy()
        {
            if (instance == this) instance = null;
        }
    }
}
