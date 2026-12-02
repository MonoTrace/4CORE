using TMPro;
using UnityEngine;

namespace FourCore
{
    public sealed class RunPresentation : MonoBehaviour
    {
        [SerializeField] private TMP_Text noticeText;
        [SerializeField] private TMP_Text freezeCount;
        [SerializeField] private LineRenderer personalShield;
        [SerializeField] private UnityEngine.UI.Image freezeTint;
        [SerializeField] private UnityEngine.UI.Image progress;
        private EnemyManager encounter;
        private PlayerController controls;
        private Transform player;
        private float noticeRemaining, hitRemaining;
        private MeshRenderer playerRenderer;
        private MaterialPropertyBlock properties;
        private AudioSource audioSource;
        private AudioClip[] notes;
        private AudioClip undoClip;
        private AudioSource shieldAudioSource;
        private AudioClip shieldPickupClip;
        private int noteIndex;
        private bool wasPlaying;
        public bool ChapterBannerActive { get; private set; }
        public float ChapterBannerDuration => ChapterBeatSeconds * 2f + ChapterHoldSeconds + TitleSteps * TitleStepSeconds;
        private bool skipNextGameplayBanner;
        private Material freezeMaterial,originalFreezeMaterial;
        private bool wasFrozen;
        private float freezeAge,freezeAlpha;
        private float progressFrom, progressTarget, progressAge;
        private int progressChapter;
        private GameMode progressMode;
        private const float ProgressDuration = 0.35f;
        // Dot-art shield-item bubble; the scene's line ring is kept but hidden.
        private SpriteRenderer shieldRing;
        private FreezeBadge freezeBadge;
        public static readonly Color ShieldItemColor = new(1f, .82f, .18f);   // the shield item is yellow everywhere
        private Material shieldRingMaterial;
        private bool wasShielded;
        private float shieldAge = 1f;
        public void Initialize(EnemyManager encounter, PlayerController controls, PlayerView player)
        {
            this.encounter = encounter; this.controls = controls; this.player = player.transform;
            playerRenderer = player.GetComponentInChildren<MeshRenderer>();
            properties = new MaterialPropertyBlock();
            originalFreezeMaterial=freezeTint.material;freezeMaterial=new Material(originalFreezeMaterial);freezeTint.material=freezeMaterial;
            encounter.Run.Notice += ShowNotice;
            encounter.PlayerDamaged += Hit;
            encounter.PickupCollected += PickupFeedback;
            Shader pixelShader = Shader.Find(BoardView.PixelRampShader);
            shieldRingMaterial = new Material(pixelShader) { name = "Personal Shield Ring" };
            shieldRingMaterial.SetFloat("_Glow", 1.6f);   // HDR so the yellow ring blooms
            // Drawn over the player (sorting order 10) so the bubble reads as surrounding it.
            shieldRing = CreateShieldSprite("Personal Shield Ring", "PixelArt/PersonalShield", shieldRingMaterial, 12);
            personalShield.enabled = false;
            freezeBadge = new FreezeBadge(freezeCount, null);
            controls.ActionNotice += ShowNotice;
            controls.ActionTaken += PlayNote;
            controls.ActionUndone+=UndoFeedback;
            audioSource = gameObject.AddComponent<AudioSource>(); audioSource.playOnAwake = false; audioSource.volume = 0.08f;
            shieldAudioSource = gameObject.AddComponent<AudioSource>();
            shieldAudioSource.playOnAwake = false;
            shieldAudioSource.spatialBlend = 0f;
            shieldAudioSource.volume = 0.32f;
            shieldPickupClip = CreateShieldPickupClip();
            notes = new AudioClip[16];
            int[] tones = { 0, 7, 12, 3, 7, 15, 12, 7, 5, 12, 17, 7, 3, 10, 15, 7 };
            for (int i = 0; i < notes.Length; i++)
            {
                const int rate = 16000;
                float[] samples = new float[2400];
                float frequency = 220f * Mathf.Pow(2f, tones[i] / 12f);
                for (int j = 0; j < samples.Length; j++)
                {
                    float t = j / (float)rate;
                    float envelope = Mathf.Min(1f,t / 0.008f) * Mathf.Exp(-t*24f);
                    samples[j] = (Mathf.Sin(t*frequency*Mathf.PI*2f) + Mathf.Sin(t*frequency*2f*Mathf.PI*2f)*0.12f) * envelope * 0.6f;
                }
                notes[i] = AudioClip.Create("Action note",samples.Length,1,rate,false); notes[i].SetData(samples,0);
                if(i==0)
                {
                    System.Array.Reverse(samples);
                    for(int j=samples.Length-120;j<samples.Length;j++)samples[j]*=(samples.Length-j)/120f;
                    undoClip=AudioClip.Create("Undo reverse",samples.Length,1,rate,false);undoClip.SetData(samples,0);
                }
            }
            ShowNotice(encounter.Run.StageLabel);
            ResetProgress();
        }
        private SpriteRenderer CreateShieldSprite(string name, string resource, Material material, int order)
        {
            SpriteRenderer sprite = new GameObject(name).AddComponent<SpriteRenderer>();
            sprite.transform.SetParent(personalShield.transform, false);
            sprite.sprite = Resources.Load<Sprite>(resource);
            sprite.sharedMaterial = material;
            sprite.sortingOrder = order;
            sprite.enabled = false;
            return sprite;
        }
        private static AudioClip CreateShieldPickupClip()
        {
            const int rate = 44100;
            const float duration = 1.65f;
            int frames = Mathf.RoundToInt(rate * duration);
            float[] dry = new float[frames];
            float[] samples = new float[frames * 2];
            var random = new System.Random(417);
            float phase = 0f;
            float air = 0f;
            for (int i = 0; i < frames; i++)
            {
                float t = i / (float)rate;
                // Sub-bass pressure with slowly beating overtones, like an energized chamber.
                float frequency = 58f + 34f * Mathf.Exp(-t * 12f);
                phase += 2f * Mathf.PI * frequency / rate;
                float attack = Mathf.SmoothStep(0f, 1f, t / .035f);
                float body = Mathf.Exp(-t * 2.5f);
                float resonance = Mathf.Exp(-t * 2f);
                air += .045f * ((float)random.NextDouble() * 2f - 1f - air);
                float sub = Mathf.Sin(phase) * .62f * body;
                float core = (Mathf.Sin(phase * 2f) * .25f
                    + Mathf.Sin(phase * 2.018f) * .19f
                    + Mathf.Sin(phase * 3.007f + .4f) * .12f) * resonance;
                float halo = Mathf.Sin(phase * 4.01f + Mathf.Sin(t * 4f) * .5f)
                    * .075f * Mathf.Exp(-t * 3.5f);
                float pressure = air * .65f * Mathf.Exp(-t * 9f);
                dry[i] = (sub + core + halo + pressure) * attack;
            }
            float peak = .001f;
            for (int i = 0; i < frames; i++)
            {
                float left = dry[i], right = dry[i];
                // Short, diffuse reflections widen the resonance without weakening the bass.
                for (int tap = 1; tap <= 4; tap++)
                {
                    int leftIndex = i - Mathf.RoundToInt(rate * .067f * tap);
                    int rightIndex = i - Mathf.RoundToInt(rate * .083f * tap);
                    float gain = .23f * Mathf.Pow(.57f, tap - 1);
                    if (leftIndex >= 0) left += dry[leftIndex] * gain;
                    if (rightIndex >= 0) right += dry[rightIndex] * gain;
                }
                float fade = Mathf.SmoothStep(0f, 1f, (frames - 1 - i) / (rate * .22f));
                samples[i * 2] = left * fade;
                samples[i * 2 + 1] = right * fade;
                peak = Mathf.Max(peak, Mathf.Abs(samples[i * 2]), Mathf.Abs(samples[i * 2 + 1]));
            }
            for (int i = 0; i < samples.Length; i++) samples[i] *= .88f / peak;
            AudioClip clip = AudioClip.Create("Shield energy resonance", frames, 2, rate, false);
            clip.SetData(samples, 0);
            return clip;
        }
        private void PlayNote()
        {
            audioSource.pitch = encounter.Run.FreezeMoves > 0 ? 0.65f : 1f;
            audioSource.PlayOneShot(notes[noteIndex++ % notes.Length]);
        }
        private void UndoFeedback()
        {
            shieldAudioSource.Stop();
            SpawnPulse.Clear(player);
            wasShielded = encounter.Run.PersonalShield; shieldAge = 1f;
            ResetProgress();
            hitRemaining=0f;playerRenderer.SetPropertyBlock(null);noticeRemaining=0f;
            wasFrozen=encounter.Run.FreezeMoves>0;freezeAge=wasFrozen?1f:0f;freezeAlpha=wasFrozen ? .12f : 0f;
            audioSource.Stop();audioSource.pitch=1f;audioSource.PlayOneShot(undoClip);ShowNotice("UNDO");
        }
        public System.Collections.IEnumerator PlayChapterTransitionBanner(CanvasGroup hud)
        {
            var siblings = new System.Collections.Generic.List<GameObject>();
            var active = new System.Collections.Generic.List<bool>();
            foreach (Transform child in hud.transform)
            {
                if (noticeText.transform == child || noticeText.transform.IsChildOf(child)) continue;
                siblings.Add(child.gameObject);
                active.Add(child.gameObject.activeSelf);
                child.gameObject.SetActive(false);
            }
            float previousAlpha = hud.alpha;
            ChapterBannerActive = true;
            skipNextGameplayBanner = true;
            hud.alpha = 1f;
            ShowNotice(encounter.Run.StageLabel);
            try
            {
                while (noticeRemaining > 0f) yield return null;
            }
            finally
            {
                ChapterBannerActive = false;
                noticeText.gameObject.SetActive(false);
                hud.alpha = previousAlpha;
                for (int i = 0; i < siblings.Count; i++)
                    if (siblings[i] != null) siblings[i].SetActive(active[i]);
            }
        }

