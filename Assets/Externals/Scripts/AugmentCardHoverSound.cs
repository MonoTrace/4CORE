using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace FourCore
{
    // Plays the chip hover blip when the mouse enters an interactable augment card.
    [RequireComponent(typeof(Button))]
    public sealed class AugmentCardHoverSound : MonoBehaviour, IPointerEnterHandler
    {
        private Button button;

        public void OnPointerEnter(PointerEventData eventData)
        {
            button ??= GetComponent<Button>();
            // IsInteractable also honours the reward screen's CanvasGroup lock during the card reveal.
            if (button.IsInteractable() && button.IsActive()) ChipSfx.Play(ChipSfx.Sound.CardHover);
        }
    }
}
