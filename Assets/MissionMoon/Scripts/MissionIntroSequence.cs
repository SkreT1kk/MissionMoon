using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace MissionMoon
{
    /// <summary>Loads the surface behind the flight terminal, then drives the voiced crash and recovery.</summary>
    [DefaultExecutionOrder(300)]
    public sealed class MissionIntroSequence : MonoBehaviour
    {
        public static MissionIntroSequence Current { get; private set; }
        public static bool Running => Current;
        enum Phase { Preflight, Flight, Impact, Recovery, Closing, GameFade, Returning }
        struct Line
        {
            public bool computer;
            public int number;
            public string text;
            public float from, to;
            public Line(bool onboard, int clip, string words, float first = 0, float last = 0)
            { computer = onboard; number = clip; text = words; from = first; to = last; }
        }
        static readonly Line[] Dialogue = {
            new(true, 1, "Работы завершены. Возвращение на Землю подтверждено."),
            new(false, 1, "Наконец-то. На сегодня хватит."),
            new(true, 2, "Расчётное время до орбитального узла — четыре минуты."),
            new(false, 2, "Четыре минуты без новых заявок. Договорились?"),
            new(true, 3, "Падение давления. Основная тяга снижается.", 0, 2.4f),
            new(false, 3, "Только что всё было в норме.", 2.4f, 3.2f),
            new(true, 4, "Утечка топлива. Продолжение полёта невозможно. Выбираю место аварийной посадки.", 3.2f, 7),
            new(false, 4, "До площадки дотянем?", 7, 8.2f),
            new(true, 5, "Нет.", 8.2f, 8.3f),
            new(false, 5, "Тогда держи нас ровно.", 8.3f, 9),
            new(true, 6, "Приготовьтесь к удару.", 9, 9.95f),
            new(true, 7, "Пилот, ответьте.", 14.4f, 15.2f),
            new(false, 6, "Здесь я… Сколько у нас воздуха?", 15.2f, 16.1f),
            new(true, 8, "Меньше, чем потребуется для ожидания помощи.", 16.1f, 17.4f),
            new(false, 7, "Значит, ждать не будем.", 17.4f, 18)
        };

        MissionIntroAudio bank;
        MissionIntroPresentation presentation;
        AudioSource voice;
        AsyncOperation loading;
        MoonCrashDirector director;
        PauseMenu gamePause;
        Phase phase;
        int sceneIndex, lineIndex;
        float lineClock, lineDuration, lineGap, phaseClock;
        bool worldReady, skipRequested, returning, gameplayEntered, returnCompleted;
        bool[] authoredCaptionState;
        internal int CurrentLine => lineIndex;
        internal bool WorldReady => worldReady;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Current = null;

        public static void Begin(int targetScene)
        {
            if (Current) return;
            var go = new GameObject("Voiced flight introduction");
            var sequence = go.AddComponent<MissionIntroSequence>();
            sequence.Initialize(targetScene);
        }

        void Initialize(int targetScene)
        {
            Current = this;
            DontDestroyOnLoad(gameObject);
            sceneIndex = targetScene;
            bank = Resources.Load<MissionIntroAudio>("MissionIntro");
            if (!bank)
            {
                Current = null; Destroy(gameObject);
                SceneManager.LoadScene(targetScene);
                return;
            }
            // A restart can originate from the game's pause menu, rather than the main menu.
            var oldDirector = FindAnyObjectByType<MoonCrashDirector>();
            if (oldDirector)
            {
                oldDirector.enabled = false;
                var checkpoint = oldDirector.GetComponent<MissionCheckpoint>();
                if (checkpoint) { checkpoint.StopAllCoroutines(); checkpoint.enabled = false; }
                var oldPause = FindAnyObjectByType<PauseMenu>();
                if (oldPause) oldPause.enabled = false;
                oldDirector.engineAudio.Stop(); oldDirector.alarmAudio.Stop(); oldDirector.impactAudio.Stop();
            }
            Time.timeScale = 1; AudioListener.pause = false;
            Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false;
            foreach (var clip in bank.pilot) if (clip) clip.LoadAudioData();
            foreach (var clip in bank.computer) if (clip) clip.LoadAudioData();
            voice = gameObject.AddComponent<AudioSource>();
            voice.playOnAwake = false; voice.loop = false; voice.spatialBlend = 0;
            voice.volume = .95f; voice.pitch = 1; voice.priority = 0;
            presentation = gameObject.AddComponent<MissionIntroPresentation>();
            presentation.Build(Resources.Load<TMPro.TMP_FontAsset>("MissionTypeface"));
            phase = Phase.Preflight;
            SetLine(0);
            SceneManager.sceneLoaded += SceneLoaded;
            loading = SceneManager.LoadSceneAsync(targetScene);
            if (loading == null) ReturnToMenu();
        }

        void SceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.buildIndex == sceneIndex) StartCoroutine(BindWorld());
        }

        IEnumerator BindWorld()
        {
            // Let the director, inventory and checkpoint finish their normal initialization.
            yield return null;
            if (returning) { FinishReturn(); yield break; }
            director = FindAnyObjectByType<MoonCrashDirector>();
            if (!director) { ReturnToMenu(); yield break; }
            director.PrepareNarratedIntro();
            gamePause = FindAnyObjectByType<PauseMenu>();
            if (gamePause) gamePause.enabled = false;
            var captions = new[]{ director.chapter, director.status, director.hint, director.subtitle };
            authoredCaptionState = new bool[captions.Length];
            for (int i = 0; i < captions.Length; i++)
            { authoredCaptionState[i] = captions[i].gameObject.activeSelf; captions[i].gameObject.SetActive(false); }
            worldReady = true;
            presentation.SetLoading(1);
            if (skipRequested) EnterGameplay();
        }

        void Update()
        {
            if (returning)
            {
                if (loading == null || loading.isDone) FinishReturn();
                return;
            }
            var keys = Application.isFocused ? Keyboard.current : null;
            if (keys?.spaceKey.wasPressedThisFrame == true) Skip();
            Advance(Time.deltaTime);
        }

        internal void Advance(float seconds)
        {
            if (returning || !presentation) return;
            float dt = Mathf.Max(0, seconds);
            presentation.SetLoading(worldReady ? 1 : loading == null ? 0 : Mathf.Clamp01(loading.progress / .9f));
            if (skipRequested && !gameplayEntered)
            {
                if (worldReady) EnterGameplay();
                return;
            }
            if (phase == Phase.GameFade)
            {
                phaseClock += dt;
                presentation.SetFade(1 - Mathf.SmoothStep(0, 1, phaseClock / .6f));
                if (phaseClock >= .6f) Finish();
                return;
            }
            if (phase == Phase.Closing)
            {
                phaseClock += dt;
                presentation.SetFade(Mathf.SmoothStep(0, 1, phaseClock / .4f));
                if (phaseClock >= .4f) EnterGameplay();
                return;
            }
            if (phase == Phase.Impact)
            {
                phaseClock += dt;
                director.TickNarratedIntro(Mathf.Min(14.4f, 10 + phaseClock));
                if (phaseClock >= 4.4f)
                {
                    phase = Phase.Recovery;
                    director.engineAudio.Stop(); director.alarmAudio.Stop();
                    presentation.SetTerminal(true, true);
                    SetLine(11);
                }
                return;
            }
            lineClock += dt;
            presentation.Reveal(dt, Mathf.Clamp01(lineClock / Mathf.Max(.15f, lineDuration * .88f)));
            var line = Dialogue[lineIndex];
            if (phase == Phase.Flight || phase == Phase.Recovery)
                director.TickNarratedIntro(Mathf.Lerp(line.from, line.to, Mathf.Clamp01(lineClock / (lineDuration + lineGap))));
            if (lineClock < lineDuration + lineGap) return;
            if (lineIndex == 3)
            {
                if (!worldReady) return;
                phase = Phase.Flight;
                presentation.SetTerminal(false, false);
                director.engineAudio.Play(); director.alarmAudio.Play();
                SetLine(4);
            }
            else if (lineIndex == 10)
            {
                phase = Phase.Impact; phaseClock = 0;
                voice.Stop(); presentation.HideSpeech();
                director.TickNarratedIntro(10);
            }
            else if (lineIndex == Dialogue.Length - 1)
            {
                phase = Phase.Closing; phaseClock = 0; voice.Stop();
            }
            else SetLine(lineIndex + 1);
        }

        void SetLine(int index)
        {
            lineIndex = index; lineClock = 0;
            var line = Dialogue[index];
            var clip = bank.Clip(line.computer, line.number);
            float offset = clip ? Mathf.Clamp(bank.StartOffset(line.computer, line.number), 0, Mathf.Max(0, clip.length - .1f)) : 0;
            lineDuration = clip ? clip.length - offset : Mathf.Max(1, line.text.Length / 16f);
            lineGap = index == 8 ? .65f : index == 10 ? .12f : line.computer ? .35f : .4f;
            voice.Stop(); voice.clip = clip;
            if (clip) { voice.time = offset; voice.Play(); }
            presentation.SetSpeech(line.computer, line.text);
            presentation.SetTerminalStage(index);
        }

        public void Skip()
        {
            if (returning || gameplayEntered) return;
            skipRequested = true;
            voice.Stop(); presentation.SetFade(1);
            if (worldReady) EnterGameplay();
        }

        void EnterGameplay()
        {
            if (gameplayEntered || !worldReady) return;
            gameplayEntered = true;
            voice.Stop();
            RestoreCaptions();
            director.FinishNarratedIntro();
            director.enabled = false;
            director.dust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            presentation.HideTerminalAndSpeech(); presentation.SetFade(1);
            phase = Phase.GameFade; phaseClock = 0;
        }

        void RestoreCaptions()
        {
            if (!director || authoredCaptionState == null) return;
            var captions = new[]{ director.chapter, director.status, director.hint, director.subtitle };
            for (int i = 0; i < captions.Length; i++) captions[i].gameObject.SetActive(authoredCaptionState[i]);
            authoredCaptionState = null;
        }

        void Finish()
        {
            if (director) { director.enabled = true; director.RecaptureCursor(); }
            if (gamePause) gamePause.enabled = true;
            Current = null;
            Destroy(gameObject);
        }

        public void ReturnToMenu()
        {
            if (returning) return;
            returning = true; phase = Phase.Returning;
            voice.Stop(); presentation.SetFade(1);
            MissionCheckpoint.CancelPendingFreshStart();
            if (loading == null || loading.isDone) FinishReturn();
        }

        void FinishReturn()
        {
            if (returnCompleted) return;
            returnCompleted = true;
            Time.timeScale = 1; AudioListener.pause = false;
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
            Current = null;
            SceneManager.sceneLoaded -= SceneLoaded;
            SceneManager.LoadScene("Main Menu");
            Destroy(gameObject);
        }

        void OnDestroy()
        {
            SceneManager.sceneLoaded -= SceneLoaded;
            if (Current == this) Current = null;
        }
    }
}
