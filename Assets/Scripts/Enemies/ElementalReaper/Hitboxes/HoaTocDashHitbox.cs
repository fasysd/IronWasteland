using System;
using System.Collections.Generic;
using UnityEngine;

namespace IronWasteland.Enemies.ElementalReaper.Hitboxes
{
    /// <summary>
    /// Hitbox càn quét khi Boss lướt Hỏa Tốc (HoaTocDashHitbox):
    /// - Phát hiện mục tiêu qua EnemyTargetUtility và bắn event OnTargetHit(hitbox, target, sideDir).
    /// - KHÔNG tự gây sát thương hay đẩy dạt.
    /// </summary>
    [DisallowMultipleComponent]
    public class HoaTocDashHitbox : MonoBehaviour
    {
        [Header("Dash Hitbox Specs")]
        [Tooltip("Tỷ lệ sát thương theo ATK của Boss (1.0 = 100%).")]
        [SerializeField, Min(0f)] private float damageRatio = 1.0f;

        [Tooltip("Khoảng cách hất dạt 2 bên (m). Chuẩn GDD là 2m.")]
        [SerializeField, Min(0.1f)] private float pushDistance = 2.0f;

        [Tooltip("Thời gian hất dạt (giây).")]
        [SerializeField, Min(0.05f)] private float pushDuration = 0.2f;

        public event Action<HoaTocDashHitbox, Component, Vector2> OnTargetHit;

        private readonly HashSet<Component> m_DetectedTargets = new HashSet<Component>();
        private EnemyBrain m_Owner;
        private float m_BossAttack;
        private Vector2 m_DashDirection;
        private bool m_Active;

        public float PushDistance => pushDistance;
        public float PushDuration => pushDuration;
        public float DamageRatio => damageRatio;
        public IReadOnlyCollection<Component> DetectedTargets => m_DetectedTargets;

        public void Activate(EnemyBrain owner, float bossAttack, Vector2 dashDir)
        {
            m_Owner = owner;
            m_BossAttack = bossAttack;
            m_DashDirection = dashDir.sqrMagnitude > 0.0001f ? dashDir.normalized : Vector2.right;
            m_DetectedTargets.Clear();
            m_Active = true;
        }

        public void Deactivate()
        {
            m_Active = false;
            m_DetectedTargets.Clear();
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (!m_Active || other == null) return;

            if (EnemyTargetUtility.TryResolveTargetComponent(other, out Component target, out bool isAlive) && isAlive)
            {
                NotifyDashHit(target);
            }
        }

        private void NotifyDashHit(Component target)
        {
            if (target == null || !EnemyTargetUtility.IsTargetAlive(target)) return;
            if (!m_DetectedTargets.Add(target)) return;

            Vector2 perp = new Vector2(-m_DashDirection.y, m_DashDirection.x);
            Vector2 toTank = (Vector2)target.transform.position - (Vector2)transform.position;
            Vector2 sideDir = Vector2.Dot(toTank, perp) >= 0f ? perp : -perp;

            OnTargetHit?.Invoke(this, target, sideDir);
        }
    }
}
