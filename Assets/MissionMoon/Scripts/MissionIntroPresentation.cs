using TMPro;
using UnityEngine;

namespace MissionMoon
{
    public sealed class MissionIntroPresentation : MonoBehaviour
    {
        static readonly Color Green = new Color32(137, 222, 174, 255);
        static readonly Color Muted = new Color32(94, 145, 119, 255);
        static readonly Color Cream = new Color32(246, 239, 221, 255);
        static readonly Color Amber = new Color32(255, 178, 77, 255);
        TMP_FontAsset font;
        Transform canvas;
        GameObject terminal, speech;
        RectTransform speechRect, progressTrack, progressFill;
        TextMeshProUGUI heading, log, systems, nav, speaker, body, footer;
        UnityEngine.UI.Image fade;
        float logClock;
        int currentStage = -1, lastProgress = -1;
        bool recovery;

        public void Build(TMP_FontAsset typeface)
        {
            font = typeface;
            var go = new GameObject("Flight terminal UI", typeof(RectTransform), typeof(Canvas), typeof(UnityEngine.UI.CanvasScaler), typeof(UnityEngine.UI.GraphicRaycaster));
            go.transform.SetParent(transform, false); canvas = go.transform;
            var c = go.GetComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = 90;
            var scale = go.GetComponent<UnityEngine.UI.CanvasScaler>();
            scale.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scale.referenceResolution = new Vector2(1920, 1080); scale.matchWidthOrHeight = .5f;
            terminal = new GameObject("Onboard terminal", typeof(RectTransform));
            Stretch(terminal.GetComponent<RectTransform>(), canvas);
            var bg = Box("Terminal background", terminal.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color32(5, 14, 12, 255));
            bg.raycastTarget = true;
            var screen = new GameObject("Terminal scan", typeof(RectTransform), typeof(MissionTerminalGraphic));
            Stretch(screen.GetComponent<RectTransform>(), terminal.transform);
            screen.GetComponent<MissionTerminalGraphic>().raycastTarget = false;
            Label("Terminal identity", terminal.transform, new Vector2(.055f, 1), new Vector2(.945f, 1), new Vector2(0, -70), new Vector2(0, 34), 19, Green).text = "BURN FOR HOME  /  БОРТОВОЙ ТЕРМИНАЛ";
            heading = Label("Terminal heading", terminal.transform, new Vector2(.055f, 1), new Vector2(.945f, 1), new Vector2(0, -160), new Vector2(0, 96), 50, Cream);
            heading.fontStyle = FontStyles.Bold; heading.enableAutoSizing = true; heading.fontSizeMin = 36; heading.fontSizeMax = 50;
            var left = Panel("Flight journal", terminal.transform, new Vector2(.055f,.35f), new Vector2(.53f,.70f));
            var right = Panel("System checks", terminal.transform, new Vector2(.59f,.35f), new Vector2(.945f,.70f));
            log = Label("Typed flight log", left, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-56,-52), 22, Green);
            log.alignment = TextAlignmentOptions.TopLeft; log.lineSpacing = 12;
            systems = Label("Systems", right, new Vector2(0,.30f), Vector2.one, new Vector2(0, -12), new Vector2(-56,-36), 22, Green);
            systems.alignment = TextAlignmentOptions.TopLeft; systems.lineSpacing = 15;
            nav = Label("Navigation sync", right, new Vector2(0,0), new Vector2(1,0), new Vector2(0,65), new Vector2(-56,36), 16, Muted);
            var track = Box("Navigation track", right, new Vector2(0,0), new Vector2(1,0), new Vector2(0,32), new Vector2(-56,4), new Color32(27,57,43,255));
            progressTrack = track.rectTransform;
            progressFill = Box("Navigation progress", progressTrack, Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(0,4), Green).rectTransform;
            progressFill.pivot = Vector2.zero;
            speech = new GameObject("Communications card", typeof(RectTransform), typeof(HudPlateGraphic));
            speechRect = speech.GetComponent<RectTransform>(); speechRect.SetParent(canvas, false);
            speechRect.anchorMin = Vector2.zero; speechRect.anchorMax = new Vector2(1,0); speechRect.pivot = new Vector2(.5f,0);
            speechRect.anchoredPosition = new Vector2(0,96); speechRect.sizeDelta = new Vector2(-208,206);
            speech.GetComponent<HudPlateGraphic>().color = new Color32(10,26,23,246); speech.GetComponent<HudPlateGraphic>().raycastTarget = false;
            speaker = Label("Current speaker", speech.transform, new Vector2(0,1), Vector2.one, new Vector2(0,-34), new Vector2(-72,34), 18, Green);
            body = Label("Voiced subtitle", speech.transform, new Vector2(0,0), Vector2.one, new Vector2(0,-24), new Vector2(-72,-86), 25, Cream);
            body.alignment = TextAlignmentOptions.TopLeft;
            footer = Label("Intro controls", canvas, Vector2.zero, new Vector2(1,0), new Vector2(0,38), new Vector2(-208,30), 15, Muted);
            footer.text = "ПРОБЕЛ — ПРОПУСТИТЬ ВСТУПЛЕНИЕ";
            fade = Box("Transition fade", canvas, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Color.clear);
            SetTerminal(true, false);
            SetTerminalStage(0);
        }

        public void SetTerminal(bool visible, bool aftermath)
        {
            terminal.SetActive(visible); recovery = aftermath;
            speechRect.anchoredPosition = new Vector2(0, visible ? 96 : 86);
            speechRect.sizeDelta = new Vector2(visible ? -208 : -320, visible ? 206 : 174);
            speech.GetComponent<HudPlateGraphic>().color = visible ? new Color32(10,26,23,246) : new Color32(11,26,34,235);
            if (aftermath)
            {
                heading.text = "АВАРИЙНОЕ ПИТАНИЕ";
                systems.text = "КОРПУС     ПОВРЕЖДЁН\nТОПЛИВО    ПОТЕРЯНО\nКИСЛОРОД   КОНТУР ОТКЛЮЧЁН";
                systems.color = Amber;
            }
        }

