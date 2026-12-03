using IronWasteland.Core;
using IronWasteland.Tanks;
using UnityEngine;

namespace IronWasteland.Enemies.Normal
{
    /// <summary>
    /// Kiến Lửa Khổng Lồ - Kẻ địch thường có kỹ năng tấn công hình tam giác theo thời gian hồi chiêu.
    /// </summary>
    [DisallowMultipleComponent]
    public class NormalEnemy_KIenLuaKhongLo : NormalEnemy_BaseChaser
    {
        [Header("Skill Settings")]
        [SerializeField] private Skill_KIenLuaKhongLo skill;
        [SerializeField, Min(0.1f)] private float skillCooldown = 2.0f;
        [SerializeField, ReadOnly] private float currentCooldownTimer;
        [SerializeField, ReadOnly] private bool isCastingSkill;

        public Skill_KIenLuaKhongLo Skill => skill;
        public float SkillCooldown => skillCooldown;
        public float CurrentCooldownTimer => currentCooldownTimer;
        public bool IsCastingSkill => isCastingSkill;

        protected override void Awake()
        {
            base.Awake();

            if (skill == null)
            {
                skill = GetComponentInChildren<Skill_KIenLuaKhongLo>(true);
            }

            if (skill != null)
            {
                skill.OnFound += HandleSkillTargetFound;
            }
        }

        protected virtual void OnDestroy()
        {
            if (skill != null)
            {
                skill.OnFound -= HandleSkillTargetFound;
            }
        }

        /// <summary>
        /// Quái tái dùng từ pool: nếu bị trả về pool giữa lúc cast thì cờ isCastingSkill còn
        /// nguyên và con quái mới sẽ đứng yên vĩnh viễn (OnBrainTick return sớm mỗi frame).
        /// </summary>
        protected override void OnRespawnReset()
        {
            isCastingSkill = false;
            currentCooldownTimer = 0f;
            skill?.CancelCast();
        }

        protected override bool OnTickTimers(float deltaTime)
        {
            if (currentCooldownTimer > 0f)
            {
                currentCooldownTimer = Mathf.Max(0f, currentCooldownTimer - deltaTime);
            }
            return true;
        }

        protected override bool CanMoveAndTrack()
        {
            return !isCastingSkill;
        }

        protected override void OnStandStillWithTarget(Transform target, float deltaTime)
        {
            if (currentCooldownTimer <= 0f)
            {
                CastSkill();
            }
        }

        public void CastSkill()
        {
            if (skill == null || isCastingSkill) return;

            isCastingSkill = true;
            movementAgent?.Stop();

            if (currentTarget != null)
            {
                RotateTowards(currentTarget.position);
            }

            skill.Cast(OnSkillFinished);
        }

        protected override void OnDeath()
        {
            if (skill != null)
            {
                skill.CancelCast();
            }

            base.OnDeath();
        }

        private void OnSkillFinished()
        {
            isCastingSkill = false;
            currentCooldownTimer = skillCooldown;
        }

        private void HandleSkillTargetFound(Skill_KIenLuaKhongLo sender, Component target)
        {
            if (!EnemyTargetUtility.IsTargetAlive(target)) return;

            float damage = Stats != null ? Stats.Attack : 10f;
            EnemyTargetUtility.TryDealDamage(this, target, damage, target.transform.position);

            if (target is TankBrain tank)
            {
                // GDD: Hiệu ứng thiêu đốt gây 15% Tấn công mỗi 1s, duy trì 5s. Gán lại sẽ đặt lại thời gian duy trì.
                float burnDamagePerSecond = damage * 0.15f;
                tank.ApplyEffect(new IronWasteland.Core.Effects.BurnEffect(
                    this,
                    duration: 5.0f,
                    damagePerSecondPerStack: burnDamagePerSecond,
                    maxStacks: 1,
                    tickInterval: 1.0f,
                    stackPolicy: IronWasteland.Core.Effects.EffectStackPolicy.RefreshDuration
                ));
            }
        }
    }
}
