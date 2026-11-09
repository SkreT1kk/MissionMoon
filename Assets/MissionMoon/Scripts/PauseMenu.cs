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
        [SerializeField] Button openButton;
        [SerializeField] Button closeButton;
        [SerializeField] Button mainMenuButton;
        [SerializeField] Button restartButton;
        [SerializeField] Slider volumeSlider;
        [SerializeField] TMP_Text volumeValue;
        [SerializeField] FirstPersonPlayer player;

        static PauseMenu instance;
        bool paused;
        bool pointerMode;
        bool loading;
        int inputBlockedFrame = -1;
        float previousTimeScale;
        bool previousAudioPause;
        CursorLockMode previousCursorLock;
        bool previousCursorVisible;

        internal static bool IsPaused => instance && instance.paused;
        internal static bool BlocksGameplayInput => instance &&
            (instance.paused || instance.pointerMode || instance.loading || instance.inputBlockedFrame == Time.frameCount);

        void Awake()
        {
            instance = this;
            openButton.onClick.AddListener(Open);
            closeButton.onClick.AddListener(Resume);
            mainMenuButton.onClick.AddListener(ReturnToMenu);
            restartButton.onClick.AddListener(Restart);
            volumeSlider.onValueChanged.AddListener(ChangeVolume);
        }

        void Update()
        {
            if (loading || !Application.isFocused) return;
            var keyboard = Keyboard.current;
            if (keyboard?.escapeKey.wasPressedThisFrame == true)
            {
                if (paused) Resume();
                else Open();
                return;
            }

            if (paused) return;
            bool altHeld = keyboard != null && (keyboard.leftAltKey.isPressed || keyboard.rightAltKey.isPressed);
            if (altHeld && !pointerMode && Cursor.lockState == CursorLockMode.Locked)
            {
                RememberCursor();
                pointerMode = true;
                ShowCursor();
            }
            else if (pointerMode && !altHeld)
            {
                pointerMode = false;
                inputBlockedFrame = Time.frameCount;
                RestoreCursor();
            }
        }

        void OnApplicationFocus(bool focused)
        {
            if (focused || !pointerMode) return;
            pointerMode = false;
            RestoreCursor();
        }

        void Open()
        {
            if (paused || loading) return;
            if (!pointerMode) RememberCursor();
            pointerMode = false;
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
            openButton.gameObject.SetActive(false);
            dialog.SetActive(true);
            EventSystem.current?.SetSelectedGameObject(volumeSlider.gameObject);
        }

        void Resume()
        {
            if (!paused || loading) return;
            EndPause();
            RestoreCursor();
            dialog.SetActive(false);
            openButton.gameObject.SetActive(true);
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
            int index = gameObject.scene.buildIndex;
            if (PrepareSceneChange(index)) MissionCheckpoint.RestartFromBeginning(index);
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

        void RememberCursor()
        {
            previousCursorLock = Cursor.lockState;
            previousCursorVisible = Cursor.visible;
        }

        static void ShowCursor()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        void RestoreCursor()
        {
            if (!Application.isFocused)
            {
                ShowCursor();
                return;
            }
            Cursor.lockState = previousCursorLock;
            Cursor.visible = previousCursorVisible;
        }

        void OnDisable()
        {
            if (paused)
            {
                EndPause();
                RestoreCursor();
                dialog.SetActive(false);
                openButton.gameObject.SetActive(true);
                PlayerPrefs.Save();
            }
            if (pointerMode)
            {
                pointerMode = false;
                RestoreCursor();
            }
        }

        void OnDestroy()
        {
            if (instance == this) instance = null;
        }
    }
}