        public void ShowNotice(string text)
        {
            // Combat is communicated by the hit/shield effects without interrupting the banner.
            if (text is "HIT" or "SHIELD BREAK" or "WARNING" or "RESONANCE BLOCKED" or "CHARGE BLOCKED" or "UNDO" or "NO UNDO")
                return;
            if (noticeSize <= 0f)
            {
                noticeSize = noticeText.fontSize; noticeColor = noticeText.color;
                noticeText.OnPreRenderText += AnimateTitleMesh;
            }
            // The chapter title ("CHAPTER 2 - PHASE") gets its own banner look: larger, amber, held longer.
            bool chapter = encounter != null && text == encounter.Run.StageLabel;
            noticeText.text = text;
            noticeText.maxVisibleCharacters = 99999;
            noticeText.textWrappingMode = TextWrappingModes.NoWrap;   // keep "CHAPTER 3 - ARTILLERY" on one line
            noticeText.fontSize = chapter ? noticeSize * ChapterNoticeScale : noticeSize;
            noticeText.color = chapter ? ChapterNoticeColor : noticeColor;
            noticeRemaining = chapter ? 2f : 1.2f;
            titleAnimating = false;
            // Chapter banners reveal in beats: "CHAPTER 1", then "-", then "ASSAULT".
            chapterReveal = chapter && !encounter.Run.IsInfinite;
            if (chapterReveal)
            {
                chapterParts = new[] { $"CHAPTER {encounter.Run.Chapter}", " - ", StageCatalog.Name(encounter.Run.Chapter) };
                // The title enters the way that chapter's enemies move (see TitleSteps / AnimateTitle).
                titleTheme = StageCatalog.Theme(encounter.Run.Chapter);
                chapterBeat = -1;
                chapterAge = 0f;
                noticeRemaining = ChapterBeatSeconds * 2f + ChapterHoldSeconds + TitleSteps * TitleStepSeconds;
                RevealChapter();
            }
        }

