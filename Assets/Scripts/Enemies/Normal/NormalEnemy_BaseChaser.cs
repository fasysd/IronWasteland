using IronWasteland.Enemies.Navigation;
using UnityEngine;

namespace IronWasteland.Enemies.Normal
{
    public enum NormalEnemyState
    {
        Idle,              // Không có mục tiêu
        Chasing,           // Đang bám đuổi để mục tiêu nằm trong bán kính A
        StandStillInB      // Mục tiêu nằm trong B nhưng không tìm thấy đường vào A (hoặc đã nằm trong A)
    }

    /// <summary>
    /// Lớp cơ sở cho các Normal Enemy có logic di chuyển và tìm đường A* theo bán kính A và B.
    /// </summary>
    [RequireComponent(typeof(EnemyMovementAgent))]
    public abstract class NormalEnemy_BaseChaser : NormalEnemyBrain
    {
        [Header("Engagement Ranges (Bán kính A và B)")]
        [Tooltip("Bán kính A: Phạm vi tiếp cận mong muốn (khi mục tiêu vào tầm A thì dừng lại).")]
        [SerializeField, Min(0.1f)] protected float radiusA = 2f;

        [Tooltip("Bán kính B (B >= A): Khi mục tiêu vượt ra ngoài B thì tìm đường để đưa mục tiêu vào trong tầm A.")]
        [SerializeField, Min(0.1f)] protected float radiusB = 5f;

        [Header("Layers")]
        [SerializeField] protected LayerMask terrainLayer;
        [SerializeField] protected LayerMask enemyLayer;
        [SerializeField] protected LayerMask tankLayer;

        [Header("Navigation Settings")]
        [SerializeField, Range(0.2f, 1f)] protected float pathNodeSize = 0.5f;
        [SerializeField, Range(0.1f, 1f)] protected float repathInterval = 0.25f;

        [Tooltip("Độ ưu tiên né kẻ địch khác (penalty) trên lưới A*. 0 = không né, đi xuyên qua.")]
        [SerializeField, Min(0f)] protected float enemyAvoidancePenalty = 1.5f;

        [Tooltip("Bán kính cảm quan của agent khi làm mịn đường đi.")]
        [SerializeField, Min(0.05f)] protected float agentPathRadius = 0.3f;

        [Header("Debug & Runtime State")]
        [SerializeField, ReadOnly] protected NormalEnemyState currentState = NormalEnemyState.Idle;
        [SerializeField, ReadOnly] protected Transform currentTarget;

        protected EnemyMovementAgent movementAgent;
        protected float repathTimer;

        public float RadiusA => radiusA;
        public float RadiusB => radiusB;
        public NormalEnemyState CurrentState => currentState;
        public Transform CurrentTarget => currentTarget;

        public override void Initialize(EnemyStats overrideStats = null)
        {
            base.Initialize(overrideStats);

            if (movementAgent == null) movementAgent = GetComponent<EnemyMovementAgent>();
            if (movementAgent == null) movementAgent = gameObject.AddComponent<EnemyMovementAgent>();
            if (movementAgent != null)
            {
                movementAgent.Initialize(Model, enemyLayer);
                if (Stats != null)
                {
                    movementAgent.SetSpeed(Stats.MoveSpeed / 100f);
                }
            }
        }

        protected override void Awake()
        {
            // Khởi tạo layer mặc định nếu chưa cấu hình
            if (terrainLayer.value == 0) terrainLayer = LayerMask.GetMask("Terrain");
            if (enemyLayer.value == 0) enemyLayer = LayerMask.GetMask("Enemy");
            if (tankLayer.value == 0) tankLayer = LayerMask.GetMask("Tank");

            if (movementAgent == null) movementAgent = GetComponent<EnemyMovementAgent>();
            if (movementAgent == null) movementAgent = gameObject.AddComponent<EnemyMovementAgent>();

            base.Awake();
        }

