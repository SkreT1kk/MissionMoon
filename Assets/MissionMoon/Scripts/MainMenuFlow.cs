using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MissionMoon
{
    public sealed class MainMenuFlow : MonoBehaviour
    {
        [SerializeField] UnityEngine.UI.Button newGameButton;
        [SerializeField] UnityEngine.UI.Button savesButton;
        [SerializeField] UnityEngine.UI.Button quitButton;
        [SerializeField] TMP_Text notice;
        TMP_Text savesLabel;
        CanvasGroup savesOpacity;
        Color availableTextColor;
        bool loading;

        void Awake()
        {
            newGameButton.GetComponentInChildren<TMP_Text>(true).text = "Новая игра";
            savesLabel = savesButton.GetComponentInChildren<TMP_Text>(true);
            savesOpacity = savesButton.GetComponent<CanvasGroup>();
            if (!savesOpacity) savesOpacity = savesButton.gameObject.AddComponent<CanvasGroup>();
            availableTextColor = savesLabel.color;
            var colors = savesButton.colors;
            colors.disabledColor = new Color(.40f, .43f, .45f, .65f);
            savesButton.colors = colors;
            newGameButton.onClick.AddListener(StartNewGame);
            savesButton.onClick.AddListener(ContinueGame);
            quitButton.onClick.AddListener(QuitGame);
            Time.timeScale = 1;
            AudioListener.pause = false;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            RefreshSaves();
        }

        void OnApplicationFocus(bool focused)
        {
            if (focused && savesLabel && !loading) RefreshSaves();
        }

        void RefreshSaves()
        {
            bool available = !loading && MissionCheckpoint.TryGetResumeScene(out _);
            savesButton.interactable = available;
            // The existing button Animator owns graphic colors; group opacity survives its states.
            savesOpacity.alpha = available ? 1 : .4f;
            savesLabel.color = available ? availableTextColor : new Color32(119, 128, 132, 255);
        }

        public void StartNewGame()
        {
            if (loading) return;
            int index = SceneUtility.GetBuildIndexByScenePath(MissionCheckpoint.MissionScenePath);
            if (index < 0) { ShowError("Сцена игры недоступна"); return; }
            try { MissionCheckpoint.ClearSavedGame(); }
            catch (System.Exception) { ShowError("Не удалось начать новую игру"); return; }
            PrepareLoad();
            MissionCheckpoint.RestartFromBeginning(index);
        }

        public void ContinueGame()
        {
            if (loading) return;
            if (!MissionCheckpoint.TryGetResumeScene(out int index)) { RefreshSaves(); return; }
            PrepareLoad();
            SceneManager.LoadScene(index);
        }

        void PrepareLoad()
        {
            loading = true;
            newGameButton.interactable = savesButton.interactable = quitButton.interactable = false;
            Time.timeScale = 1;
            AudioListener.pause = false;
        }

        void ShowError(string message)
        {
            if (notice) { notice.text = message; notice.gameObject.SetActive(true); }
            RefreshSaves();
        }

        public void QuitGame()
        {
            if (loading) return;
            PlayerPrefs.Save();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
