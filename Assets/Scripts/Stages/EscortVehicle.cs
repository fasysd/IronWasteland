using System.Collections.Generic;
using IronWasteland.Core;
using IronWasteland.Tanks;
using Unity.Netcode;
using UnityEngine;

namespace IronWasteland.Stages
{
    /// <summary>
    /// Xe ho tong (Xe Tu Binh Mones o man 1-3, Xe Pha Thanh o man 2-3).
    ///
    /// Ke thua <see cref="TankBrain"/> de quai trong du an co the tu nham muc tieu,
    /// va cham va gay sat thuong truc tiep qua Collider2D + <see cref="ColliderOwnerRef"/>
    /// tren layer Tank, dong thoi van nhan duoc hoi mau / khien tu dong doi.
    ///
    /// Cach dung trong scene:
    ///   1. Tao GameObject tren layer Tank + component nay (+ SpriteRenderer, BoxCollider2D,
    ///      Rigidbody2D Kinematic, ColliderOwnerRef tro owner ve EscortVehicle).
    ///   2. Keo cac waypoint vao list (toa do world, di tu phan tu 0).
    ///   3. Gan Director (hoac de trong - tu tim StageDirector trong scene).
    ///   4. Trong StageDefinition: objectives = Escort, Count = so met can di, TargetId = escortId.
    /// </summary>
    [DisallowMultipleComponent]
    public class EscortVehicle : TankBrain
    {
        [Header("Dinh danh")]
        [Tooltip("Trung voi ObjectiveSpec.TargetId cua objective Escort, vi du: mones / ram.")]
        [SerializeField] private string escortId = "mones";
        [SerializeField] private string displayName;
        [Tooltip("Nếu có, xe chỉ xuất phát sau khi trạm radar này được kích hoạt.")]
        [SerializeField] private RadarStation startRadar;

        [Header("Lo trinh")]
        [Tooltip("Cac diem can di qua (toa do world). Di tu phan tu 0 den het.")]
        [SerializeField] private List<Vector2> waypoints = new List<Vector2>();
        [SerializeField] private float speed = 2f;
        [SerializeField] private float arriveDistance = 0.15f;
        [Tooltip("Xe chờ khi người chơi ở quá xa. 0 = xe luôn tiếp tục đi.")]
        [SerializeField, Min(0f)] private float maxPlayerDistance;

        [Header("Sinh menh")]
        [SerializeField] private float maxHealth = 2000f;

        [Header("Buff dong doi")]
        [Tooltip("Tank o trong ban kinh nay thi xe chay nhanh hon (GDD: +20%).")]
        [SerializeField] private float tankBonusRadius = 5f;
        [SerializeField] private float tankBonusMultiplier = 1.2f;

        [Header("Ket noi")]
        [SerializeField] private StageDirector director;
        [SerializeField] private bool logEvents = true;

        private float m_Travelled;
        private float m_PathLength;
        private int m_NextWaypoint;
        private float m_ReportTimer;
        private bool m_Destroyed;
        private bool m_Arrived;
        private Transform m_Tank;

        public string EscortId => escortId;
        public string DisplayName => displayName;
        public IReadOnlyList<Vector2> Waypoints => waypoints;
        public float MaxHealth => Stats != null && Stats.MaxHealth > 0f ? Stats.MaxHealth : maxHealth;
        public float Health01 => MaxHealth > 0f ? Mathf.Clamp01(CurrentHealth / MaxHealth) : 0f;
        public float Travelled => m_Travelled;
        public bool IsDestroyed => m_Destroyed;

        public override bool IsPlayerTank => false;
        public override bool IsTargetableByEnemy => IsAlive && !m_Destroyed && !IsWaitingForRadar && !m_Arrived;

        /// <summary>Xe da di het lo trinh: tu day khong con bi quai pha nua.</summary>
        public bool HasArrived => m_Arrived;
        public bool IsWaitingForRadar => startRadar != null && !startRadar.IsActivated;
        public bool IsWaitingForPlayer { get; private set; }