        protected virtual void Start()
        {
            if (movementAgent != null && Stats != null)
            {
                movementAgent.SetSpeed(Stats.MoveSpeed / 100f);
            }
        }

        private void OnEnable()
        {
            if (PathfindingGrid2D.Instance != null)
            {
                PathfindingGrid2D.Instance.OnGridObstaclesChanged += HandleObstaclesChanged;
            }
        }

        private void OnDisable()
        {
            if (PathfindingGrid2D.HasInstance)
            {
                PathfindingGrid2D.Instance.OnGridObstaclesChanged -= HandleObstaclesChanged;
            }
        }

        private void HandleObstaclesChanged()
        {
            repathTimer = 0f;
        }

        protected sealed override void OnBrainTick(float deltaTime)
        {
            // 1. Cập nhật timer riêng của lớp con; dừng tick nếu đã tự hủy (vd: hết lifespan)
            if (!OnTickTimers(deltaTime))
            {
                return;
            }

            // 2. Kiểm tra điều kiện được phép di chuyển & tìm đường
            if (!CanMoveAndTrack())
            {
                movementAgent?.Stop();
                return;
            }

            if (movementAgent != null && Stats != null)
            {
                movementAgent.SetSpeed(Stats.MoveSpeed / 100f);
            }

            repathTimer -= deltaTime;

            // 3. Quét tìm mục tiêu
            currentTarget = ScanAndValidateTarget();
            if (currentTarget == null)
            {
                currentState = NormalEnemyState.Idle;
                movementAgent?.Stop();
                return;
            }

            // 4. Bám đuổi hoặc giữ trạng thái đứng yên trong tầm (A, B]
            HandleTargetTracking(transform.position, currentTarget.position);

            // 5. Khi đang đứng yên áp sát mục tiêu -> thực thi logic skill của lớp con
            if (currentState == NormalEnemyState.StandStillInB && currentTarget != null)
            {
                OnStandStillWithTarget(currentTarget, deltaTime);
            }
        }

        /// <summary>
        /// Cập nhật các bộ đếm thời gian riêng của lớp con (cooldown, lifespan...).
        /// Trả về false để kết thúc ngay nhịp tick hiện tại (vd: khi quái tự chết).
        /// </summary>
        protected virtual bool OnTickTimers(float deltaTime) => true;

        /// <summary>
        /// Cho biết quái có được phép tìm đường và di chuyển ở nhịp hiện tại hay không.
        /// Trả về false khi đang thi triển kỹ năng, đang lao, đang giật lùi hoặc cần đứng yên chờ hồi chiêu.
        /// </summary>
        protected virtual bool CanMoveAndTrack() => true;

        /// <summary>
        /// Được gọi mỗi nhịp khi quái có mục tiêu và đang đứng yên ở trạng thái StandStillInB.
        /// </summary>
        protected virtual void OnStandStillWithTarget(Transform target, float deltaTime) { }

        public void RotateTowards(Vector2 targetPosition)
        {
            Vector2 dir = targetPosition - (Vector2)transform.position;
            if (dir.sqrMagnitude > 0.0001f)
            {
                float offset = movementAgent != null ? movementAgent.RotationOffset : -90f;
                float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg + offset;
                Transform targetTransform = Model != null ? Model.transform : transform;
                targetTransform.rotation = Quaternion.Euler(0f, 0f, angle);
            }
        }

