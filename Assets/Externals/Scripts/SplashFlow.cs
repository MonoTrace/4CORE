using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FourCore
{
    [DisallowMultipleComponent]
    public sealed class SplashFlow : MonoBehaviour
    {
        [SerializeField] private string gameScenePath = "Assets/Externals/Scenes/GameScene.unity";
        [SerializeField, Min(0f)] private float minimumDisplaySeconds = 0.75f;
        [SerializeField] private SplashLogo logo;

        private void Awake()
        {
            DontDestroyOnLoad(gameObject);
            if (logo != null) DontDestroyOnLoad(logo.transform.root.gameObject);
        }

        private IEnumerator Start()
        {
            if (!Application.CanStreamedLevelBeLoaded(gameScenePath))
            {
                Debug.LogError("[SplashFlow] Add the game scene to the enabled build scene list: " + gameScenePath, this);
                yield break;
            }

            float started = Time.realtimeSinceStartup;
            // Let the splash render before starting the request, even when using defaults.
            yield return null;
            // Download while the logo plays. Hold the colored logo if data is still pending.
            Coroutine dataLoad = StartCoroutine(GameBalance.LoadForPlay());
            if (logo != null) yield return logo.PlayIntro();
            yield return dataLoad;

            while (Time.realtimeSinceStartup - started < minimumDisplaySeconds)
                yield return null;

            // Fade to a fully black frame before switching scenes. Keep the logo hidden afterward.
            if (logo != null) yield return logo.FadeToBlack();
            // Activate the game under black, then fade the black overlay away.
            yield return SceneManager.LoadSceneAsync(gameScenePath, LoadSceneMode.Single);
            while (GameFlowControllerPresentButNotInitialized()) yield return null;
            yield return null;
            if (logo != null) yield return logo.FadeOut();
            if (logo != null) Destroy(logo.transform.root.gameObject);
            Destroy(gameObject);
        }

        private static bool GameFlowControllerPresentButNotInitialized()
        {
            var flow = FindAnyObjectByType<GameFlowController>();
            return flow != null && !flow.IsInitialized;
        }
    }
}