        private const float ChapterBeatSeconds = 0.8f;   // gap between "CHAPTER 1", "-" and the title
        private const float ChapterHoldSeconds = 0.4f; // time from completion until hidden, for every chapter
        private const int SlideStart = 8;                // ASSAULT: the title starts this many letters to the right
        private const int PhaseFlickers = 8;             // PHASE: ghost / solid swaps before it settles
        private const int DropHeight = 3;                // ARTILLERY: each letter falls this many rows
        private bool chapterReveal, titleAnimating;
        private StageTheme titleTheme;
        private string[] chapterParts;
        private int chapterBeat, titleStep;
        private float chapterAge, titleAge;

        // ASSAULT marches in from the right, PHASE flickers between ghost and solid, ARTILLERY rains down.
        private int TitleSteps => titleTheme switch
        {
            StageTheme.Assault => SlideStart,
            StageTheme.Phase => PhaseFlickers,
            _ => (chapterParts != null ? chapterParts[2].Length : 9) + DropHeight,
        };
        private float TitleStepSeconds => titleTheme switch
        {
            StageTheme.Assault => 0.075f,
            StageTheme.Phase => 0.09f,
            _ => 0.06f,
        };

        private void RevealChapter()
        {
            int beat = Mathf.Min(2, Mathf.FloorToInt(chapterAge / ChapterBeatSeconds));
            if (beat == chapterBeat) return;
            chapterBeat = beat;
            // The full banner is laid out once and only its first characters are shown, so the
            // revealed words never shift sideways.
            int visible = 0;
            for (int i = 0; i <= beat; i++) visible += chapterParts[i].Length;
            noticeText.text = string.Concat(chapterParts);
            noticeText.maxVisibleCharacters = visible;
            if (beat == 2)
            {
                titleAnimating = true;
                titleAge = 0f;
                titleStep = 0;
                noticeText.ForceMeshUpdate();
                ChipSfx.Play(ChipSfx.Sound.CardHover, 0.6f, 0.84f);
                return;
            }
            ChipSfx.Play(ChipSfx.Sound.CardHover);
        }

