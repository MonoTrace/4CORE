using TMPro;
using UnityEngine;

namespace FourCore
{
    // Remaining time-stop moves as a small dot-art badge at the player's upper right, so the number
    // never sits on the ship: a dark plate with a violet rim, an hourglass and the count. It flashes
    // when the count drops and blinks red for the last two moves. Colours stay under the Bloom
    // threshold so the digits don't smear.
    public sealed class FreezeBadge
    {
        private const float Texel = 1f / 12f;               // the sprites' dot size
        private const float Height = 7f * Texel;
        private const float DigitFontSize = 3.6f;            // ~4 dots tall in the Press Start 2P font
        private static readonly Color PlateTint = new(0.55f, 0.3f, 1f, 1f);
        private static readonly Color IconTint = new(0.85f, 0.75f, 1f, 1f);
        private static readonly Color DigitColor = new(0.86f, 0.78f, 1f, 1f);
        private static readonly Color Warning = new(1f, 0.32f, 0.36f, 1f);
        private static readonly Vector2 Offset = new(0.3f, 0.22f);   // from the player's centre

        private readonly TMP_Text count;
        private readonly SpriteRenderer plate, icon;
        private readonly Material plateMaterial, iconMaterial;
        private int lastValue = -1;
        private float changedAt = -10f;

        public FreezeBadge(TMP_Text count, Transform parent)
        {
            this.count = count;
            Shader shader = Shader.Find(BoardView.PixelRampShader);
            plateMaterial = new Material(shader) { name = "Freeze Badge Plate" };
            iconMaterial = new Material(shader) { name = "Freeze Badge Icon" };
            plate = Sprite("Freeze Badge", "PixelArt/FreezeBadge", plateMaterial, 24, parent);
            plate.drawMode = SpriteDrawMode.Sliced;
            icon = Sprite("Freeze Badge Icon", "PixelArt/HourglassIcon", iconMaterial, 25, parent);
            count.fontSize = DigitFontSize;
            count.fontStyle = FontStyles.Normal;
            count.alignment = TextAlignmentOptions.Center;
            count.textWrappingMode = TextWrappingModes.NoWrap;
            if (count.TryGetComponent(out MeshRenderer text)) text.sortingOrder = 26;
        }

        public void Update(bool visible, int moves, Vector3 playerPosition)
        {
            count.gameObject.SetActive(visible);
            plate.enabled = icon.enabled = visible;
            if (!visible) { lastValue = -1; return; }
            if (lastValue >= 0 && moves != lastValue) changedAt = Time.unscaledTime;
            lastValue = moves;
            count.text = moves.ToString();

            // Plate: border + pad + 5-dot icon + gap + digits + pad + border, snapped to whole dots.
            float digits = Mathf.Ceil(count.preferredWidth / Texel) * Texel;
            float width = 9f * Texel + digits + 2f * Texel;
            Vector3 corner = playerPosition + (Vector3)Offset;
            corner.x = Mathf.Round(corner.x / Texel) * Texel;
            corner.y = Mathf.Round(corner.y / Texel) * Texel;
            corner.z = -0.35f;
            plate.size = new Vector2(width, Height);
            plate.transform.position = corner + new Vector3(width * 0.5f, Height * 0.5f, 0f);
            icon.transform.position = corner + new Vector3(4.5f * Texel, Height * 0.5f, -0.01f);
            count.transform.position = corner + new Vector3(9f * Texel + digits * 0.5f, Height * 0.5f, -0.02f);
            count.rectTransform.sizeDelta = new Vector2(digits + Texel, Height);

            // A short white flash on each step, then a red blink for the final two moves.
            bool flash = Time.unscaledTime - changedAt < 0.15f;
            bool lastMoves = moves <= 2 && Mathf.FloorToInt(Time.unscaledTime / 0.25f) % 2 == 0;
            plateMaterial.SetColor("_BaseColor", flash ? Color.Lerp(PlateTint, Color.white, 0.6f) : PlateTint);
            Color accent = lastMoves ? Warning : flash ? Color.white : IconTint;
            iconMaterial.SetColor("_BaseColor", accent);
            count.color = lastMoves ? Warning : flash ? new Color(0.9f, 0.9f, 0.9f, 1f) : DigitColor;
        }

        public void Destroy()
        {
            if (plate != null) Object.Destroy(plate.gameObject);
            if (icon != null) Object.Destroy(icon.gameObject);
            Object.Destroy(plateMaterial);
            Object.Destroy(iconMaterial);
        }

        private static SpriteRenderer Sprite(string name, string resource, Material material, int order, Transform parent)
        {
            SpriteRenderer sprite = new GameObject(name).AddComponent<SpriteRenderer>();
            sprite.transform.SetParent(parent, false);
            sprite.sprite = Resources.Load<Sprite>(resource);
            sprite.sharedMaterial = material;   // tinted through _BaseColor (see RunPresentation's shield ring)
            sprite.sortingOrder = order;
            sprite.enabled = false;
            return sprite;
        }
    }
}
