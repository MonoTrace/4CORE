using UnityEngine;
using UnityEngine.EventSystems;

namespace FourCore
{
    [RequireComponent(typeof(UnityEngine.UI.Button))]
    public sealed class AugmentCardView : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler,
        IPointerDownHandler, IPointerUpHandler, ISelectHandler, IDeselectHandler
    {
        [SerializeField] private AugmentCardArtwork artwork;
        [SerializeField] private TMPro.TMP_Text hint;
        private RectTransform rect;
        private UnityEngine.UI.Button button;
        private Vector2 restingPosition;
        private bool pointerOver, focused, pressed;
        private float emphasis;
        private CanvasGroup presentationGroup;
        private bool presenting;

        public void Configure(AugmentCardArtwork graphic, TMPro.TMP_Text footer) { artwork = graphic; hint = footer; }
        private void Awake()
        {
            rect = (RectTransform)transform; button = GetComponent<UnityEngine.UI.Button>(); restingPosition = rect.anchoredPosition;
            presentationGroup = GetComponent<CanvasGroup>();
            if (presentationGroup == null) presentationGroup = gameObject.AddComponent<CanvasGroup>();
            if (hint != null) hint.gameObject.SetActive(false);
        }
        private void OnEnable() { if (rect != null) ResetVisual(); }
        private void OnDisable() { if (rect != null) ResetVisual(); }
        private void ResetVisual()
        {
            pointerOver = focused = pressed = false; emphasis = 0;
            presenting = false;
            if (presentationGroup != null) presentationGroup.alpha = 1f;
            rect.anchoredPosition = restingPosition; rect.localScale = Vector3.one;
            artwork?.SetEmphasis(0);
            if (hint != null) hint.alpha = .38f;
        }
        private void Update()
        {
            if (presenting) return;
            // Space works like Enter (the UI module only maps Enter to Submit): choose the selected card.
            var keyboard = UnityEngine.InputSystem.Keyboard.current;
            if (focused && keyboard != null && keyboard.spaceKey.wasPressedThisFrame && button.IsInteractable()
                && EventSystem.current != null && EventSystem.current.currentSelectedGameObject == gameObject)
                ExecuteEvents.Execute(gameObject, new BaseEventData(EventSystem.current), ExecuteEvents.submitHandler);
            bool active = button.IsInteractable() && (pointerOver || focused);
            emphasis = Mathf.Lerp(emphasis, active ? 1f : 0f, 1f - Mathf.Exp(-Time.unscaledDeltaTime * 13f));
            // Rise in whole 6 px dots and keep scale 1 so the dot-art frame stays on its grid;
            // a press pushes the card back down one dot.
            float lift = Mathf.Round(18f * emphasis / 6f) * 6f - (pressed ? 6f : 0f);
            rect.anchoredPosition = restingPosition + Vector2.up * lift;
            rect.localScale = Vector3.one;
            artwork?.SetEmphasis(emphasis);
            if (hint != null) hint.alpha = Mathf.Lerp(.38f, 1f, emphasis);
        }
        public void Present(float opacity, float scale, float lift, float highlight)
        {
            PresentAt(opacity, scale, restingPosition + Vector2.up * lift, highlight);
        }
        public Vector2 RestingPosition => restingPosition;
        public void PresentAt(float opacity, float scale, Vector2 position, float highlight)
        {
            presenting = true;
            presentationGroup.alpha = opacity;
            rect.localScale = Vector3.one * scale;
            rect.anchoredPosition = position;
            artwork?.SetEmphasis(highlight);
        }
        public void EndPresentation() => ResetVisual();
        public void OnPointerEnter(PointerEventData e)
        {
            pointerOver = true;
            // Pointer hover moves the keyboard selection here, so only one card is lit and the arrow
            // keys carry on from the hovered card.
            if (button.IsInteractable() && EventSystem.current != null && EventSystem.current.currentSelectedGameObject != gameObject)
                EventSystem.current.SetSelectedGameObject(gameObject);
        }
        public void OnPointerExit(PointerEventData e) { pointerOver = pressed = false; }
        public void OnPointerDown(PointerEventData e) { if (e.button == PointerEventData.InputButton.Left) pressed = true; }
        public void OnPointerUp(PointerEventData e) { pressed = false; }
        public void OnSelect(BaseEventData e)
        {
            focused = true;
            // Arrow-key moves get the same blip as mouse hover (mouse hover plays its own in AugmentCardHoverSound).
            if (e is AxisEventData) ChipSfx.Play(ChipSfx.Sound.CardHover);
        }
        public void OnDeselect(BaseEventData e) { focused = false; pointerOver = false; }
    }
}
