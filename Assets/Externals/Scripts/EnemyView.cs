using UnityEngine;

namespace FourCore
{
    public sealed class EnemyView : MonoBehaviour
    {
        [SerializeField] private EnemyType enemyType;
        [SerializeField] private EnemyPathView pathView;
        [SerializeField] private EnemyPathView missilePathView;
        [SerializeField] private SpriteRenderer missilePrefab;
        public static readonly Color MissileColor = new(1f, 0.15f, 0.85f), ReflectedMissileColor = new(0.05f, 0.65f, 1f);
        private const float VanishFlash = 0.08f, BlinkStep = 0.05f, VanishBlinks = 6, AppearBlinks = 4;
        private bool? bodyShown;
        private bool phasing, hasTraitColor;
        private float phaseAge;
        private Color traitColor = Color.white;
        private DotMissile missile;
        private MaterialPropertyBlock themeBlock;
        private Transform body;
        private Vector3 originalBodyScale;
        [SerializeField] private LineRenderer armorOutline;
        public EnemyType Type => enemyType;

        // The colour the body is drawn in: the stage trait colour, else the type's material tint.
        public Color BodyColor
        {
            get
            {
                if (hasTraitColor) return traitColor;
                Transform visual = body != null ? body : transform.Find("Visual");
                Renderer renderer = visual != null ? visual.GetComponentInChildren<Renderer>(true) : null;
                Material material = renderer != null ? renderer.sharedMaterial : null;
                if (material == null) return Color.white;
                return material.HasProperty("_BaseColor") ? material.GetColor("_BaseColor") : material.color;
            }
        }

        public void Initialize(EnemyState state)
        {
            body=transform.Find("Visual");
            if(body!=null)originalBodyScale=body.localScale;
            themeBlock=new MaterialPropertyBlock();
            // The prefab marks missile shooters; the shot itself is drawn in dot art (DotMissile).
            if (missilePrefab != null) missile = DotMissile.Create(transform, "Missile", 9);
            Apply(state);
        }

        public void RefreshPath(EnemyState state, CoreState core)
        {
            if (pathView != null) pathView.Apply(state, core, transform.parent);
            if (missilePathView != null) missilePathView.Apply(state, core, transform.parent);
            Apply(state);
        }

        public void Apply(EnemyState state)
        {
            transform.localPosition = GameConfig.LogicalToWorld(state.Position, -0.08f);
            if(body!=null)
            {
                body.localScale=originalBodyScale*(state.IsFragment?.55f:1f);
                hasTraitColor=state.Traits!=EnemyTraits.None;
                if(hasTraitColor)
                    traitColor=(state.Traits&EnemyTraits.Phase)!=0?StageCatalog.Color(2):
                        (state.Traits&EnemyTraits.Resonance)!=0?StageCatalog.Color(3):new Color(1f,.8f,.2f);
                // Phase enemies vanish completely; the switch is announced (flash + blink) by UpdateBody.
                if(bodyShown.HasValue&&bodyShown.Value!=state.BodyVisible){phaseAge=0f;phasing=true;}
                bodyShown=state.BodyVisible;
                UpdateBody();
            }
            if(armorOutline!=null)armorOutline.enabled=state.Life>1&&state.BodyVisible;
            if (state.Type != EnemyType.Missile) return;
            Transform visual = transform.Find("Visual");
            if (visual != null)
                visual.localRotation = Quaternion.Euler(0f, 0f,
                    Mathf.Atan2(state.FiringDirection.y, state.FiringDirection.x) * Mathf.Rad2Deg + 90f);
            if (missile == null) return;
            missile.gameObject.SetActive(state.MissileActive);
            if (!state.MissileActive) return;
            missile.transform.localPosition = GameConfig.LogicalToWorld(state.MissilePosition, -0.18f) - transform.localPosition;
            missile.Face(state.MissileDirection);
            missile.Tint = state.MissileReflected ? ReflectedMissileColor : MissileColor;
        }

        private void Update()
        {
            if (!phasing || body == null) return;
            phaseAge += Time.unscaledDeltaTime;
            UpdateBody();
        }

        // Vanish: a bright flash, then blinks out. Appear: flickers back in. Otherwise plain on/off.
        private void UpdateBody()
        {
            bool shown = bodyShown ?? true;
            bool active = shown;
            Color color = traitColor;
            if (phasing)
            {
                float blinkAge = phaseAge - (shown ? 0f : VanishFlash);
                float blinks = shown ? AppearBlinks : VanishBlinks;
                if (!shown && phaseAge < VanishFlash)
                {
                    active = true;
                    color = Color.Lerp(traitColor, Color.white, 0.75f);   // the flash Bloom picks up
                }
                else if (blinkAge < blinks * BlinkStep)
                {
                    active = Mathf.FloorToInt(blinkAge / BlinkStep) % 2 == 0;
                    if (shown) color = Color.Lerp(traitColor, Color.white, 0.4f);
                }
                else phasing = false;
            }
            body.gameObject.SetActive(active);
            if (!hasTraitColor) return;
            color.a = 1f;
            themeBlock.SetColor("_BaseColor", color); themeBlock.SetColor("_Color", color);
            foreach (var mesh in body.GetComponentsInChildren<MeshRenderer>(true)) mesh.SetPropertyBlock(themeBlock);
        }
    }
}