        private void HandleTargetTracking(Vector2 currentPos, Vector2 targetPos)
        {
            if (movementAgent == null) movementAgent = GetComponent<EnemyMovementAgent>();
            float distToTarget = Vector2.Distance(currentPos, targetPos);
            
            // 1. Khi mục tiêu đã ở trong phạm vi A: dừng lại và chuyển sang trạng thái đứng yên trong B
            if (distToTarget <= radiusA)
            {
                currentState = NormalEnemyState.StandStillInB;
                movementAgent?.Stop();
                return;
            }

            // 2. Nếu đối tượng ĐÃ DỪNG và đang ở trạng thái StandStillInB:
            // "Kể cả mục tiêu ra khỏi A nhưng vẫn nằm trong B thì vẫn không đi tìm đường. Chỉ khi nào mục tiêu ra khỏi B thì mới đi tìm đường."
            if (currentState == NormalEnemyState.StandStillInB)
            {
                if (distToTarget <= radiusB)
                {
                    // Mục tiêu vẫn nằm trong phạm vi B: TIẾP TỤC ĐỨNG YÊN, KHÔNG ĐI TÌM ĐƯỜNG
                    movementAgent?.Stop();
                    return;
                }

                // Mục tiêu đã di chuyển vượt ra khỏi phạm vi B (distToTarget > radiusB):
                // Thoát khỏi trạng thái đứng yên, bắt đầu tìm lại đường để đưa mục tiêu vào lại A!
            }

            // 3. Khi mục tiêu nằm ngoài bán kính B (distToTarget > radiusB):
            // Bắt buộc tìm đường để đưa mục tiêu vào lại trong bán kính A
            if (distToTarget > radiusB)
            {
                if (repathTimer <= 0f)
                {
                    repathTimer = repathInterval;
                    var path = PathfindingGrid2D.Instance != null ? PathfindingGrid2D.Instance.FindPathToRadiusA(
                        currentPos,
                        targetPos,
                        radiusA,
                        agentRadius: agentPathRadius,
                        penaltyMultiplier: enemyAvoidancePenalty
                    ) : null;

                    if (path != null)
                    {
                        currentState = NormalEnemyState.Chasing;
                        movementAgent?.SetPath(path);
                    }
                    else
                    {
                        currentState = NormalEnemyState.Idle;
                        movementAgent?.Stop();
                    }
                }
                return;
            }

            // 4. Trường hợp mục tiêu nằm trong khoảng (A, B]:
            // Chỉ xảy ra khi đối tượng đang trong quá trình đuổi theo (Chasing) để vào A (chưa dừng lại thành StandStillInB),
            // hoặc khi đối tượng mới phát hiện mục tiêu ban đầu từ trạng thái chưa dừng (vd: từ Idle).
            if (repathTimer <= 0f)
            {
                repathTimer = repathInterval;
                var path = PathfindingGrid2D.Instance != null ? PathfindingGrid2D.Instance.FindPathToRadiusA(
                    currentPos,
                    targetPos,
                    radiusA,
                    agentRadius: agentPathRadius,
                    penaltyMultiplier: enemyAvoidancePenalty
                ) : null;

                if (path != null)
                {
                    currentState = NormalEnemyState.Chasing;
                    movementAgent?.SetPath(path);
                }
                else
                {
                    // "Khi mục tiêu nằm trong phạm vi B nhưng không tìm thấy đường đi để mục tiêu nằm trong phạm vi A thì có thể dừng tìm đường và đứng yên."
                    currentState = NormalEnemyState.StandStillInB;
                    movementAgent?.Stop();
                }
            }
        }

        /// <summary>
        /// Tìm mục tiêu gần nhất thuộc layer "Tank" (TankBrain hoặc The2FaceLightPoint còn sống).
        /// </summary>
        protected virtual Transform ScanAndValidateTarget()
        {
            return EnemyTargetUtility.ScanNearestTarget(transform.position, tankLayer.value);
        }

        protected override void OnDeath()
        {
            if (movementAgent != null)
            {
                movementAgent.Stop();
            }
            IronWasteland.Net.NetEntity.Despawn(gameObject);
        }

        protected override void OnValidate()
        {
            base.OnValidate();

            radiusB = Mathf.Max(radiusA, radiusB);
        }

        protected virtual void OnDrawGizmosSelected()
        {
            // Bán kính A và B quanh vị trí quái vật hiện tại
            Vector2 currentPos = transform.position;
            Gizmos.color = Color.green;
            Gizmos.DrawWireSphere(currentPos, radiusA);

            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(currentPos, radiusB);
        }
    }
}
