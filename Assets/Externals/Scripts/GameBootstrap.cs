using UnityEngine;

namespace FourCore
{
    [DefaultExecutionOrder(-100)]
    public sealed class GameBootstrap : MonoBehaviour
    {
        [SerializeField] private Color backgroundColor = new(0.008f, 0.014f, 0.032f, 1f);
        [Header("Gameplay prefabs")]
        [SerializeField] private PlayerView playerPrefab;
        [SerializeField] private CoreView corePrefab;
        [SerializeField] private GameObject shieldPrefab;
        [SerializeField] private EnemyView[] enemyPrefabs;
        [SerializeField] private ScorePopup scorePopupPrefab;
        [Header("Scene HUD")]
        [SerializeField] private ScoreHud scoreHud;
        [SerializeField] private GameFlowController gameFlow;
        [Header("Run features")]
        [SerializeField] private PickupView pickupViewPrefab;
        [SerializeField] private BossView bossViewPrefab;
        [SerializeField] private RunPresentation runPresentation;
        [SerializeField] private AmbientView ambientPrefab;

        private void Awake()
        {
            // Set the startup view before the first frame, including while the sheet loads.
            ConfigureCamera();
            if (gameFlow != null) gameFlow.PrepareStartupUI();
        }

        private System.Collections.IEnumerator Start()
        {
            // Fetch once per Play session, before constructing any gameplay state.
            yield return GameBalance.LoadForPlay();
            if (playerPrefab == null || corePrefab == null || shieldPrefab == null ||
                scoreHud == null || enemyPrefabs == null || enemyPrefabs.Length == 0)
            {
                Debug.LogError("Assign gameplay prefabs and scene HUD references on GameBootstrap.", this);
                enabled = false;
                yield break;
            }

            gameObject.name = "GameRoot";

            CoreState coreState = new();
            ScoreState scoreState = new();
            BoardState boardState = new(coreState);
            PlayerState playerState = new(GameConfig.PlayerStart);
            PlayerEnergyState playerEnergyState = new(coreState.AliveCount);
            ShieldState shieldState = new(GameConfig.MaxShieldCount);

            Transform boardRoot = CreateContainer("Board", transform);
            Transform entitiesRoot = CreateContainer("Entities", transform);
            Transform shieldsRoot = CreateContainer("Shields", transform);
            Transform enemiesRoot = CreateContainer("Enemies", entitiesRoot);

            BoardView boardView = boardRoot.gameObject.AddComponent<BoardView>();
            TurnManager turnManager = GetOrAddComponent<TurnManager>(gameObject);
            boardView.Initialize();

            CoreView coreView = Instantiate(corePrefab, boardRoot, false);
            coreView.name = "Core";
            coreView.Initialize(coreState);

            ShieldView shieldView = shieldsRoot.gameObject.AddComponent<ShieldView>();
            shieldView.Initialize(shieldPrefab);

            PlayerView playerView = Instantiate(playerPrefab, entitiesRoot, false);
            playerView.name = "Player";
            PlayerController playerController = playerView.GetComponent<PlayerController>();
            playerView.Initialize(playerState);
            playerController.Initialize(
                boardState,
                playerState,
                playerView,
                playerEnergyState,
                shieldState,
                shieldView,
                turnManager);

            EnemyManager enemyManager = enemiesRoot.gameObject.AddComponent<EnemyManager>();
            CoreLinkView links = coreView.GetComponent<CoreLinkView>();
            if (links != null) links.Initialize(coreState, coreView, playerView.transform, playerController, gameFlow);
            if(links!=null)links.SetRun(enemyManager.Run);
            if(links!=null)links.SetEnergy(playerEnergyState);
            enemyManager.Initialize(
                coreState,
                coreView,
                playerState,
                playerEnergyState,
                shieldState,
                shieldView,
                turnManager,
                scoreState,
                enemyPrefabs,
                scorePopupPrefab,
                startImmediately: gameFlow == null);
            PickupView pickups = pickupViewPrefab != null ? Instantiate(pickupViewPrefab,entitiesRoot,false) : null;
            BossView boss = bossViewPrefab != null ? Instantiate(bossViewPrefab,entitiesRoot,false) : null;
            enemyManager.ConfigureFeatures(pickups,boss);
            if(ambientPrefab!=null)Instantiate(ambientPrefab,transform,false).Initialize(enemyManager);
            playerController.SetEncounter(enemyManager);
            enemyManager.ConfigurePortals(playerController);
            if (runPresentation != null) runPresentation.Initialize(enemyManager,playerController,playerView);

            scoreHud.Initialize(scoreState);
            playerController.SetUndoHistory(new TurnUndoHistory(
                playerState, playerView, playerEnergyState, coreState, coreView,
                shieldState, shieldView, scoreState, turnManager, enemyManager));
            if (gameFlow != null)
                gameFlow.Initialize(Camera.main, playerView.transform, boardView, coreView.gameObject, playerController, enemyManager,
                    scoreState,runPresentation,transform);
        }

        private void ConfigureCamera()
        {
            Camera camera = Camera.main;
            if (camera == null)
            {
                GameObject cameraObject = new("Main Camera");
                cameraObject.tag = "MainCamera";
                camera = cameraObject.AddComponent<Camera>();
            }

            camera.orthographic = true;
            camera.orthographicSize = 12.5f;
            camera.transform.SetPositionAndRotation(new Vector3(0f, 0f, -10f), Quaternion.identity);
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = backgroundColor;
        }

        private static T GetOrAddComponent<T>(GameObject target) where T : Component
        {
            T component = target.GetComponent<T>();
            return component != null ? component : target.AddComponent<T>();
        }

        private static Transform CreateContainer(string containerName, Transform parent)
        {
            GameObject container = new(containerName);
            container.transform.SetParent(parent, false);
            return container.transform;
        }
    }
}
