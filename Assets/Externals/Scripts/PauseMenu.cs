using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace FourCore
{
    // ESC pause overlay for live play, built at runtime in the dot-art style: a dimmed dot-matrix
    // backdrop, a "PAUSED" title in the dot font, and RESUME / RETRY / MENU buttons with the pixel
    // bracket highlight. Time is frozen through GameFlowController.SetPaused, so RETRY and MENU
    // (which reload the scene) restore it the same way the game-over screen does.
    public sealed class PauseMenu : MonoBehaviour
    {
        private static readonly Color Lit = new(0.45f, 0.88f, 1f, 1f);
        public const float PausePitch = 0.84f;   // about three semitones under the title menu
        private GameFlowController flow;
        private CanvasGroup group;
        private Button resume;
        private bool open;

        public bool IsOpen => open;

        public static PauseMenu Create(GameFlowController flow)
        {
            GameObject root = new("Pause Menu", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(CanvasGroup));
            Canvas canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 200;   // above the HUD (100) and the reward / game-over screens
            CanvasScaler scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            PauseMenu menu = root.AddComponent<PauseMenu>();
            menu.flow = flow;
            menu.group = root.GetComponent<CanvasGroup>();
            menu.Build(root.transform);
            menu.Show(false);
            return menu;
        }

        private void Build(Transform root)
        {
            Image dim = Stretch(new GameObject("Dim", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image)), root).GetComponent<Image>();
            // Linear-space blending makes partial alpha read lighter than it sounds, so dim firmly.
            dim.color = new Color(0.01f, 0.015f, 0.03f, 0.85f);   // also blocks clicks to the HUD below
            Shader dots = Shader.Find("4CORE/UI Dot Matrix");
            if (dots != null)
            {
                Image matrix = Stretch(new GameObject("Dot Matrix", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image)), root).GetComponent<Image>();
                matrix.material = new Material(dots) { name = "Pause Dot Matrix" };
                matrix.color = new Color(0.15f, 0.3f, 0.5f, 0.035f);
                matrix.raycastTarget = false;
            }

            RectTransform panel = new GameObject("Panel", typeof(RectTransform)).GetComponent<RectTransform>();
            panel.SetParent(root, false);
            panel.sizeDelta = new Vector2(640f, 440f);
            // Solid backing so the board never shows through the menu text.
            Image backing = Stretch(new GameObject("Backing", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image)), panel).GetComponent<Image>();
            backing.rectTransform.offsetMin = new Vector2(12f, 12f);
            backing.rectTransform.offsetMax = new Vector2(-12f, -12f);
            backing.color = new Color(0.012f, 0.02f, 0.04f, 1f);
            backing.raycastTarget = false;
            Sprite frameSprite = Resources.Load<Sprite>(PixelMenuButton.FrameResource);
            if (frameSprite != null)
            {
                Image frame = Stretch(new GameObject("Frame", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image)), panel).GetComponent<Image>();
                frame.sprite = frameSprite;
                frame.type = Image.Type.Sliced;
                frame.pixelsPerUnitMultiplier = 1f;   // bigger dots than the button brackets
                frame.color = new Color(Lit.r, Lit.g, Lit.b, 0.8f);
                frame.raycastTarget = false;
            }

            TMP_Text title = Text(panel, "Title", "PAUSED", 52f, Lit);
            title.rectTransform.anchoredPosition = new Vector2(0f, 140f);

            resume = MenuButton(panel, "ResumeButton", "RESUME", 30f, Close);
            MenuButton(panel, "RetryButton", "RETRY", -50f, () => Leave(true));
            MenuButton(panel, "MenuButton", "MENU", -130f, () => Leave(false));
        }

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null || !keyboard.escapeKey.wasPressedThisFrame) return;
            if (open) Close();
            else if (flow != null && flow.CanPause) Open();
        }

        public void Open()
        {
            if (open) return;
            open = true;
            flow.SetPaused(true);
            Show(true);
            ChipSfx.Play(ChipSfx.Sound.PauseOpen);
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(resume.gameObject);
        }

        public void Close()
        {
            if (!open) return;
            open = false;
            Show(false);
            flow.SetPaused(false);
            ChipSfx.Play(ChipSfx.Sound.PauseClose);
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        }

        // RETRY / MENU reload the scene; GameFlowController releases the frozen time scale itself.
        private void Leave(bool retry)
        {
            group.interactable = false;
            if (retry) flow.Retry(); else flow.ReturnToMenu();
        }

        private void Show(bool visible)
        {
            group.alpha = visible ? 1f : 0f;
            group.interactable = group.blocksRaycasts = visible;
            gameObject.SetActive(true);
            foreach (Transform child in transform) child.gameObject.SetActive(visible);
        }

        private static GameObject Stretch(GameObject obj, Transform parent)
        {
            RectTransform rect = obj.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return obj;
        }

        private static TMP_Text Text(Transform parent, string name, string value, float size, Color color)
        {
            TextMeshProUGUI text = new GameObject(name, typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            text.rectTransform.SetParent(parent, false);
            text.rectTransform.sizeDelta = new Vector2(600f, size * 2f);
            text.font = TMP_Settings.defaultFontAsset;   // the Press Start 2P dot font
            text.text = value;
            text.fontSize = size;
            text.color = color;
            text.alignment = TextAlignmentOptions.Center;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.raycastTarget = false;
            return text;
        }

        private static Button MenuButton(Transform parent, string name, string label, float y, UnityEngine.Events.UnityAction onClick)
        {
            GameObject obj = new(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            RectTransform rect = obj.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.sizeDelta = new Vector2(320f, 64f);
            rect.anchoredPosition = new Vector2(0f, y);
            Image hit = obj.GetComponent<Image>();
            hit.color = new Color(0f, 0f, 0f, 0f);   // invisible, but catches the pointer
            Button button = obj.GetComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(onClick);
            TMP_Text text = Text(obj.transform, "Label", label, 22f, Color.white);
            Stretch(text.gameObject, obj.transform);
            // Same blips as the other menus, a little lower so the paused state sounds held back.
            PixelMenuButton.Attach(button).SoundPitch = PausePitch;
            return button;
        }
    }
}
