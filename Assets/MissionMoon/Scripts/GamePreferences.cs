using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace MissionMoon
{
    public sealed class GamePreferences : MonoBehaviour
    {
        const string VolumeKey = "MissionMoon.Settings.Volume";
        const string QualityKey = "MissionMoon.Settings.Quality";
        const string BrightnessKey = "MissionMoon.Settings.Brightness";

        public static GamePreferences Instance { get; private set; }

        public float VolumeLevel { get; private set; }
        public int Quality { get; private set; }
        public float Brightness { get; private set; }

        float originalVolume;
        RenderPipelineAsset originalQualityPipeline;
        UniversalRenderPipelineAsset basePipeline;
        UniversalRenderPipelineAsset scaledPipeline;
        Volume brightnessVolume;
        VolumeProfile brightnessProfile;
        ColorAdjustments brightnessAdjustment;
        bool refreshExposure;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Initialize()
        {
            new GameObject("Game Preferences").AddComponent<GamePreferences>();
        }

        void Awake()
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
            originalVolume = AudioListener.volume;
            originalQualityPipeline = QualitySettings.renderPipeline;
            basePipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;

            VolumeLevel = Mathf.Clamp01(PlayerPrefs.GetFloat(VolumeKey, originalVolume));
            Quality = Mathf.Clamp(PlayerPrefs.GetInt(QualityKey, 2), 0, 2);
            Brightness = Mathf.Clamp(PlayerPrefs.GetFloat(BrightnessKey, 1f), .5f, 1.5f);
            AudioListener.volume = VolumeLevel;
            ApplyQuality();

            brightnessVolume = gameObject.AddComponent<Volume>();
            brightnessVolume.enabled = false;
            brightnessVolume.isGlobal = true;
            brightnessVolume.priority = 1000;
            brightnessProfile = ScriptableObject.CreateInstance<VolumeProfile>();
            brightnessAdjustment = brightnessProfile.Add<ColorAdjustments>();
            brightnessAdjustment.postExposure.overrideState = true;
            brightnessVolume.sharedProfile = brightnessProfile;

            SceneManager.sceneLoaded += RefreshAfterSceneLoad;
            refreshExposure = true;
        }

        public void SetVolume(float value)
        {
            VolumeLevel = Mathf.Clamp01(value);
            AudioListener.volume = VolumeLevel;
            PlayerPrefs.SetFloat(VolumeKey, VolumeLevel);
        }

        public void SetQuality(int value)
        {
            value = Mathf.Clamp(value, 0, 2);
            if (Quality == value) return;
            Quality = value;
            ApplyQuality();
            PlayerPrefs.SetInt(QualityKey, Quality);
        }

        public void SetBrightness(float value)
        {
            Brightness = Mathf.Clamp(value, .5f, 1.5f);
            refreshExposure = true;
            PlayerPrefs.SetFloat(BrightnessKey, Brightness);
        }

        void ApplyQuality()
        {
            if (!basePipeline) return;
            if (Quality == 2)
            {
                if (scaledPipeline && QualitySettings.renderPipeline == scaledPipeline)
                    QualitySettings.renderPipeline = originalQualityPipeline;
            }
            else
            {
                // Keep the renderer and its features while scaling the cost of the scene.
                if (!scaledPipeline) scaledPipeline = Instantiate(basePipeline);
                scaledPipeline.renderScale = basePipeline.renderScale * (Quality == 0 ? .70f : .85f);
                scaledPipeline.shadowDistance = basePipeline.shadowDistance * (Quality == 0 ? .45f : .72f);
                QualitySettings.renderPipeline = scaledPipeline;
            }
            refreshExposure = true;
        }

        void RefreshAfterSceneLoad(Scene scene, LoadSceneMode mode) => refreshExposure = true;

        void LateUpdate()
        {
            if (!refreshExposure) return;
            var manager = VolumeManager.instance;
            if (!manager.isInitialized) return;
            refreshExposure = false;
            brightnessVolume.enabled = false;
            if (Mathf.Approximately(Brightness, 1f)) return;

            var camera = Camera.main;
            if (!camera || !camera.TryGetComponent<UniversalAdditionalCameraData>(out var cameraData) ||
                !cameraData.renderPostProcessing || (cameraData.volumeLayerMask.value & 1) == 0)
                return;

            // Read the authored exposure with our override disabled.
            var stack = manager.CreateStack();
            manager.Update(stack, cameraData.volumeTrigger ? cameraData.volumeTrigger : camera.transform,
                cameraData.volumeLayerMask);
            var adjustment = stack.GetComponent<ColorAdjustments>();
            float sceneExposure = adjustment != null ? adjustment.postExposure.value : 0;
            manager.DestroyStack(stack);

            brightnessAdjustment.postExposure.value = sceneExposure + Mathf.Log(Brightness, 2);
            brightnessVolume.enabled = true;
        }

        void OnDestroy()
        {
            if (Instance != this) return;
            SceneManager.sceneLoaded -= RefreshAfterSceneLoad;
            if (scaledPipeline && QualitySettings.renderPipeline == scaledPipeline)
                QualitySettings.renderPipeline = originalQualityPipeline;
            AudioListener.volume = originalVolume;
            if (scaledPipeline) Destroy(scaledPipeline);
            if (brightnessAdjustment) Destroy(brightnessAdjustment);
            if (brightnessProfile) Destroy(brightnessProfile);
            Instance = null;
        }
    }
}