        public string StatusLabel => m_Destroyed ? "BỊ PHÁ HỦY" :
            m_Arrived ? "ĐÃ TỚI ĐÍCH" :
            IsWaitingForRadar ? "CHỜ RADAR 1" :
            IsWaitingForPlayer ? "CHỜ TANK ÁP SÁT" : "ĐANG HỘ TỐNG";

        protected override void Awake()
        {
            // Xe ho tong mien nhiem CC (khong bi choang/troi/lam cham kẹt lo trinh)
            // va tu lai theo waypoint thay vi nhan input nguoi choi.
            IsCrowdControlImmune = true;
            IsLocallyControlled = false;

            float safeMaxHealth = Mathf.Max(1f, maxHealth);
            SetBaseStats(new TankStats
            {
                MaxHealth = safeMaxHealth,
                MaxEnergy = 0f,
                Defense = 0f,
                MoveSpeed = speed * 100f
            });

            base.Awake();

            if (CurrentHealth <= 0f || CurrentHealth > safeMaxHealth)
            {
                SetHealth(safeMaxHealth);
            }

            EnsureCombatCollider();

            if (director == null) director = FindAnyObjectByType<StageDirector>();
            m_PathLength = ComputePathLength();
        }

        private void EnsureCombatCollider()
        {
            int tankLayer = LayerMask.NameToLayer("Tank");
            if (tankLayer >= 0 && gameObject.layer != tankLayer)
            {
                gameObject.layer = tankLayer;
            }

            Rigidbody2D rb = GetComponent<Rigidbody2D>();
            if (rb == null) rb = gameObject.AddComponent<Rigidbody2D>();
            // Dynamic + FreezeAll: khong bao gio bi quai/tank day lech lo trinh,
            // nhung van kich hoat OnTriggerEnter2D voi moi hitbox/dan Kinematic cua quai.
            rb.bodyType = RigidbodyType2D.Dynamic;
            rb.gravityScale = 0f;
            rb.constraints = RigidbodyConstraints2D.FreezeAll;

            Collider2D col = GetComponent<Collider2D>();
            if (col == null)
            {
                BoxCollider2D box = gameObject.AddComponent<BoxCollider2D>();
                box.isTrigger = false;
                SpriteRenderer sr = GetComponent<SpriteRenderer>();
                if (sr != null && sr.sprite != null)
                {
                    box.size = sr.sprite.bounds.size;
                }
            }

            ColliderOwnerRef ownerRef = GetComponent<ColliderOwnerRef>();
            if (ownerRef == null) ownerRef = gameObject.AddComponent<ColliderOwnerRef>();
            ownerRef.SetOwner(this);
        }

        /// <summary>Tong do dai lo trinh - dung de chot tien do khi xe toi dich.</summary>
        private float ComputePathLength()
        {
            float total = 0f;
            for (int i = 1; i < waypoints.Count; i++) total += Vector2.Distance(waypoints[i - 1], waypoints[i]);
            return total;
        }

        private void Start()
        {
            // Neu co waypoint thi dat xe dung tai diem dau tien.
            if (waypoints.Count > 0) transform.position = waypoints[0];
            ReportProgress(force: true);
        }

        protected override void Update()
        {
            base.Update();

            if (m_Destroyed || IsWaitingForRadar) return;

            float playerDistance = DistanceToNearestPlayer();
            IsWaitingForPlayer = !m_Arrived && maxPlayerDistance > 0f && playerDistance > maxPlayerDistance;
            if (!IsWaitingForPlayer) TickMovement(playerDistance);
            TickProgressReport();
        }