        // Advances the title one coarse step at a time: a tick per step, the confirm on the last one.
        private void AnimateTitle()
        {
            if (!titleAnimating) return;
            titleAge += Time.unscaledDeltaTime;
            int step = Mathf.Min(TitleSteps, Mathf.FloorToInt(titleAge / TitleStepSeconds));
            if (step == titleStep) return;
            titleStep = step;
            if (step >= TitleSteps)
            {
                titleAnimating = false;
                ChipSfx.Play(ChipSfx.Sound.CardSelect, 0.6f);
            }
            else if (titleTheme != StageTheme.Artillery || step >= DropHeight)   // artillery ticks on each landing
                ChipSfx.Play(ChipSfx.Sound.CardHover, 0.45f, titleTheme == StageTheme.Phase ? 1.12f : 0.84f);
            noticeText.ForceMeshUpdate();   // rebuild so AnimateTitleMesh applies the new step
        }

        // Runs as TMP builds the banner mesh, so the effect survives every regeneration (fades etc.).
        private void AnimateTitleMesh(TMP_TextInfo info)
        {
            if (!titleAnimating || chapterParts == null) return;
            int start = chapterParts[0].Length + chapterParts[1].Length;
            float em = noticeText.fontSize;   // Press Start 2P is monospaced: one letter = 1 em
            for (int i = start; i < info.characterCount; i++)
            {
                TMP_CharacterInfo character = info.characterInfo[i];
                if (!character.isVisible) continue;
                int letter = i - start;
                Vector3 offset = Vector3.zero;
                float alpha = 1f;
                bool flash = false;
                switch (titleTheme)
                {
                    case StageTheme.Assault:
                        offset.x = (SlideStart - titleStep) * em;
                        break;
                    case StageTheme.Phase:
                        // Like the phase enemies: alternate letters are ghosts, knocked half a letter diagonally.
                        if ((letter + titleStep) % 2 == 1) { alpha = 0.28f; offset = new Vector3(0.25f, 0.25f, 0f) * em; }
                        break;
                    default:
                        // Each letter is fired in turn, falls DropHeight rows and flashes on impact.
                        int height = letter + DropHeight - titleStep;
                        if (height > DropHeight) alpha = 0f;
                        else if (height > 0) offset.y = height * em;
                        else flash = height == 0;
                        break;
                }
                int m = character.materialReferenceIndex, v0 = character.vertexIndex;
                Vector3[] vertices = info.meshInfo[m].vertices;
                Color32[] colors = info.meshInfo[m].colors32;
                for (int v = 0; v < 4; v++)
                {
                    vertices[v0 + v] += offset;
                    Color32 color = flash ? new Color32(255, 250, 230, colors[v0 + v].a) : colors[v0 + v];
                    color.a = (byte)(color.a * alpha);
                    colors[v0 + v] = color;
                }
            }
        }
        private static readonly Color ChapterNoticeColor = new(1f, 0.72f, 0.16f, 1f);   // between orange and yellow
        private const float ChapterNoticeScale = 1.45f;
        private float noticeSize;
        private Color noticeColor;
        private void Hit() { hitRemaining = 0.2f; ShowNotice("HIT"); }
        private void PickupFeedback(PickupType type)
        {
            if (type != PickupType.PersonalShield) return;
            shieldAudioSource.PlayOneShot(shieldPickupClip);
            ShowShieldAppearance();
        }
        private void ShowShieldAppearance()
        {
            shieldAge = 0f; wasShielded = true;
            // PIXELFX gold collect burst: the shield item is themed yellow throughout.
            Vector3 position = player.position + Vector3.back * .3f;
            if (PixelFx.Play(PixelFx.Keys.ScoreGain, null, position, 0f, .9f) == null)
                SpawnPulse.Play(player, player.position, ShieldItemColor, 1.1f);
        }
        private void Update()
        {
            if (encounter == null) return;
            if (controls.GameplayInputEnabled && !wasPlaying)
            {
                if (skipNextGameplayBanner) skipNextGameplayBanner = false;
                else ShowNotice(encounter.Run.StageLabel);
            }
            wasPlaying = controls.GameplayInputEnabled;
            noticeRemaining = Mathf.Max(0f,noticeRemaining-Time.unscaledDeltaTime);
            bool showNotice = controls.GameplayInputEnabled || ChapterBannerActive;
            if (chapterReveal && noticeRemaining > 0f && showNotice)
            {
                chapterAge += Time.unscaledDeltaTime;
                RevealChapter();
                AnimateTitle();
            }
            noticeText.gameObject.SetActive(showNotice && noticeRemaining > 0f);
            if (noticeRemaining > 0f) noticeText.alpha = Mathf.Min(1f,noticeRemaining*4f);
            bool frozen = encounter.Run.FreezeMoves > 0;
            if(frozen&&!wasFrozen)
            {
                freezeAge=0f;Vector3 center=Camera.main.WorldToViewportPoint(player.position);
                freezeMaterial.SetVector("_Center",new Vector4(center.x,center.y,0f,0f));
            }
            wasFrozen=frozen;freezeAge+=Time.unscaledDeltaTime;
            freezeAlpha=Mathf.MoveTowards(freezeAlpha,frozen ? .12f : 0f,Time.unscaledDeltaTime*.8f);
            freezeMaterial.SetFloat("_Radius",Mathf.SmoothStep(0f,2.5f,freezeAge/.35f));
            freezeMaterial.SetFloat("_Aspect",Camera.main.aspect);
            freezeBadge.Update(frozen && controls.GameplayInputEnabled, encounter.Run.FreezeMoves, player.position);
            freezeTint.color = new Color(0.38f,0.1f,0.7f,freezeAlpha);
            UpdateProgress();
            bool shielded = encounter.Run.PersonalShield;
            if (shielded && !wasShielded) ShowShieldAppearance();
            wasShielded = shielded;
            shieldAge += Time.unscaledDeltaTime;
            personalShield.enabled = false;
            shieldRing.enabled = shielded && controls.GameplayInputEnabled;
            // Pops in over four coarse steps with a white flash, then shimmers in steps (dot-art timing).
            float shieldAppear = Mathf.Floor(Mathf.Clamp01(shieldAge / .3f) * 4f) / 4f;
            float flash = Mathf.Floor(Mathf.Clamp01(1f - shieldAge / .35f) * 4f) / 4f;
            float pulse = Mathf.Floor((.5f + .5f * Mathf.Sin(Time.unscaledTime * 3f)) * 3.99f) / 3f;
            shieldRing.transform.position = player.position + Vector3.back * .15f;
            shieldRing.transform.localScale = Vector3.one * Mathf.Lerp(.4f, 1f, shieldAppear);
            // Tinted through the (per-instance) material: URP hands SpriteRenderer.color to sprite
            // shaders as unity_SpriteColor, which the pixel ramp shader doesn't read.
            Color ring = Color.Lerp(ShieldItemColor, Color.white, .15f * pulse + .6f * flash);
            ring.a = shieldAppear;
            shieldRingMaterial.SetColor("_BaseColor", ring);
            if (hitRemaining > 0f)
            {
                hitRemaining -= Time.unscaledDeltaTime;
                properties.SetColor("_BaseColor",new Color(1f,0.15f,0.25f)); properties.SetColor("_Color",new Color(1f,0.15f,0.25f));
                playerRenderer.SetPropertyBlock(hitRemaining > 0f ? properties : null);
            }
        }
        private float TargetProgress => encounter.Run.IsInfinite ? 0f : Mathf.Clamp01(encounter.Run.Resolved / (float)RunState.EnemiesPerChapter);

