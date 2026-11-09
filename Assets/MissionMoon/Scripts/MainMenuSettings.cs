using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace MissionMoon
{
    public sealed class MainMenuSettings : MonoBehaviour
    {
        [SerializeField] GameObject dialog;
        [SerializeField] CanvasGroup menuButtons;
        [SerializeField] Button openButton;
        [SerializeField] Button closeButton;
        [SerializeField] Slider volumeSlider;
        [SerializeField] Slider brightnessSlider;
        [SerializeField] TMP_Text volumeValue;
        [SerializeField] TMP_Text brightnessValue;
        [SerializeField] Button[] qualityButtons;
        [SerializeField] GameObject[] qualityMarkers;

        void Awake()
        {
            openButton.onClick.AddListener(Open);
            closeButton.onClick.AddListener(Close);
            volumeSlider.onValueChanged.AddListener(ChangeVolume);
            brightnessSlider.onValueChanged.AddListener(ChangeBrightness);

            for (int i = 0; i < qualityButtons.Length; i++)
            {
                int quality = i;
                qualityButtons[i].onClick.AddListener(() => ChangeQuality(quality));
            }
        }

        void Update()
        {
            if (dialog.activeSelf && Keyboard.current?.escapeKey.wasPressedThisFrame == true)
                Close();
        }

        void Open()
        {
            var settings = GamePreferences.Instance;
            volumeSlider.SetValueWithoutNotify(Mathf.RoundToInt(settings.VolumeLevel * 100));
            brightnessSlider.SetValueWithoutNotify(Mathf.RoundToInt(settings.Brightness * 100));
            volumeValue.text = $"{volumeSlider.value:0}%";
            brightnessValue.text = $"{brightnessSlider.value:0}%";
            UpdateQualityMarkers(settings.Quality);

            menuButtons.interactable = false;
            menuButtons.blocksRaycasts = false;
            dialog.SetActive(true);
            EventSystem.current?.SetSelectedGameObject(volumeSlider.gameObject);
        }

        void Close()
        {
            dialog.SetActive(false);
            menuButtons.interactable = true;
            menuButtons.blocksRaycasts = true;
            EventSystem.current?.SetSelectedGameObject(openButton.gameObject);
            PlayerPrefs.Save();
        }

        void ChangeVolume(float value)
        {
            GamePreferences.Instance.SetVolume(value / 100f);
            volumeValue.text = $"{value:0}%";
        }

        void ChangeBrightness(float value)
        {
            GamePreferences.Instance.SetBrightness(value / 100f);
            brightnessValue.text = $"{value:0}%";
        }

        void ChangeQuality(int quality)
        {
            GamePreferences.Instance.SetQuality(quality);
            UpdateQualityMarkers(quality);
        }

        void UpdateQualityMarkers(int quality)
        {
            for (int i = 0; i < qualityMarkers.Length; i++)
                qualityMarkers[i].SetActive(i == quality);
        }
    }
}