        private void TickMovement(float playerDistance)
        {
            if (m_NextWaypoint >= waypoints.Count)
            {
                if (!m_Arrived)
                {
                    m_Arrived = true;
                    // Xe dung cach waypoint cuoi mot khoang nho (arriveDistance) nen tien do bi hut;
                    // chot len dung bang do dai lo trinh de objective ho tong duoc tinh la xong.
                    m_Travelled = Mathf.Max(m_Travelled, m_PathLength);
                    ReportProgress(force: true);
                    if (logEvents) Debug.Log($"[EscortVehicle] {escortId} da toi dich sau {m_Travelled:0.0} m.");
                }
                return;
            }

            Vector2 target = waypoints[m_NextWaypoint];
            Vector2 pos = transform.position;
            Vector2 delta = target - pos;

            if (delta.magnitude <= arriveDistance)
            {
                m_NextWaypoint++;
                return;
            }

            float speedMultiplier = playerDistance <= tankBonusRadius ? tankBonusMultiplier : 1f;
            float step = speed * speedMultiplier * Time.deltaTime;
            Vector2 move = Vector2.ClampMagnitude(delta, step);
            transform.position = pos + move;
            m_Travelled += move.magnitude;

            // Xoay ve huong di (neu co sprite).
            if (move.sqrMagnitude > 0.0001f)
            {
                float angle = Mathf.Atan2(move.y, move.x) * Mathf.Rad2Deg - 90f;
                transform.rotation = Quaternion.Euler(0f, 0f, angle);
            }
        }

        private float DistanceToNearestPlayer()
        {
            if (maxPlayerDistance > 0f && NetworkSessionActive && NetworkManager.Singleton.IsServer)
            {
                float nearest = float.PositiveInfinity;
                foreach (NetworkClient client in NetworkManager.Singleton.ConnectedClientsList)
                {
                    if (client.PlayerObject == null ||
                        !client.PlayerObject.TryGetComponent(out TankBrain tank) || !tank.IsAlive) continue;
                    nearest = Mathf.Min(nearest, Vector2.Distance(transform.position, tank.transform.position));
                }
                return nearest;
            }

            if (m_Tank == null)
            {
                GameController gc = FindAnyObjectByType<GameController>();
                if (gc != null && gc.PlayerTank != null) m_Tank = gc.PlayerTank.transform;
            }

            return m_Tank != null ? Vector2.Distance(transform.position, m_Tank.position) : float.PositiveInfinity;
        }

        private void TickProgressReport()
        {
            m_ReportTimer += Time.deltaTime;
            if (m_ReportTimer < 0.25f) return;
            m_ReportTimer = 0f;
            ReportProgress(force: false);
        }

        private void ReportProgress(bool force)
        {
            if (director == null) return;
            director.ReportEscortProgress(escortId, m_Travelled);
        }

        /// <summary>Quai hoac vat the khac gay sat thuong len xe qua he thong TankBrain.</summary>
        public override void TakeDamage(DamageInfo info)
        {
            if (m_Destroyed || IsWaitingForRadar || m_Arrived) return;

            float healthBefore = CurrentHealth;
            base.TakeDamage(info);

            float lost = healthBefore - CurrentHealth;
            if (logEvents && lost > 0.01f)
            {
                Debug.Log($"[EscortVehicle] {escortId} -{lost:0} HP con {Mathf.Max(0f, CurrentHealth):0}/{MaxHealth:0}");
            }
        }

        protected override void Die()
        {
            if (m_Destroyed) return;

            m_Destroyed = true;
            base.Die();

            if (director != null) director.ReportEscortDestroyed(escortId);
            if (logEvents) Debug.Log($"[EscortVehicle] {escortId} bi pha huy.");
            gameObject.SetActive(false);
        }

#if UNITY_EDITOR
        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.3f, 0.85f, 1f, 0.9f);
            for (int i = 0; i < waypoints.Count - 1; i++) Gizmos.DrawLine(waypoints[i], waypoints[i + 1]);
            for (int i = 0; i < waypoints.Count; i++) Gizmos.DrawWireSphere(waypoints[i], 0.25f);

            Gizmos.color = new Color(0.3f, 1f, 0.5f, 0.25f);
            Gizmos.DrawWireSphere(transform.position, tankBonusRadius);

            UnityEditor.Handles.Label(transform.position + Vector3.up * 1.2f, $"Ho tong: {escortId}");
        }
#endif
    }
}