        private void ResetProgress()
        {
            progressChapter = encounter.Run.Chapter;
            progressMode = encounter.Run.Mode;
            Color tint = ChapterTheme.Grid(progressChapter);
            float gray = tint.grayscale;
            tint = Color.Lerp(new Color(gray, gray, gray), tint, 0.12f);
            tint.a = progress.color.a;
            progress.color = tint;
            progress.fillAmount = progressFrom = progressTarget = TargetProgress;
            progressAge = ProgressDuration;
        }

        private void UpdateProgress()
        {
            float target = TargetProgress;
            if (progressChapter != encounter.Run.Chapter || progressMode != encounter.Run.Mode || target < progressTarget)
            {
                ResetProgress();
                return;
            }
            if (target != progressTarget)
            {
                progressFrom = progress.fillAmount;
                progressTarget = target;
                progressAge = 0f;
            }
            progressAge += Time.unscaledDeltaTime;
            progress.fillAmount = Mathf.Lerp(progressFrom, progressTarget, Mathf.SmoothStep(0f, 1f, progressAge / ProgressDuration));
        }

        private void OnDestroy()
        {
            if (encounter != null) { encounter.Run.Notice -= ShowNotice; encounter.PlayerDamaged -= Hit; }
            if (encounter != null) encounter.PickupCollected -= PickupFeedback;
            if (shieldRing != null) Destroy(shieldRing.gameObject);
            if (shieldRingMaterial != null) Destroy(shieldRingMaterial);
            freezeBadge?.Destroy();
            if (noticeText != null) noticeText.OnPreRenderText -= AnimateTitleMesh;
            if (controls != null) { controls.ActionNotice -= ShowNotice; controls.ActionTaken -= PlayNote;controls.ActionUndone-=UndoFeedback; }
            if (notes != null) foreach (AudioClip note in notes) if (note != null) Destroy(note);
            if(undoClip!=null)Destroy(undoClip);
            if(shieldPickupClip!=null)Destroy(shieldPickupClip);
            if(freezeTint!=null)freezeTint.material=originalFreezeMaterial;
            if(freezeMaterial!=null)Destroy(freezeMaterial);
        }
    }
}
