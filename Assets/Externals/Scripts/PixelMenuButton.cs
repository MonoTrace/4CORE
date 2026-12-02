using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace FourCore
{
    // Dot-art highlight for menu buttons, replacing the flat ColorTint rectangle: pixel corner brackets
    // (the same reticle as the enemy path cells), a blinking ">" cursor, the label nudged right and lit,
    // and chip blips on hover and press. Mouse hover also selects the button, so only one is lit.
    [RequireComponent(typeof(Button))]
    public sealed class PixelMenuButton : MonoBehaviour,
        IPointerEnterHandler, ISelectHandler, IDeselectHandler, IPointerDownHandler, IPointerUpHandler, ISubmitHandler
    {
        public const string FrameResource = "PixelArt/MenuFrame";
        public static readonly Color DefaultAccent = new(0.45f, 0.88f, 1f, 1f);
        // Highlight colour for this button's label, brackets and cursor (menus can give each button its own).
        public Color Accent { get; set; } = DefaultAccent;
        private const float LabelNudge = 10f;
        private const float BlinkStep = 0.27f;

        private Button button;
        private TMP_Text label, cursor;
        private Image frame;
        private Color labelColor;
        private Vector2 labelPosition;
        private bool highlighted, pressed;
        private float highlightAge;

        // Pitch for this button's hover / press blips (1 = normal; the pause menu uses a lower one).
        public float SoundPitch { get; set; } = 1f;

        public static PixelMenuButton Attach(Button target)
        {
            if (target == null) return null;
            return target.TryGetComponent(out PixelMenuButton existing) ? existing : target.gameObject.AddComponent<PixelMenuButton>();
        }

        private void Awake()
        {
            button = GetComponent<Button>();
            // The tinted rectangle is what this replaces; keep the button's resting fill as it was.
            if (button.targetGraphic != null && button.transition == Selectable.Transition.ColorTint)
            {
                button.targetGraphic.color *= button.colors.normalColor;
                // Clear any tint the old transition already left on the renderer (e.g. a pre-selected button).
                button.targetGraphic.canvasRenderer.SetColor(Color.white);
            }
            button.transition = Selectable.Transition.None;

            label = GetComponentInChildren<TMP_Text>(true);
            if (label != null)
            {
                labelColor = label.color;
                labelPosition = label.rectTransform.anchoredPosition;
            }

            Sprite sprite = Resources.Load<Sprite>(FrameResource);
            if (sprite != null)
            {
                frame = new GameObject("Pixel Frame", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image)).GetComponent<Image>();
                frame.transform.SetParent(transform, false);
                frame.transform.SetAsFirstSibling();
                RectTransform rect = frame.rectTransform;
                rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
                rect.offsetMin = rect.offsetMax = Vector2.zero;
                frame.sprite = sprite;
                frame.type = Image.Type.Sliced;
                // 12 px sprite at 12 PPU against the canvas' 100 reference PPU: about 4 UI px per dot.
                frame.pixelsPerUnitMultiplier = 2f;
                frame.raycastTarget = false;
                frame.color = Accent;
            }

            if (label != null)
            {
                cursor = Instantiate(label, label.transform.parent);
                cursor.name = "Pixel Cursor";
                cursor.text = ">";
                cursor.raycastTarget = false;
                cursor.alignment = TextAlignmentOptions.Right;
                cursor.color = Accent;
                // Just outside the frame's left edge, like a menu pointer, so it never covers the label.
                RectTransform rect = cursor.rectTransform;
                rect.SetParent(transform, false);
                rect.anchorMin = rect.anchorMax = new Vector2(0f, 0.5f);
                rect.pivot = new Vector2(1f, 0.5f);
                rect.sizeDelta = new Vector2(cursor.fontSize * 1.5f, cursor.fontSize * 1.5f);
                rect.anchoredPosition = new Vector2(-cursor.fontSize * 0.4f, 0f);
            }
            Apply();
        }

        private void OnDisable()
        {
            highlighted = pressed = false;
            Apply();
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (!button.IsInteractable()) return;
            if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject != gameObject)
                EventSystem.current.SetSelectedGameObject(gameObject);   // fires OnSelect
            ChipSfx.Play(ChipSfx.Sound.CardHover, 1f, SoundPitch);
        }

        public void OnSelect(BaseEventData eventData)
        {
            highlighted = true; highlightAge = 0f; Apply();
            // Arrow-key navigation gets the same blip as mouse hover; selection set from code
            // (a menu opening on its first button) stays silent.
            if (eventData is AxisEventData) ChipSfx.Play(ChipSfx.Sound.CardHover, 1f, SoundPitch);
        }

        public void OnSubmit(BaseEventData eventData)
        {
            // The click itself may already have locked the menu (e.g. the title starting the game), so use the
            // state from before this press: Enter / Space get the same sound as a mouse click.
            if (submittable || button.IsInteractable()) ChipSfx.Play(ChipSfx.Sound.CardSelect, 0.7f, SoundPitch);
        }
        public void OnDeselect(BaseEventData eventData) { highlighted = pressed = false; Apply(); }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (!button.IsInteractable()) return;
            pressed = true;
            ChipSfx.Play(ChipSfx.Sound.CardSelect, 0.7f, SoundPitch);
            Apply();
        }

        public void OnPointerUp(PointerEventData eventData) { pressed = false; Apply(); }

        private bool submittable;

        private void Update()
        {
            submittable = highlighted && button.IsInteractable();
            if (!highlighted) return;
            highlightAge += Time.unscaledDeltaTime;
            // Space works like Enter (the UI module only maps Enter to Submit): click the selected button.
            var keyboard = UnityEngine.InputSystem.Keyboard.current;
            if (keyboard != null && keyboard.spaceKey.wasPressedThisFrame && button.IsInteractable()
                && EventSystem.current != null && EventSystem.current.currentSelectedGameObject == gameObject)
                ExecuteEvents.Execute(gameObject, new BaseEventData(EventSystem.current), ExecuteEvents.submitHandler);
            Apply();
        }

        private void Apply()
        {
            bool lit = highlighted && button != null && button.IsInteractable();
            // Pop in over two coarse steps, then hold; the cursor blinks on a fixed beat.
            float pop = lit && highlightAge < 0.08f ? 1.06f : 1f;
            if (frame != null)
            {
                frame.enabled = lit;
                frame.rectTransform.localScale = new Vector3(pop, pop, 1f);
                frame.color = pressed ? Color.white : Accent;
            }
            if (cursor != null)
            {
                bool blinkOn = Mathf.FloorToInt(highlightAge / BlinkStep) % 2 == 0;
                cursor.enabled = lit && (pressed || blinkOn);
                cursor.color = pressed ? Color.white : Accent;
            }
            if (label != null)
            {
                label.color = !lit ? labelColor : pressed ? Color.white : Accent;
                label.rectTransform.anchoredPosition = labelPosition + (lit ? new Vector2(LabelNudge, 0f) : Vector2.zero);
            }
        }
    }
}
