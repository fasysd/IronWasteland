using IronWasteland.Core;
using IronWasteland.Net;
using IronWasteland.Tanks;
using UnityEngine;

namespace IronWasteland.Enemies.Normal
{
    /// <summary>
    /// Xạ Thủ Tinh Thể - Kẻ địch tầm xa bắn ra viên đạn xuyên thấu bay thẳng về phía mục tiêu.
    /// Gây 100% tấn công cho mỗi xe tăng mà viên đạn xuyên qua.
    /// </summary>
    [DisallowMultipleComponent]
    public class NormalEnemy_XaThuTinhThe : NormalEnemy_BaseChaser
    {
        [Header("Combat Settings")]
        [Tooltip("Prefab đạn xuyên thấu.")]
        [SerializeField] private Projectile_XaThuTinhThe projectilePrefab;

        [Tooltip("Điểm xuất phát của viên đạn (nếu để trống sẽ lấy từ vị trí của Model).")]
        [SerializeField] private Transform firePoint;

        [Tooltip("Thời gian hồi giữa mỗi phát bắn (giây).")]
        [SerializeField, Min(0.5f)] private float attackCooldown = 1.5f;

        [SerializeField, ReadOnly] private float attackCooldownTimer;

        public Projectile_XaThuTinhThe ProjectilePrefab => projectilePrefab;
        public float AttackCooldown => attackCooldown;
        public float AttackCooldownTimer => attackCooldownTimer;

        protected override void Awake()
        {
            base.Awake();

            if (firePoint == null)
            {
                firePoint = Model != null ? Model.transform : transform;
            }
        }

        protected override bool OnTickTimers(float deltaTime)
        {
            if (attackCooldownTimer > 0f)
            {
                attackCooldownTimer = Mathf.Max(0f, attackCooldownTimer - deltaTime);
            }
            return true;
        }

        protected override void OnStandStillWithTarget(Transform target, float deltaTime)
        {
            if (attackCooldownTimer <= 0f)
            {
                RotateTowards(target.position);
                Shoot();
            }
        }

        public void Shoot()
        {
            if (projectilePrefab == null || currentTarget == null) return;

            Vector2 spawnPos = firePoint != null ? (Vector2)firePoint.position : (Vector2)transform.position;
            Vector2 dir = ((Vector2)currentTarget.position - spawnPos);
            if (dir.sqrMagnitude < 0.0001f)
            {
                dir = transform.right;
            }
            else
            {
                dir.Normalize();
            }

            // Online: host bắn thật, client chỉ dựng bản sao visual để nhìn thấy đạn bay.
            Projectile_XaThuTinhThe projectile = NetVisual.Spawn(
                projectilePrefab,
                spawnPos,
                Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg),
                dir * projectilePrefab.Speed,
                5f
            );
            if (projectile != null) projectile.gameObject.SetActive(true);

            if (projectile != null)
            {
                projectile.Initialize(dir, Stats != null ? Stats.Attack : 10f, OnProjectileHit);
            }

            attackCooldownTimer = attackCooldown;
        }

        private void OnProjectileHit(EnemyProjectileBase sender, Component target)
        {
            if (!EnemyTargetUtility.IsTargetAlive(target)) return;

            float damage = Stats != null ? Stats.Attack : 10f;
            EnemyTargetUtility.TryDealDamage(this, target, damage, target.transform.position);
        }
    }
}
