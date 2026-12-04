using System;
using System.Collections;
using System.Collections.Generic;
using IronWasteland.Core;
using IronWasteland.Enemies.D1onk.VFX;
using IronWasteland.Tanks;
using UnityEngine;

namespace IronWasteland.Enemies.D1onk
{
    /// <summary>
    /// Helper dùng chung cho D1onkBrain và D1onkHeart:
    /// gắn các event phát hiện mục tiêu từ tên lửa, Trừng Phạt, Laze Nguyên Tố và Tỏa Nhiệt Diện Rộng
    /// để Brain/Heart trực tiếp gây sát thương qua EnemyTargetUtility và áp debuff / knockback.
    /// </summary>
    internal static class D1onkSkillHelper
    {
        private static readonly float[] ToaNhietMultipliers = { 2.0f, 1.7f, 1.3f, 1.0f };

        public static void BindMissile(EnemyBrain attacker, D1onkMissileProjectile missile, float damage)
        {
            if (attacker == null || missile == null) return;

            void Handler(D1onkMissileProjectile proj, Component target)
            {
                if (proj != null) proj.OnTargetHit -= Handler;
                if (attacker == null || !EnemyTargetUtility.IsTargetAlive(target)) return;

                float finalDamage = (proj != null && proj.Damage > 0f) ? proj.Damage : damage;
                EnemyTargetUtility.TryDealDamage(attacker, target, finalDamage, target.transform.position);
            }

            missile.OnTargetHit += Handler;
        }

        public static void BindMissiles(EnemyBrain attacker, List<D1onkMissileProjectile> missiles, float damage)
        {
            if (attacker == null || missiles == null) return;
            for (int i = 0; i < missiles.Count; i++)
            {
                BindMissile(attacker, missiles[i], damage);
            }
        }

        public static void BindTrungPhat(
            EnemyBrain attacker,
            D1onkTrungPhatVFX vfx,
            float damage,
            string defDebuffKey,
            float defDebuffDuration = 5.0f)
        {
            if (attacker == null || vfx == null) return;

            void Handler(D1onkTrungPhatVFX sender, HashSet<Component> targets)
            {
                if (sender != null) sender.OnImpactTargetsDetected -= Handler;
                if (attacker == null || targets == null || targets.Count == 0) return;

                float finalDamage = (sender != null && sender.Damage > 0f) ? sender.Damage : damage;
                foreach (Component target in targets)
                {
                    if (!EnemyTargetUtility.IsTargetAlive(target)) continue;

                    EnemyTargetUtility.TryDealDamage(attacker, target, finalDamage, target.transform.position);

                    if (target is TankBrain tank)
                    {
                        // GDD §5.4.2: Trừng Phạt gây -20% DEF, -30% ATK, -10% SPD trong 5s lên Tank gần nhất.
                        tank.AddBonusStats(defDebuffKey, null, new TankStats
                        {
                            Defense = -0.20f,
                            Attack = -0.30f,
                            MoveSpeed = -0.10f
                        });
                        attacker.StartCoroutine(RemoveBonusAfterDelay(tank, defDebuffKey, defDebuffDuration));
                    }
                }
            }

            vfx.OnImpactTargetsDetected += Handler;
        }

        public static void BindLazeNguyenTo(EnemyBrain attacker, D1onkLazeNguyenToVFX vfx, float tickDamageRatio = 0.10f)
        {
            if (attacker == null || vfx == null) return;

            void Handler(D1onkLazeNguyenToVFX sender, HashSet<Component> targets)
            {
                if (attacker == null || targets == null || targets.Count == 0) return;

                float atk = (attacker.Stats != null && attacker.Stats.Attack > 0f) ? attacker.Stats.Attack : 500f;
                float tickDmg = (sender != null && sender.DamagePerSecond > 0f)
                    ? sender.DamagePerSecond * sender.TickInterval
                    : atk * tickDamageRatio;

                foreach (Component target in targets)
                {
                    if (EnemyTargetUtility.IsTargetAlive(target))
                    {
                        EnemyTargetUtility.TryDealDamage(attacker, target, tickDmg, target.transform.position);
                    }
                }
            }

            vfx.OnBeamTickTargetsDetected += Handler;
        }

        public static void BindToaNhietDienRong(EnemyBrain attacker, D1onkToaNhietDienRongVFX vfx, float baseAttack)
        {
            if (attacker == null || vfx == null) return;

            int hitOrderIndex = 0;
            var sortedBatch = new List<Component>();

            void Handler(D1onkToaNhietDienRongVFX sender, HashSet<Component> newlyDetected)
            {
                if (attacker == null || newlyDetected == null || newlyDetected.Count == 0) return;

                sortedBatch.Clear();
                foreach (Component t in newlyDetected)
                {
                    if (EnemyTargetUtility.IsTargetAlive(t))
                    {
                        sortedBatch.Add(t);
                    }
                }

                Vector2 origin = sender != null ? (Vector2)sender.transform.position : (Vector2)attacker.transform.position;
                sortedBatch.Sort((a, b) =>
                    Vector2.Distance(origin, a.transform.position).CompareTo(
                    Vector2.Distance(origin, b.transform.position)));

                float atk = (sender != null && sender.Damage > 0f) ? sender.Damage : baseAttack;
                float knockbackPower = sender != null ? sender.KnockbackForce : 6f;

                for (int i = 0; i < sortedBatch.Count; i++)
                {
                    Component target = sortedBatch[i];
                    float mult = hitOrderIndex < ToaNhietMultipliers.Length ? ToaNhietMultipliers[hitOrderIndex] : 1.0f;
                    hitOrderIndex++;

                    EnemyTargetUtility.TryDealDamage(attacker, target, atk * mult, target.transform.position);

                    if (knockbackPower > 0f && target is TankBrain tank)
                    {
                        float pushDist = Mathf.Max(0.5f, knockbackPower * 0.35f);
                        tank.ApplyCrowdControl(CrowdControlType.Knockback, 0.25f, pushDist);
                    }
                }
            }

            vfx.OnPulseTargetsDetected += Handler;
        }

        private static IEnumerator RemoveBonusAfterDelay(TankBrain tank, string key, float delay)
        {
            yield return new WaitForSeconds(delay);
            if (tank != null)
            {
                tank.RemoveBonusStats(key);
            }
        }
    }
}
