namespace FrogGame.Gameplay
{
    using UnityEngine;
    using FrogGame.Core;

    /// <summary>
    /// Projectile script that moves in a direction and damages enemies or bounces off obstacles and shields.
    /// Ignores obstacle colliders overlapping the spawn point at launch so firing flush against walls/trees works in all 4 directions.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    [RequireComponent(typeof(Collider2D))]
    public class Arrow : MonoBehaviour
    {
        [Header("Projectile Settings")]
        [SerializeField] private float speed = 12f;
        [SerializeField] private int damage = 1;
        [SerializeField] private float maxLifetime = 3f;
        [SerializeField] private float destroyAudioDelay = 2f;
        [SerializeField] private GameObject pickupArrowPrefab;

        [Header("Spawn Wall Clearance")]
        [Tooltip("Radius around the spawn point used to ignore overlapping wall/tree colliders at launch.")]
        [SerializeField] private float spawnOverlapRadius = 0.35f;

        [Header("Knockback Settings")]
        [SerializeField] private float knockbackForce = 6f;
        [SerializeField] private float knockbackDuration = 0.15f;

        [Header("Collision Layers")]
        [SerializeField] private LayerMask obstacleLayer;
        [SerializeField] private LayerMask enemyLayer;
        [SerializeField] private LayerMask shieldLayer;

        private Rigidbody2D rb;
        private Collider2D col;
        private SpriteRenderer spriteRenderer;
        private bool hasHit;

        private void Awake()
        {
            rb = GetComponent<Rigidbody2D>();
            col = GetComponent<Collider2D>();
            spriteRenderer = GetComponentInChildren<SpriteRenderer>();
        }

        private void Start()
        {
            Destroy(gameObject, maxLifetime);
        }

        /// <summary>
        /// Initializes arrow velocity, rotation direction, and ignores obstacle colliders overlapping the spawn origin.
        /// </summary>
        public void Setup(Vector2 direction)
        {
            Vector2 normalizedDir = direction.normalized;

            rb.linearVelocity = normalizedDir * speed;

            float angle = Mathf.Atan2(normalizedDir.y, normalizedDir.x) * Mathf.Rad2Deg;
            transform.rotation = Quaternion.Euler(0f, 0f, angle);

            IgnoreSpawnOverlappingObstacles();
        }

        private void IgnoreSpawnOverlappingObstacles()
        {
            if (col == null) return;

            Collider2D[] initialOverlaps = Physics2D.OverlapCircleAll(transform.position, spawnOverlapRadius, obstacleLayer);
            for (int i = 0; i < initialOverlaps.Length; i++)
            {
                Collider2D overlapCol = initialOverlaps[i];
                if (overlapCol == null || overlapCol == col) continue;

                // Do not ignore destructible props (bushes/grass) or enemy shields
                if (overlapCol.GetComponent<Destroyable>() != null) continue;
                if (((1 << overlapCol.gameObject.layer) & shieldLayer) != 0) continue;

                Physics2D.IgnoreCollision(col, overlapCol, true);
            }
        }

        private void OnTriggerEnter2D(Collider2D collision)
        {
            ProcessCollision(collision);
        }

        private void ProcessCollision(Collider2D collision)
        {
            if (hasHit) return;

            int colLayer = 1 << collision.gameObject.layer;
            bool isObstacle = (colLayer & obstacleLayer) != 0;
            bool isShield = (colLayer & shieldLayer) != 0;

            // 1. Check if hit obstacle, wall, or enemy shield
            if (isObstacle || isShield)
            {
                hasHit = true;

                bool isDestroyable = collision.GetComponent<Destroyable>() != null;

                if (!isDestroyable)
                {
                    PlayImpactAudio(collision, colLayer);
                }

                SpawnPickup();
                DisableAndDelayedDestroy();

                return;
            }

            // 2. Check if hit enemy body directly
            if ((colLayer & enemyLayer) != 0)
            {
                hasHit = true;

                if (collision.TryGetComponent<IKnockbackable>(out var knockbackable))
                {
                    Vector2 knockbackDir = rb.linearVelocity != Vector2.zero
                        ? rb.linearVelocity.normalized
                        : (Vector2)(collision.transform.position - transform.position).normalized;

                    knockbackable.ApplyKnockback(knockbackDir, knockbackForce, knockbackDuration);
                }

                IDamageable damageable = collision.GetComponent<IDamageable>();

                if (damageable != null)
                {
                    damageable.TakeDamage(damage);
                }

                DisableAndDelayedDestroy();
            }
        }

        private void SpawnPickup()
        {
            if (pickupArrowPrefab != null)
            {
                Instantiate(pickupArrowPrefab, transform.position, Quaternion.identity);
            }
        }

        private void PlayImpactAudio(Collider2D collision, int colLayer)
        {
            if (AudioManager.Instance == null) return;

            SurfaceType hitSurface = SurfaceType.Wood;

            if ((colLayer & shieldLayer) != 0)
            {
                hitSurface = SurfaceType.Metal;
            }
            else if (SurfaceDetectorManager.Instance != null)
            {
                Vector2 impactPoint = collision.ClosestPoint(transform.position);
                hitSurface = SurfaceDetectorManager.Instance.GetSurfaceFromCollider(collision, impactPoint, rb.linearVelocity);
            }

            switch (hitSurface)
            {
                case SurfaceType.Grass:
                    AudioManager.Instance.SetArrowHitGrass(gameObject);
                    break;
                case SurfaceType.Metal:
                    AudioManager.Instance.SetArrowHitMetal(gameObject);
                    break;
                case SurfaceType.Wood:
                    AudioManager.Instance.SetArrowHitWood(gameObject);
                    break;
            }

            AudioManager.Instance.PlayPlayerArrowHit(gameObject);
        }

        /// <summary>
        /// Disables visuals and physics immediately while keeping the GameObject alive briefly so Wwise finishes playing the emitter audio.
        /// </summary>
        private void DisableAndDelayedDestroy()
        {
            if (col != null) col.enabled = false;
            if (spriteRenderer != null) spriteRenderer.enabled = false;

            rb.linearVelocity = Vector2.zero;
            rb.simulated = false;

            Destroy(gameObject, destroyAudioDelay);
        }
    }
}