        public void SetTerminalStage(int stage)
        {
            if (stage == currentStage) return;
            currentStage = stage;
            if (stage >= 11)
            {
                if (!recovery) SetTerminal(true, true);
                SetLog("> Перезапуск бортового компьютера.\n> Аварийный контур подключён.\n> Связь с пилотом установлена.\n\nПРИОРИТЕТ: ВОССТАНОВИТЬ ВОЗДУХ");
            }
            else if (stage < 2)
            {
                heading.text = "СМЕНА ЗАВЕРШЕНА";
                systems.text = "ГЕРМЕТИЧНОСТЬ   НОРМА\nТОПЛИВО         НОРМА\nДВИГАТЕЛЬ       ГОТОВ";
                SetLog("> Работы завершены.\n> Груз закреплён.\n> Возвращение на Землю подтверждено.\n\nПОДГОТОВКА К ВЫЛЕТУ...");
            }
            else if (stage < 4)
            {
                heading.text = "МАРШРУТ ПОДТВЕРЖДЁН";
                SetLog("> Контроль систем завершён.\n> Орбитальный узел: маршрут построен.\n> Пункт назначения: Земля.\n\nМОЖНО НАЧИНАТЬ ПОЛЁТ.");
            }
        }

        void SetLog(string text)
        {
            if (log.text == text) return;
            log.text = text; log.maxVisibleCharacters = 0; logClock = 0;
        }

        public void SetSpeech(bool onboard, string text)
        {
            speech.SetActive(true);
            speaker.text = onboard ? "БОРТОВОЙ КОМПЬЮТЕР" : "ПИЛОТ";
            speaker.color = onboard ? Green : Amber;
            body.text = text; body.maxVisibleCharacters = 0;
        }

        public void Reveal(float deltaTime, float speechProgress)
        {
            body.maxVisibleCharacters = Mathf.CeilToInt(body.text.Length * speechProgress);
            logClock += deltaTime;
            log.maxVisibleCharacters = Mathf.FloorToInt(logClock * 48);
        }

        public void SetLoading(float progress)
        {
            int percent = Mathf.RoundToInt(Mathf.Clamp01(progress) * 100);
            if (lastProgress != percent || recovery)
            {
                nav.text = recovery ? "РЕЗЕРВНОЕ ПИТАНИЕ · СВЯЗЬ ЛОКАЛЬНАЯ" : percent >= 100 ?
                    "НАВИГАЦИЯ СИНХРОНИЗИРОВАНА" : $"СИНХРОНИЗАЦИЯ НАВИГАЦИИ  {percent:00}%";
                lastProgress = percent;
            }
            progressFill.sizeDelta = new Vector2(Mathf.Max(0, progressTrack.rect.width) * Mathf.Clamp01(progress),4);
        }

        public void HideSpeech() => speech.SetActive(false);
        public void HideTerminalAndSpeech() { terminal.SetActive(false); speech.SetActive(false); footer.gameObject.SetActive(false); }
        public void SetFade(float alpha) => fade.color = new Color(0,0,0,Mathf.Clamp01(alpha));

        RectTransform Panel(string name, Transform parent, Vector2 min, Vector2 max)
        {
            var image = Box(name, parent, min, max, Vector2.zero, Vector2.zero, new Color32(10,27,21,245));
            Box("Top rule", image.transform, new Vector2(0,1), Vector2.one, Vector2.zero, new Vector2(0,1), new Color32(54,111,80,255));
            Box("Accent", image.transform, new Vector2(0,1), new Vector2(0,1), new Vector2(38,0), new Vector2(76,3), Green);
            return image.rectTransform;
        }

        UnityEngine.UI.Image Box(string name, Transform parent, Vector2 min, Vector2 max, Vector2 pos, Vector2 size, Color color)
        {
            var go=new GameObject(name,typeof(RectTransform),typeof(UnityEngine.UI.Image)); Rect(go,parent,min,max,pos,size);
            var image=go.GetComponent<UnityEngine.UI.Image>(); image.color=color; image.raycastTarget=false; return image;
        }

        TextMeshProUGUI Label(string name, Transform parent, Vector2 min, Vector2 max, Vector2 pos, Vector2 size, int pointSize, Color color, TextAlignmentOptions alignment=TextAlignmentOptions.MidlineLeft)
        {
            var go=new GameObject(name,typeof(RectTransform),typeof(TextMeshProUGUI)); Rect(go,parent,min,max,pos,size);
            var label=go.GetComponent<TextMeshProUGUI>();label.font=font;label.fontSize=pointSize;label.color=color;
            label.alignment=alignment;label.textWrappingMode=TextWrappingModes.Normal;label.overflowMode=TextOverflowModes.Overflow;label.raycastTarget=false;return label;
        }

        static RectTransform Rect(GameObject go, Transform parent, Vector2 min, Vector2 max, Vector2 position, Vector2 size)
        {
            var rect=go.GetComponent<RectTransform>();rect.SetParent(parent,false);rect.anchorMin=min;rect.anchorMax=max;
            rect.pivot=Vector2.one*.5f;rect.sizeDelta=size;rect.anchoredPosition=position;return rect;
        }
        static void Stretch(RectTransform rect, Transform parent)
        {rect.SetParent(parent,false);rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;rect.offsetMin=rect.offsetMax=Vector2.zero;}
    }
}
