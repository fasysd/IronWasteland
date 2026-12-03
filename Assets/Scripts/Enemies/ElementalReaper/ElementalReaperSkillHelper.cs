using System;
using System.Collections;
using System.Collections.Generic;
using IronWasteland.Core;
using IronWasteland.Core.Effects;
using IronWasteland.Enemies.ElementalReaper.Hitboxes;
using IronWasteland.Tanks;
using UnityEngine;

namespace IronWasteland.Enemies.ElementalReaper
{
    /// <summary>
    /// Helper dùng chung cho ElementalReaperBrain và ElementalReaperClone:
    /// gắn các event phát hiện mục tiêu của 7 Hitbox/Zone để Brain/Clone trực tiếp
    /// tính sát thương, gây sát thương qua EnemyTargetUtility và áp CC/debuff/đẩy lùi.
    /// </summary>
    internal static class ElementalReaperSkillHelper
    {
        public static void BindThuyTrieu(EnemyBrain attacker, ThuyTrieuHitbox hitbox)
        {
            if (attacker == null || hitbox == null) return;

            hitbox.OnTargetHit += (hb, target, dir) =>
            {
                if (attacker == null || !EnemyTargetUtility.IsTargetAlive(target)) return;

                float atk = GetAttack(attacker);
                float damage = atk * (hb != null ? hb.DamageRatio : 1.0f);
                EnemyTargetUtility.TryDealDamage(attacker, target, damage, target.transform.position);

                if (target is TankBrain tank)
                {
                    float dist = hb != null ? hb.KnockbackDistance : 3f;
                    float dur = hb != null ? hb.KnockbackDuration : 0.25f;
                    tank.ApplyCrowdControl(CrowdControlType.Knockback, dur, dist);
                    if (tank.gameObject.activeInHierarchy)
                    {
                        attacker.StartCoroutine(SmoothDisplacementRoutine(tank, dir, dist, dur));
                    }
                }
            };
        }

        public static void BindDocQuat(EnemyBrain attacker, DocQuatHitbox hitbox)
        {
            if (attacker == null || hitbox == null) return;

            hitbox.OnTargetHit += (hb, target) =>
            {
                if (attacker == null || !EnemyTargetUtility.IsTargetAlive(target)) return;

                float atk = GetAttack(attacker);
                float damage = atk * (hb != null ? hb.DamageRatio : 1.0f);
                EnemyTargetUtility.TryDealDamage(attacker, target, damage, target.transform.position);

                if (target is TankBrain tank)
                {
                    float slowRatio = hb != null ? hb.SlowRatio : 0.2f;
                    float slowDur = hb != null ? hb.SlowDuration : 5.0f;
                    float defRatio = hb != null ? hb.DefReductionRatio : 0.1f;
                    float defDur = hb != null ? hb.DefReductionDuration : 5.0f;

                    tank.ApplyCrowdControl(CrowdControlType.Slow, slowDur, slowRatio);
                    tank.ApplyEffect(new StatModifierEffect(
                        "DocQuat_DefDebuff",
                        "Độc Quật Giảm Thủ",
                        defDur,
                        null,
                        new TankStats { Defense = -defRatio }));
                }
            };
        }

        public static void BindLoanChuyen(EnemyBrain attacker, LoanChuyenBurstHitbox hitbox)
        {
            if (attacker == null || hitbox == null) return;

            hitbox.OnTargetHit += (hb, target) =>
            {
                if (attacker == null || !EnemyTargetUtility.IsTargetAlive(target)) return;

                float atk = GetAttack(attacker);
                float damage = atk * (hb != null ? hb.DamageRatio : 1.0f);
                EnemyTargetUtility.TryDealDamage(attacker, target, damage, target.transform.position);

                if (target is TankBrain tank)
                {
                    float stunDur = hb != null ? hb.StunDuration : 2.0f;
                    tank.ApplyCrowdControl(CrowdControlType.Stun, stunDur);
                }
            };
        }

