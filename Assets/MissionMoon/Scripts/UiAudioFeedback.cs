using UnityEngine;
using UnityEngine.EventSystems;

namespace MissionMoon
{
    public sealed class UiAudioFeedback : MonoBehaviour, IPointerEnterHandler, ISelectHandler
    {
        UnityEngine.UI.Button button;
        void Awake()
        {
            button = GetComponent<UnityEngine.UI.Button>();
            button.onClick.AddListener(Confirm);
        }
        void Confirm() => GameAudio.Play(AudioCue.Ui);
        void Highlight()
        {
            if (button && button.IsInteractable()) GameAudio.Play(AudioCue.Ui, null, .35f);
        }
        public void OnPointerEnter(PointerEventData data) => Highlight();
        public void OnSelect(BaseEventData data) => Highlight();
    }
}
