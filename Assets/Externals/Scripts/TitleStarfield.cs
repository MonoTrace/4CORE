using UnityEngine;
using UnityEngine.UI;

namespace FourCore
{
    // Drifting dot stars behind the title menu, matching the in-game ambient dust (AmbientView):
    // same blue-grey tint and slow left-to-right drift, drawn as square dots that twinkle in steps.
    // It lives inside the title canvas, so it fades out with the title.
    public sealed class TitleStarfield : MonoBehaviour
    {
        private const int Count = 80;
        private static readonly Color Tint = new(0.45f, 0.6f, 0.78f, 1f);
        private RectTransform area;
        private RectTransform[] stars;
        private Image[] images;
        private float[] speed, baseAlpha, phase;

        public static TitleStarfield Create(Transform titleRoot)
        {
            if (titleRoot == null) return null;
            GameObject obj = new("Title Starfield", typeof(RectTransform));
            RectTransform rect = obj.GetComponent<RectTransform>();
            rect.SetParent(titleRoot, false);
            rect.SetAsFirstSibling();   // behind the logo and buttons
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            TitleStarfield field = obj.AddComponent<TitleStarfield>();
            field.Build(rect);
            return field;
        }

        private void Build(RectTransform root)
        {
            area = root;
            stars = new RectTransform[Count];
            images = new Image[Count];
            speed = new float[Count]; baseAlpha = new float[Count]; phase = new float[Count];
            var random = new System.Random(144);   // same seed family as AmbientView; no gameplay randomness
            for (int i = 0; i < Count; i++)
            {
                GameObject dot = new($"Star {i}", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                RectTransform rect = dot.GetComponent<RectTransform>();
                rect.SetParent(root, false);
                rect.anchorMin = rect.anchorMax = new Vector2((float)random.NextDouble(), (float)random.NextDouble());
                float size = random.NextDouble() < 0.18 ? 8f : 4f;   // mostly single dots, a few double
                rect.sizeDelta = new Vector2(size, size);
                Image image = dot.GetComponent<Image>();
                image.raycastTarget = false;
                stars[i] = rect; images[i] = image;
                speed[i] = 0.004f + 0.003f * (i % 7) / 6f;           // fraction of screen width per second
                baseAlpha[i] = 0.12f + (float)random.NextDouble() * 0.3f;
                phase[i] = (float)random.NextDouble() * 10f;
            }
        }

        private void Update()
        {
            if (stars == null) return;
            float dt = Time.unscaledDeltaTime, time = Time.unscaledTime;
            for (int i = 0; i < stars.Length; i++)
            {
                Vector2 anchor = stars[i].anchorMin;
                anchor.x += speed[i] * dt;
                if (anchor.x > 1.02f) anchor.x = -0.02f;
                stars[i].anchorMin = stars[i].anchorMax = anchor;
                // Twinkle in three coarse steps instead of a smooth pulse.
                float wave = 0.5f + 0.5f * Mathf.Sin(time * 1.3f + phase[i]);
                float step = Mathf.Floor(wave * 2.99f) / 2f;
                Color color = Tint;
                color.a = baseAlpha[i] * (0.45f + 0.55f * step);
                images[i].color = color;
            }
        }
    }
}
