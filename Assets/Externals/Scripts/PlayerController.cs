using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace FourCore
{
    public sealed class PlayerController : MonoBehaviour
    {
        [Header("Held movement")]
        [SerializeField, Min(0f)] private float initialRepeatDelay = 0.45f;
        [SerializeField, Min(0.02f)] private float repeatInterval = 0.075f;

        private BoardState boardState;
        private PlayerState playerState;
        private PlayerView playerView;
        private PlayerEnergyState playerEnergyState;
        private ShieldState shieldState;
        private ShieldView shieldView;
        private TurnManager turnManager;
        private TurnUndoHistory undoHistory;
        private EnemyManager encounter;
        public event System.Action<string> ActionNotice;
        public event System.Action ActionTaken;
        public event System.Action ActionUndone;
        public void SetEncounter(EnemyManager encounter) => this.encounter = encounter;
        public bool GameplayInputEnabled { get; private set; } = true;
        public bool PresentationInputLocked { get; private set; }
        // Set by the pause menu. Kept apart from GameplayInputEnabled so resuming doesn't replay
        // the "input just came back" presentation (stage notice, etc.).
        public bool Paused
        {
            get => paused;
            set { if (paused && !value) resumedFrame = Time.frameCount; paused = value; }
        }
        private bool paused;
        private int resumedFrame = -1;   // the key that closed the pause menu must not also act in play
        public void SetPresentationInputLock(bool locked) => PresentationInputLocked = locked;

        public void SetGameplayInput(bool enabled)
        {
            GameplayInputEnabled = enabled;
            ResetHeldInput();
        }
        private KeyControl heldKey;
        private Vector2Int heldDirection;
        private float nextRepeatTime;

        public Vector2Int CurrentLogicalPosition =>
            playerState == null ? Vector2Int.zero : new Vector2Int(playerState.Position.X, playerState.Position.Y);

        public int CurrentTurn => turnManager == null ? 0 : turnManager.CurrentTurn;

        public void SetUndoHistory(TurnUndoHistory history) => undoHistory = history;

        public bool TryUndo()
        {
            if (!GameplayInputEnabled) return false;
            ResetHeldInput();
            bool restored = undoHistory != null && undoHistory.TryUndo();
            if (!restored) Debug.Log("[UNDO] No earlier turn available (maximum 5 turns).");
            if(restored)ActionUndone?.Invoke();else ActionNotice?.Invoke("NO UNDO");
            return restored;
        }

        public void Initialize(
            BoardState board,
            PlayerState state,
            PlayerView view,
            PlayerEnergyState energy,
            ShieldState shields,
            ShieldView shieldsView,
            TurnManager turns)
        {
            boardState = board;
            playerState = state;
            playerView = view;
            playerEnergyState = energy;
            shieldState = shields;
            shieldView = shieldsView;
            turnManager = turns;
        }

        private void Update()
        {
            if (!GameplayInputEnabled) return;
            if (Paused || Time.frameCount == resumedFrame) { ResetHeldInput(); return; }
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null)
            {
                ResetHeldInput();
                return;
            }

            if (keyboard.zKey.wasPressedThisFrame)
            {
                TryUndo();
                return;
            }

            if (PresentationInputLocked) return;

            if (keyboard.eKey.wasPressedThisFrame)
            { TryDropPortal(); ResetHeldInput(); return; }

            if (keyboard.xKey.wasPressedThisFrame)
            { TryWait(); ResetHeldInput(); return; }

            if (keyboard.spaceKey.wasPressedThisFrame)
            {
                TryToggleShield();
                ResetHeldInput();
                return;
            }

            if (TryStartHeldMove(keyboard.upArrowKey, Vector2Int.up) ||
                TryStartHeldMove(keyboard.downArrowKey, Vector2Int.down) ||
                TryStartHeldMove(keyboard.leftArrowKey, Vector2Int.left) ||
                TryStartHeldMove(keyboard.rightArrowKey, Vector2Int.right))
            {
                return;
            }

            if (heldKey == null || !heldKey.isPressed)
            {
                ResetHeldInput();
                return;
            }

            if (Time.unscaledTime < nextRepeatTime)
            {
                return;
            }

            TryMove(heldDirection);
            nextRepeatTime = Time.unscaledTime + repeatInterval;
        }

        private bool TryStartHeldMove(KeyControl key, Vector2Int direction)
        {
            if (!key.wasPressedThisFrame)
            {
                return false;
            }

            heldKey = key;
            heldDirection = direction;
            nextRepeatTime = Time.unscaledTime + initialRepeatDelay;
            TryMove(direction);
            return true;
        }

        private void ResetHeldInput()
        {
            heldKey = null;
            heldDirection = Vector2Int.zero;
            nextRepeatTime = 0f;
        }

        public bool TryMove(Vector2Int movement)
        {
            if (!GameplayInputEnabled || PresentationInputLocked) return false;
            if (boardState == null || playerState == null || movement.sqrMagnitude != 1)
            {
                return false;
            }

            GridPosition destination = playerState.Position.Offset(movement);
            if (!boardState.CanPlayerEnter(destination) || (encounter != null && encounter.BossOccupies(destination)))
            {
                return false;
            }

            undoHistory?.RecordBeforeMove();
            if (encounter != null) destination = encounter.ResolvePortalEntry(destination);
            playerState.MoveTo(destination, movement);
            playerView.Apply(playerState);
            encounter?.CollectPickup();
            turnManager.CompletePlayerAction();
            ActionTaken?.Invoke();
            return true;
        }

        public bool TryWait()
        {
            if (!GameplayInputEnabled || PresentationInputLocked || turnManager == null) return false;
            undoHistory?.RecordBeforeMove();
            turnManager.CompletePlayerAction(PlayerActionKind.Wait);
            ActionTaken?.Invoke(); return true;
        }

        public bool TryToggleShield()
        {
            if (!GameplayInputEnabled || PresentationInputLocked) return false;
            if (playerState == null || playerEnergyState == null || shieldState == null || shieldView == null)
            {
                return false;
            }

            GridPosition position = playerState.Position;
            if (encounter != null && !encounter.CanPlaceShield(position)) return false;
            bool changed;
            if (shieldState.Contains(position))
            {
                changed = shieldState.TryRemove(position);
                if (changed)
                {
                    playerEnergyState.TryRestore(shieldState.Count);
                    encounter?.ShieldRecalled(position);
                }
            }
            else
            {
                if (!playerEnergyState.TrySpend())
                {
                    ActionNotice?.Invoke("NO ENERGY");
                    return false;
                }

                changed = shieldState.TryAdd(position);
                if (!changed)
                {
                    playerEnergyState.TryRestore(shieldState.Count);
                }
                else encounter?.ShieldPlaced(position);
            }

            if (!changed)
            {
                return false;
            }

            shieldView.Apply(shieldState);
            ActionTaken?.Invoke();
            return true;
        }

        public bool TryDropPortal()
        {
            if (!GameplayInputEnabled || PresentationInputLocked || encounter == null ||
                !encounter.CanDropPortal(playerState.Position)) return false;
            undoHistory?.RecordBeforeMove();
            if (!encounter.DropPortal(playerState.Position)) return false;
            turnManager.CompletePlayerAction(PlayerActionKind.Wait); ActionTaken?.Invoke(); ResetHeldInput();
            return true;
        }
    }
}
