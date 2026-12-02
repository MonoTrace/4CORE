using System;
using System.Collections;
using UnityEngine;

namespace FourCore
{
    [DisallowMultipleComponent]
    public sealed class SplashLogo : MonoBehaviour
    {
        public enum Phase { Hidden, FadingIn, White, Rising, Slamming, Impact, ColorHold, FadingToBlack, Black, Fading, Complete }
        [SerializeField] private UnityEngine.UI.Image[] pieces;
        [SerializeField] private UnityEngine.UI.Image movingPiece;
        [SerializeField] private CanvasGroup revealGroup;
        [SerializeField] private CanvasGroup transitionGroup;
        [Header("Timing (unscaled seconds)")]
        [SerializeField, Min(0f)] private float initialDelaySeconds = 0.15f;
        [SerializeField, Min(0f)] private float fadeInSeconds = 0.65f;
        [SerializeField, Min(0f)] private float whiteHoldSeconds = 0.55f;
        [SerializeField, Min(0f)] private float riseSeconds = 0.4f;
        [SerializeField, Min(0f)] private float slamSeconds = 0.12f;
        [SerializeField, Min(0f)] private float impactSeconds = 0.18f;
        [SerializeField, Min(0f)] private float colorHoldSeconds = 0.65f;
        [SerializeField, Min(0f)] private float fadeSeconds = 0.65f;
        [SerializeField, Min(0f)] private float blackHoldSeconds = 0.15f;
        [SerializeField, Min(0f)] private float liftHeight = 14f;
        public Phase CurrentPhase { get; private set; }
        private static readonly int Whiten = Shader.PropertyToID("_Whiten");
        private Material logoMaterial;
        private Vector3 restPosition, restScale, rootPosition;

        private void Awake()
        {
            // Overlay UI stays sharp and survives the scene switch without a camera handoff.
            logoMaterial = new Material(pieces[0].material);
            foreach (var piece in pieces) piece.material = logoMaterial;
            restPosition = movingPiece.transform.localPosition;
            restScale = movingPiece.transform.localScale;
            rootPosition = transform.localPosition;
            SetWhite(1f);
            revealGroup.alpha = 0f;
            transitionGroup.alpha = 1f;
            CurrentPhase = Phase.Hidden;
        }

        public IEnumerator PlayIntro()
        {
            yield return new WaitForSecondsRealtime(initialDelaySeconds);
            CurrentPhase = Phase.FadingIn;
            yield return Tween(fadeInSeconds, t => revealGroup.alpha = Mathf.SmoothStep(0f, 1f, t));
            CurrentPhase = Phase.White;
            yield return new WaitForSecondsRealtime(whiteHoldSeconds);
            CurrentPhase = Phase.Rising;
            yield return Tween(riseSeconds, t =>
                movingPiece.transform.localPosition = restPosition + Vector3.up * (liftHeight * Mathf.SmoothStep(0f, 1f, t)));
            CurrentPhase = Phase.Slamming;
            yield return Tween(slamSeconds, t =>
                movingPiece.transform.localPosition = restPosition + Vector3.up * (liftHeight * (1f - t * t * t)));
            movingPiece.transform.localPosition = restPosition;
            CurrentPhase = Phase.Impact;
            SetWhite(0f);
            ChipSfx.Play(ChipSfx.Sound.BossShieldHit, 0.45f, 0.8f);
            yield return Tween(impactSeconds, t =>
            {
                float spring = Mathf.Sin(t * Mathf.PI * 2f) * (1f - t);
                movingPiece.transform.localScale = Vector3.Scale(restScale, new Vector3(1f + .12f * (1f - t), 1f - .25f * (1f - t), 1f));
                transform.localPosition = rootPosition + Vector3.down * (4f * spring);
            });
            movingPiece.transform.localScale = restScale;
            transform.localPosition = rootPosition;
            CurrentPhase = Phase.ColorHold;
            yield return new WaitForSecondsRealtime(colorHoldSeconds);
        }

        public IEnumerator FadeToBlack()
        {
            CurrentPhase = Phase.FadingToBlack;
            yield return Tween(fadeSeconds, t => revealGroup.alpha = 1f - Mathf.SmoothStep(0f, 1f, t));
            CurrentPhase = Phase.Black;
            yield return new WaitForSecondsRealtime(blackHoldSeconds);
        }

        public IEnumerator FadeOut()
        {
            CurrentPhase = Phase.Fading;
            yield return Tween(fadeSeconds, t =>
            {
                transitionGroup.alpha = 1f - Mathf.SmoothStep(0f, 1f, t);
            });
            CurrentPhase = Phase.Complete;
        }

        private void SetWhite(float amount)
        {
            logoMaterial.SetFloat(Whiten, amount);
        }

        private void OnDestroy()
        {
            if (logoMaterial != null) Destroy(logoMaterial);
        }

        private static IEnumerator Tween(float seconds, Action<float> apply)
        {
            float elapsed = 0f;
            apply(0f);
            while (elapsed < seconds)
            {
                yield return null;
                elapsed += Time.unscaledDeltaTime;
                apply(seconds > 0f ? Mathf.Clamp01(elapsed / seconds) : 1f);
            }
            apply(1f);
        }
    }
}
