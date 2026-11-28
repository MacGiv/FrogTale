namespace FrogGame.Gameplay
{
    using System.Collections;
    using UnityEngine;

    /// <summary>
    /// Trigger-based moving platform for top-down gameplay.
    /// Supports bi-directional or one-way travel, optional containment colliders while moving,
    /// and auto-boarding at scene start for level-entry boat transitions.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    [RequireComponent(typeof(Collider2D))]
    public class MovingPlatform : MonoBehaviour
    {
        public enum PlatformMode { Always, OnTrigger }

        [Header("Movement Settings")]
        [SerializeField] private Transform pointA;
        [SerializeField] private Transform pointB;
        [SerializeField] private float speed = 2.5f;
        [SerializeField] private float waitTimeAtWaypoints = 0.5f;
        [SerializeField] private PlatformMode mode = PlatformMode.Always;
        [Tooltip("If enabled, the platform stays permanently at Point B upon arrival.")]
        [SerializeField] private bool oneWay = false;

        [Header("Boat / Level Transition Settings")]
        [Tooltip("Parent GameObject holding solid perimeter colliders to keep the player inside the boat while moving.")]
        [SerializeField] private GameObject boundaryCollidersContainer;
        [Tooltip("If enabled, starts at Point A with the player already aboard, moving automatically to Point B with containment active.")]
        [SerializeField] private bool startWithPlayerBoarded = false;
        [Tooltip("Optional transition trigger fired automatically when reaching Point B.")]
        [SerializeField] private LevelTransitionTrigger arrivalSceneTrigger;

        [Header("3x3 Center Tile Detection")]
        [Tooltip("Max distance from platform center (0,0) to consider the player is on the center tile.")]
        [SerializeField] private float centerTileRadius = 0.7f;

        private Rigidbody2D rb;
        private Vector3 targetPosition;
        private Vector3 currentOrigin;

        private Transform playerTransform;
        private Rigidbody2D playerRb;
        private PlayerBrain playerBrain;
        private PlayerWaterDetector playerWaterDetector;
        private bool isPlayerOnPlatform = false;
        private bool isHeadingToB = true;
        private bool isMoving = false;
        private bool isWaiting = false;
        private bool isMovingAudioPlaying = false;
        private bool hasCompletedOneWay = false;
        private float postRespawnCooldown = 0f;

        public PlatformMode Mode => mode;
        public Vector3 CurrentOrigin => currentOrigin;
        public Vector3 TargetPosition => targetPosition;

        private void Awake()
        {
            rb = GetComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Kinematic;
            rb.useFullKinematicContacts = true;

            SetBoundaryCollidersActive(false);
        }

        private void OnEnable()
        {
            PlayerDrownState.OnPlayerDrowned += HandlePlayerDrowned;
        }

        private void OnDisable()
        {
            PlayerDrownState.OnPlayerDrowned -= HandlePlayerDrowned;
            StopMovementAudio();
        }

        private void Start()
        {
            if (pointA != null && pointB != null)
            {
                isHeadingToB = true;
                currentOrigin = pointA.position;
                targetPosition = pointB.position;
            }

            ResetToCurrentOrigin();

            if (startWithPlayerBoarded)
            {
                BeginBoardedJourney();
            }
        }

        private void Update()
        {
            if (postRespawnCooldown > 0f)
            {
                postRespawnCooldown -= Time.deltaTime;
            }
        }

        /// <summary>
        /// Starts the platform immediately with the player locked inside until reaching Point B.
        /// </summary>
        public void BeginBoardedJourney()
        {
            GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
            if (playerObj != null)
            {
                playerTransform = playerObj.transform;
                playerRb = playerObj.GetComponent<Rigidbody2D>();
                playerBrain = playerObj.GetComponent<PlayerBrain>();
                playerWaterDetector = playerObj.GetComponent<PlayerWaterDetector>();
                isPlayerOnPlatform = true;
            }

            hasCompletedOneWay = false;
            isWaiting = false;
            isMoving = true;
            SetBoundaryCollidersActive(true);
            StartMovementAudio();
        }

        private void HandlePlayerDrowned()
        {
            isPlayerOnPlatform = false;
            playerTransform = null;
            playerRb = null;
            playerBrain = null;
            playerWaterDetector = null;

            postRespawnCooldown = 0.35f;

            if (mode == PlatformMode.OnTrigger)
            {
                ResetToCurrentOrigin();
            }
        }

        /// <summary>
        /// Resets the platform to the starting shore of its current journey leg and clears pending physics motion.
        /// </summary>
        public void ResetToCurrentOrigin()
        {
            StopAllCoroutines();
            isWaiting = false;
            isMoving = (mode == PlatformMode.Always) && !hasCompletedOneWay;

            if (pointA != null && pointB != null)
            {
                currentOrigin = isHeadingToB ? pointA.position : pointB.position;
                targetPosition = isHeadingToB ? pointB.position : pointA.position;
            }

            rb.linearVelocity = Vector2.zero;
            rb.angularVelocity = 0f;
            transform.position = currentOrigin;
            rb.position = currentOrigin;
            Physics2D.SyncTransforms();

            SetBoundaryCollidersActive(isMoving && mode == PlatformMode.OnTrigger);

            if (isMoving)
            {
                StartMovementAudio();
            }
            else
            {
                StopMovementAudio();
            }
        }

        private void FixedUpdate()
        {
            if (!isMoving || isWaiting || pointA == null || pointB == null) return;

            Vector2 currentRbPos = rb.position;
            Vector2 newPos = Vector2.MoveTowards(currentRbPos, targetPosition, speed * Time.fixedDeltaTime);
            Vector2 platformDelta = newPos - currentRbPos;

            rb.MovePosition(newPos);

            if (isPlayerOnPlatform && platformDelta != Vector2.zero)
            {
                if (playerRb != null)
                {
                    playerRb.position += platformDelta;
                }
                else if (playerTransform != null)
                {
                    playerTransform.position += (Vector3)platformDelta;
                }
            }

            if (Vector2.Distance(newPos, targetPosition) <= 0.01f)
            {
                rb.linearVelocity = Vector2.zero;
                transform.position = targetPosition;
                rb.position = targetPosition;
                OnWaypointReached();
            }
        }

        private void OnWaypointReached()
        {
            bool arrivedAtB = isHeadingToB;

            isHeadingToB = !isHeadingToB;
            currentOrigin = isHeadingToB ? pointA.position : pointB.position;
            targetPosition = isHeadingToB ? pointB.position : pointA.position;

            if ((mode == PlatformMode.OnTrigger || oneWay) && isPlayerOnPlatform && playerWaterDetector != null)
            {
                playerWaterDetector.UpdateSafeRespawnNear(currentOrigin);
            }

            StopMovementAudio();

            if (oneWay && arrivedAtB)
            {
                hasCompletedOneWay = true;
                isMoving = false;
                isWaiting = false;
                SetBoundaryCollidersActive(false);

                if (arrivalSceneTrigger != null)
                {
                    arrivalSceneTrigger.LoadNextLevel();
                }
                return;
            }

            if (mode == PlatformMode.OnTrigger)
            {
                isMoving = false;
                SetBoundaryCollidersActive(false);
            }

            StartCoroutine(WaypointCooldownRoutine());
        }

        private IEnumerator WaypointCooldownRoutine()
        {
            isWaiting = true;
            yield return new WaitForSeconds(waitTimeAtWaypoints);
            isWaiting = false;

            if (isMoving)
            {
                StartMovementAudio();
            }
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (!other.CompareTag("Player")) return;

            CachePlayerReferences(other);
            if (IsPlayerDrowning()) return;

            isPlayerOnPlatform = true;
        }

        private void OnTriggerStay2D(Collider2D other)
        {
            if (!other.CompareTag("Player")) return;

            CachePlayerReferences(other);
            if (IsPlayerDrowning()) return;

            isPlayerOnPlatform = true;

            if (hasCompletedOneWay) return;

            if (mode == PlatformMode.OnTrigger && !isMoving && !isWaiting && postRespawnCooldown <= 0f)
            {
                float distanceToCenter = Vector2.Distance(other.transform.position, transform.position);

                if (distanceToCenter <= centerTileRadius)
                {
                    isMoving = true;
                    SetBoundaryCollidersActive(true);
                    StartMovementAudio();

                    if (AudioManager.Instance != null)
                    {
                        AudioManager.Instance.PlayEnvPlatformPlayer(gameObject);
                    }
                }
            }
        }

        private void OnTriggerExit2D(Collider2D other)
        {
            if (!other.CompareTag("Player")) return;

            isPlayerOnPlatform = false;
            playerTransform = null;
            playerRb = null;
            playerBrain = null;
            playerWaterDetector = null;
        }

        private void SetBoundaryCollidersActive(bool active)
        {
            if (boundaryCollidersContainer != null)
            {
                boundaryCollidersContainer.SetActive(active);
            }
        }

        private void CachePlayerReferences(Collider2D playerCollider)
        {
            if (playerTransform != playerCollider.transform)
            {
                playerTransform = playerCollider.transform;
                playerRb = playerCollider.attachedRigidbody;
                playerBrain = playerCollider.GetComponentInParent<PlayerBrain>();
                playerWaterDetector = playerCollider.GetComponentInParent<PlayerWaterDetector>();
            }
        }

        private bool IsPlayerDrowning()
        {
            return playerBrain != null && playerBrain.FSM != null && playerBrain.FSM.CurrentState is PlayerDrownState;
        }

        private void StartMovementAudio()
        {
            if (!isMovingAudioPlaying && AudioManager.Instance != null)
            {
                AudioManager.Instance.PlayEnvPlatform(gameObject);
                isMovingAudioPlaying = true;
            }
        }

        private void StopMovementAudio()
        {
            if (isMovingAudioPlaying && AudioManager.Instance != null)
            {
                AudioManager.Instance.StopEnvPlatform(gameObject);
                isMovingAudioPlaying = false;
            }
        }

        private void OnDrawGizmos()
        {
            if (pointA != null && pointB != null)
            {
                Gizmos.color = Color.cyan;
                Gizmos.DrawLine(pointA.position, pointB.position);
                Gizmos.DrawWireSphere(pointA.position, 0.3f);
                Gizmos.DrawWireSphere(pointB.position, 0.3f);
            }

            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(transform.position, centerTileRadius);
        }
    }
}