        public static void BindPhunDungNham(EnemyBrain attacker, PhunDungNhamHitbox hitbox)
        {
            if (attacker == null || hitbox == null) return;

            hitbox.OnTargetHit += (hb, target) =>
            {
                if (attacker == null || !EnemyTargetUtility.IsTargetAlive(target)) return;

                float atk = GetAttack(attacker);
                float damage = atk * (hb != null ? hb.DamageRatio : 1.2f);
                EnemyTargetUtility.TryDealDamage(attacker, target, damage, target.transform.position);
            };
        }

        public static void BindFireTornado(EnemyBrain attacker, FireTornadoZone zone)
        {
            if (attacker == null || zone == null) return;

            zone.OnTickTargetsDetected += (z, targets) =>
            {
                if (attacker == null || targets == null || targets.Count == 0) return;

                float atk = GetAttack(attacker);
                float tickDamage = atk * (z != null ? z.DamagePerTickRatio : 0.1f);
                DealTickDamage(attacker, targets, tickDamage);
            };
        }

        public static void BindHoaTocDash(EnemyBrain attacker, HoaTocDashHitbox hitbox)
        {
            if (attacker == null || hitbox == null) return;

            hitbox.OnTargetHit += (hb, target, sideDir) =>
            {
                if (attacker == null || !EnemyTargetUtility.IsTargetAlive(target)) return;

                float atk = GetAttack(attacker);
                float damage = atk * (hb != null ? hb.DamageRatio : 1.0f);
                EnemyTargetUtility.TryDealDamage(attacker, target, damage, target.transform.position);

                if (target is TankBrain tank)
                {
                    float pushDist = hb != null ? hb.PushDistance : 2.0f;
                    float pushDur = hb != null ? hb.PushDuration : 0.2f;
                    tank.ApplyCrowdControl(CrowdControlType.Knockback, pushDur, pushDist);
                    if (tank.gameObject.activeInHierarchy)
                    {
                        attacker.StartCoroutine(SmoothDisplacementRoutine(tank, sideDir, pushDist, pushDur));
                    }
                }
            };
        }

        public static void BindHoaTocFireTrail(EnemyBrain attacker, HoaTocFireTrailZone trail)
        {
            if (attacker == null || trail == null) return;

            trail.OnTickTargetsDetected += (t, targets) =>
            {
                if (attacker == null || targets == null || targets.Count == 0) return;

                float atk = GetAttack(attacker);
                float tickDamage = atk * (t != null ? t.DamagePerTickRatio : 0.2f);
                DealTickDamage(attacker, targets, tickDamage);
            };
        }

        private static void DealTickDamage(EnemyBrain attacker, HashSet<Component> targets, float damage)
        {
            foreach (Component target in targets)
            {
                if (EnemyTargetUtility.IsTargetAlive(target))
                {
                    EnemyTargetUtility.TryDealDamage(attacker, target, damage, target.transform.position);
                }
            }
        }

        private static float GetAttack(EnemyBrain attacker)
        {
            return (attacker != null && attacker.Stats != null && attacker.Stats.Attack > 0f)
                ? attacker.Stats.Attack
                : 250f;
        }

        private static IEnumerator SmoothDisplacementRoutine(TankBrain tank, Vector2 direction, float distance, float duration)
        {
            if (tank == null) yield break;

            Vector2 startPos = tank.transform.position;
            Vector2 targetPos = startPos + direction * distance;
            float elapsed = 0f;
            var rb = tank.GetComponent<Rigidbody2D>();

            while (elapsed < duration)
            {
                if (tank == null || !tank.IsAlive) yield break;
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, duration));
                float ease = 1f - Mathf.Pow(1f - t, 3f);
                Vector2 currentPos = Vector2.Lerp(startPos, targetPos, ease);
                if (rb != null)
                {
                    rb.linearVelocity = Vector2.zero;
                    rb.position = currentPos;
                }
                tank.transform.position = currentPos;
                yield return null;
            }

            if (tank != null)
            {
                Net.NetTeleport.Move(tank, targetPos);
            }
        }
    }
}
