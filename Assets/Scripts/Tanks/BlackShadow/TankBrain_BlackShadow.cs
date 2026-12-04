using IronWasteland;
using IronWasteland.Core;
using IronWasteland.Enemies;
using IronWasteland.Net;
using IronWasteland.Tanks;
using System.Collections.Generic;
using UnityEngine;

namespace IronWasteland.Tanks.BlackShadow
{
    [DisallowMultipleComponent]
    public class TankBrain_BlackShadow : TankBrain
    {
        [Header("Normal Skill - Design")]
        [Tooltip("Prefab hoặc mẫu của NormalSkill.")]
        [SerializeField] private NormalSkill normalSkill;

        [Header("Normal Skill - Pool")]
        [Tooltip("Số lượng đạn khởi tạo sẵn trong Pool.")]
        [SerializeField, Min(0)] private int initialPoolSize = 4;

        [Header("Normal Skill - Combat")]
        [Tooltip("Hệ số sát thương của Shadow Claw theo chỉ số Tấn công (0.9 = 90% Tấn công).")]
        [SerializeField, Min(0f)] private float normalSkillScale = 0.9f;

        [Tooltip("Năng lượng hồi lại cho xe mỗi lần bắn Shadow Claw.")]
        [SerializeField, Min(0f)] private float normalSkillEnergyGain = 10f;

        [Tooltip("Thời gian hồi chiêu của Normal Skill (giây).")]
        [SerializeField, Min(0.01f)] private float normalSkillCooldown = 0.5f;

        [Header("Specialized Skill - Design")]
        [Tooltip("Prefab hoặc mẫu của SpecializedSkill.")]
        [SerializeField] private SpecializedSkill specializedSkill;

        [Header("Specialized Skill - Pool")]
        [Tooltip("Số lượng ảo ảnh khởi tạo sẵn trong Pool.")]
        [SerializeField, Min(0)] private int specializedPoolSize = 2;

        [Header("Specialized Skill - Combat")]
        [Tooltip("Hệ số sát thương của ShadowStep theo chỉ số Tấn công (1.5 = 150% Tấn công).")]
        [SerializeField, Min(0f)] private float specializedSkillScale = 1.5f;

        [Tooltip("Năng lượng tiêu hao mỗi lần thi triển ShadowStep.")]
        [SerializeField, Min(0f)] private float specializedSkillEnergyCost = 40f;

        [Tooltip("Thời gian hồi chiêu của Specialized Skill (giây).")]
        [SerializeField, Min(0.01f)] private float specializedSkillCooldown = 8f;

        [Tooltip("Khoảng trễ tối thiểu giữa lần đặt ảo ảnh và lần bấm đổi chỗ (giây).")]
        [SerializeField, Min(0.05f)] private float recastDelay = 0.2f;

        [Header("Optional Skill 1 - Design")]
        [Tooltip("Kỹ năng tùy chọn 1 - Biến thể 1: Shadow Predator (Kẻ săn bóng tối).")]
        [SerializeField] private OptionalSkill1 optionalSkill1;

        [Tooltip("Kỹ năng tùy chọn 1 - Biến thể 2: Shadow Link (Liên kết bóng tối).")]
        [SerializeField] private OptionalSkill1_2 optionalSkill1_2;

        [Tooltip("Kỹ năng tùy chọn 1 - Biến thể 3: Shadow Guard (Bóng vệ tinh bảo vệ).")]
        [SerializeField] private OptionalSkill1_3 optionalSkill1_3;

        [Tooltip("Thời gian hồi chiêu của Optional Skill 1 (giây).")]
        [SerializeField, Min(0f)] private float optionalSkill1Cooldown = 10f;

        [Tooltip("Năng lượng tiêu hao mỗi lần thi triển Shadow Predator.")]
        [SerializeField, Min(0f)] private float optionalSkill1EnergyCost = 45f;

        [Tooltip("Tỉ lệ Tấn công được cộng thêm khi Shadow Predator đang hoạt động (0.2 = +20% Tấn công).")]
        [SerializeField, Min(0f)] private float optionalSkill1AttackBonusRate = 0.2f;

        [Tooltip("Thời gian hồi chiêu của Optional Skill 1_2 (giây).")]
        [SerializeField, Min(0f)] private float optionalSkill1_2Cooldown = 12f;

        [Tooltip("Năng lượng tiêu hao mỗi lần thi triển Shadow Link.")]
        [SerializeField, Min(0f)] private float optionalSkill1_2EnergyCost = 50f;

        [Tooltip("Thời gian hồi chiêu của Optional Skill 1_3 (giây).")]
        [SerializeField, Min(0f)] private float optionalSkill1_3Cooldown = 8f;

        [Tooltip("Năng lượng tiêu hao mỗi lần thi triển Shadow Guard.")]
        [SerializeField, Min(0f)] private float optionalSkill1_3EnergyCost = 40f;

        [Tooltip("Lượng hồi chiêu được giảm ngay cho Shadow Step mỗi khi kết liễu kẻ địch trong thời gian Shadow Predator.")]
        [SerializeField, Min(0f)] private float cooldownReductionKillingInEnhanced = 10f;

        [Header("Optional Skill 2 - Design")]
        [Tooltip("Kỹ năng tùy chọn 2 - Biến thể 1: Shadow Ambush (Mai phục bóng tối).")]
        [SerializeField] private OptionalSkill2 optionalSkill2;

        [Tooltip("Kỹ năng tùy chọn 2 - Biến thể 2: Shadow Possession (Nhập thể bóng tối).")]
        [SerializeField] private OptionalSkill2_1 optionalSkill2_1;

        [Tooltip("Kỹ năng tùy chọn 2 - Biến thể 3: Shadow Exchange (Hoán đổi bóng tối).")]
        [SerializeField] private OptionalSkill2_2 optionalSkill2_2;

        [Tooltip("Thời gian hồi chiêu của Optional Skill 2 (giây).")]
        [SerializeField, Min(0f)] private float optionalSkill2Cooldown = 9f;

        [Tooltip("Năng lượng tiêu hao mỗi lần thi triển Shadow Ambush.")]
        [SerializeField, Min(0f)] private float optionalSkill2EnergyCost = 50f;

        [Tooltip("Thời gian hồi chiêu của Optional Skill 2_1 (giây).")]
        [SerializeField, Min(0f)] private float optionalSkill2_1Cooldown = 15f;

        [Tooltip("Năng lượng tiêu hao mỗi lần thi triển Shadow Possession.")]
        [SerializeField, Min(0f)] private float optionalSkill2_1EnergyCost = 60f;

        [Tooltip("Thời gian hồi chiêu của Optional Skill 2_2 (giây).")]
        [SerializeField, Min(0f)] private float optionalSkill2_2Cooldown = 14f;

        [Tooltip("Năng lượng tiêu hao mỗi lần thi triển Shadow Exchange.")]
        [SerializeField, Min(0f)] private float optionalSkill2_2EnergyCost = 65f;

        [Header("Optional Skill 1 - Orb VFX")]
        [Tooltip("Prefab của tàn hỏa đen (OptionalSkill1Orb) hút về thân xe.")]
        [SerializeField] private OptionalSkill1Orb optionalSkill1OrbPrefab;

        [Tooltip("Số lượng tàn hỏa đen khởi tạo sẵn trong Pool.")]
        [SerializeField, Min(0)] private int orbPoolSize = 6;

        private const int normalSkillIndex = 0;
        private const int specializedSkillIndex = 1;
        private const int optionalSkill1Index = 2;
        private const int optionalSkill2Index = 3;

        // Khoá định danh khối chỉ số cộng thêm của Shadow Predator (tự gỡ khi hết hiệu ứng).
        private const string ShadowPredatorBonusKey = "BlackShadow_ShadowPredator";
        private const byte FxCodeShadowPredatorOrb = 1;

        private bool isEnhanced = false;

        // Pool NormalSkill
        private readonly Stack<NormalSkill> skillPool = new Stack<NormalSkill>();
        private readonly HashSet<NormalSkill> allSkills = new HashSet<NormalSkill>();

        // Pool SpecializedSkill
        private readonly Stack<SpecializedSkill> specializedSkillPool = new Stack<SpecializedSkill>();
        private readonly HashSet<SpecializedSkill> allSpecializedSkills = new HashSet<SpecializedSkill>();
        private SpecializedSkill activeSpecializedSkill;

        /// <summary>Ảo ảnh do client tự dựng khi phát lại ShadowStep (chỉ để nhìn, không có gameplay).</summary>
        private SpecializedSkill m_ReplayIllusion;

        /// <summary>Đã đặt ảo ảnh phát lại chưa — lần bấm kế tiếp của host được hiểu là nhịp đổi chỗ.</summary>
        private bool m_ReplayIllusionPlaced;

        // Pool OptionalSkill1Orb
        private readonly Stack<OptionalSkill1Orb> orbPool = new Stack<OptionalSkill1Orb>();
        private readonly HashSet<OptionalSkill1Orb> allOrbs = new HashSet<OptionalSkill1Orb>();

        private void Start()
        {
            PrewarmNormalSkillPool();
            PrewarmSpecializedSkillPool();
            PrewarmOrbPool();
        }

        /// <summary>
        /// Đăng ký nhận event từ các skill con. Dùng OnEnable thay vì Start để việc
        /// đăng ký bám theo vòng đời bật/tắt của component; luôn gỡ trước rồi mới
        /// gắn lại nhằm tránh đăng ký trùng khi component được bật lại nhiều lần.
        /// </summary>
        private void OnEnable()
        {
            if (optionalSkill1 != null)
            {
                optionalSkill1.OnIsEnhancedChange -= OptionalSkill1_OnTimeEnhancedRunOut;
                optionalSkill1.OnIsEnhancedChange += OptionalSkill1_OnTimeEnhancedRunOut;
            }

            if (optionalSkill2_2 != null)
            {
                optionalSkill2_2.OnCloneExpired -= HandleOptionalSkill2CloneExpired;
                optionalSkill2_2.OnCloneExpired += HandleOptionalSkill2CloneExpired;
            }
        }

        /// <summary>
        /// Gỡ đăng ký khi component bị tắt. Người nghe tự quản lý đăng ký của mình,
        /// skill không bao giờ tự xoá subscriber.
        /// </summary>
        private void OnDisable()
        {
            if (optionalSkill1 != null)
                optionalSkill1.OnIsEnhancedChange -= OptionalSkill1_OnTimeEnhancedRunOut;

            if (optionalSkill2_2 != null)
                optionalSkill2_2.OnCloneExpired -= HandleOptionalSkill2CloneExpired;
        }

        private void HandleOptionalSkill2CloneExpired()
        {
            // Khi bản sao hết hạn hoặc bị đánh vỡ mà người chơi chưa kịp hoán đổi -> Kích hoạt full hồi chiêu (đã trừ CDR)
            float fullCooldown = GetCooldownWithReduction(optionalSkill2_2Cooldown);
            SetSkillCooldown(optionalSkill2Index, fullCooldown);
        }

        /// <summary>
        /// Đồng bộ trạng thái Shadow Predator: bật/tắt cờ cường hóa và cộng/trừ khối chỉ số Tấn công.
        /// Chỉ số được gắn theo key riêng nên không ghi đè buff của skill khác.
        /// </summary>
        private void OptionalSkill1_OnTimeEnhancedRunOut(bool obj)
        {
            isEnhanced = obj;

            if (obj)
            {
                TankStats attackBonus = TankStats.Zeroed();
                attackBonus.Attack = optionalSkill1AttackBonusRate;
                AddBonusStats(ShadowPredatorBonusKey, null, attackBonus);
            }
            else
            {
                RemoveBonusStats(ShadowPredatorBonusKey);
            }
        }

        protected override float GetBaseCooldown(int index)
        {
            if (index == normalSkillIndex)
                return normalSkillCooldown;

            if (index == specializedSkillIndex)
            {
                // Nếu ảo ảnh đang ở State 0 (đặt ảo ảnh) -> lần bấm này là kích nổ / đổi chỗ -> tính full cooldown
                if (activeSpecializedSkill != null && activeSpecializedSkill.SkillState == 0)
                    return specializedSkillCooldown;

                // Nếu chưa có ảo ảnh -> lần bấm này là đặt ảo ảnh -> cho phép bấm lần 2 sau recastDelay
                return recastDelay;
            }
            if (index == optionalSkill1Index)
            {
                if (Context.OptionSkill1 == 1) return optionalSkill1_2Cooldown;
                if (Context.OptionSkill1 == 2) return optionalSkill1_3Cooldown;
                return optionalSkill1Cooldown;
            }
            if (index == optionalSkill2Index)
            {
                if (Context.OptionSkill2 == 1) return optionalSkill2_1Cooldown;
                if (Context.OptionSkill2 == 2)
                {
                    // Nếu đang có bản sao ở State 1 (chờ hoán đổi) -> lần bấm này là hoán đổi vị trí -> tính full cooldown
                    if (optionalSkill2_2 != null && optionalSkill2_2.HasActiveClone)
                        return optionalSkill2_2Cooldown;

                    // Nếu chưa có bản sao -> lần bấm này là tạo bản sao -> cho phép bấm lần 2 sau recastDelay
                    return recastDelay;
                }
                return optionalSkill2Cooldown;
            }

            return base.GetBaseCooldown(index);
        }

        /// <summary>
        /// Năng lượng hồi khi bắn Shadow Claw (kỹ năng thường). Các kỹ năng khác không hồi năng lượng.
        /// </summary>
        protected override float GetSkillEnergyGain(int index)
        {
            // GDD: Shadow Claw chỉ hồi 10 EN khi đánh trúng mục tiêu, không hồi lúc bấm.
            return 0f;
        }

        /// <summary>
        /// Năng lượng tiêu hao theo từng biến thể kỹ năng tùy chọn:
        /// ShadowStep 40, Shadow Predator 45, Shadow Link 50, Shadow Guard 40,
        /// Shadow Ambush 50, Shadow Possession 60, Shadow Exchange 65.
        /// </summary>
        public override float GetSkillEnergyCost(int index)
        {
            if (index == specializedSkillIndex)
            {
                // Bấm lần 1 (chưa có ảo ảnh) = đặt bóng: tốn năng lượng.
                // Bấm lần 2 (ảo ảnh đang ở State 0) = hoán đổi vị trí + kích nổ: MIỄN PHÍ năng lượng,
                // vì lần bấm này không tạo thêm ảo ảnh nào — chỉ dùng lại cái đã trả năng lượng để đặt.
                // Điều kiện này trùng với cách tính hồi chiêu trong GetBaseCooldown.
                if (activeSpecializedSkill != null && activeSpecializedSkill.SkillState == 0)
                    return 0f;

                return specializedSkillEnergyCost;
            }

            if (index == optionalSkill1Index)
            {
                if (Context.OptionSkill1 == 1) return optionalSkill1_2EnergyCost;
                if (Context.OptionSkill1 == 2) return optionalSkill1_3EnergyCost;
                return optionalSkill1EnergyCost;
            }

            if (index == optionalSkill2Index)
            {
                if (Context.OptionSkill2 == 1) return optionalSkill2_1EnergyCost;
                if (Context.OptionSkill2 == 2)
                {
                    if (optionalSkill2_2 != null && optionalSkill2_2.HasActiveClone) return 0f;
                    return optionalSkill2_2EnergyCost;
                }
                return optionalSkill2EnergyCost;
            }

            return base.GetSkillEnergyCost(index);
        }

        protected override void OnUseSkill(int index)
        {
            if (index == normalSkillIndex)
            {
                FireNormalSkill(isEnhanced);
                return;
            }

            if (index == specializedSkillIndex)
            {
                UseSpecializedSkill();
                return;
            }
            if (index == optionalSkill1Index)
            {
                UseOptionalSkill1();
                return;
            }
            if (index == optionalSkill2Index)
            {
                UseOptionalSkill2();
                return;
            }
            base.OnUseSkill(index);
        }
        private void UseOptionalSkill1()
        {
            if (Context.OptionSkill1 == 1)
            {
                if (optionalSkill1_2 != null)
                {
                    bool isLinked = optionalSkill1_2.Initialize(this, LookTarget);
                    if (!isLinked)
                    {
                        // Không tìm thấy xe đồng minh hợp lệ dưới con trỏ chuột -> hoàn lại hồi chiêu
                        ReduceSkillCooldown(optionalSkill1Index, GetCooldown(optionalSkill1Index));
                    }
                }
            }
            else if (Context.OptionSkill1 == 2)
            {
                if (optionalSkill1_3 != null)
                {
                    bool isShielded = optionalSkill1_3.Initialize(this, LookTarget);
                    if (!isShielded)
                    {
                        // Không tìm thấy xe đồng minh hợp lệ dưới con trỏ chuột -> hoàn lại hồi chiêu
                        ReduceSkillCooldown(optionalSkill1Index, GetCooldown(optionalSkill1Index));
                    }
                }
            }
            else
            {
                optionalSkill1?.Initialize();
            }
        }

        private void UseOptionalSkill2()
        {
            if (Context.OptionSkill2 == 1)
            {
                if (optionalSkill2_1 != null)
                {
                    bool success = optionalSkill2_1.Initialize(this, LookTarget);
                    if (!success)
                    {
                        // Không tìm thấy xe đồng minh hợp lệ dưới con trỏ chuột -> hoàn lại hồi chiêu
                        ReduceSkillCooldown(optionalSkill2Index, GetCooldown(optionalSkill2Index));
                    }
                }
            }
            else if (Context.OptionSkill2 == 2)
            {
                if (optionalSkill2_2 != null)
                {
                    bool success = optionalSkill2_2.Execute(this, LookTarget);
                    if (!success)
                    {
                        // Không tìm thấy xe đồng minh hợp lệ dưới con trỏ chuột -> hoàn lại hồi chiêu
                        ReduceSkillCooldown(optionalSkill2Index, GetCooldown(optionalSkill2Index));
                    }
                }
            }
            else
            {
                if (optionalSkill2 != null)
                {
                    bool success = optionalSkill2.Initialize(this, LookTarget);
                    if (!success)
                    {
                        // Không tìm thấy kẻ địch hợp lệ dưới con trỏ chuột -> hoàn lại hồi chiêu
                        ReduceSkillCooldown(optionalSkill2Index, GetCooldown(optionalSkill2Index));
                    }
                }
            }
        }

        #region Normal Skill Logic
        private void PrewarmNormalSkillPool()
        {
            if (normalSkill == null)
            {
                Debug.LogWarning($"[{nameof(TankBrain_BlackShadow)}] Chưa gán prefab/mẫu NormalSkill.", this);
                return;
            }

            for (int i = 0; i < initialPoolSize; i++)
            {
                NormalSkill skillInstance = CreateNormalSkillInstance();
                if (skillInstance != null)
                    skillPool.Push(skillInstance);
            }
        }

        private NormalSkill CreateNormalSkillInstance()
        {
            if (normalSkill == null)
                return null;

            NormalSkill skillInstance = Instantiate(normalSkill, transform.position, Quaternion.identity);
            if (skillInstance == null)
                return null;

            skillInstance.transform.SetParent(null);
            skillInstance.gameObject.SetActive(true);
            skillInstance.Clear();
            skillInstance.gameObject.SetActive(false);

            allSkills.Add(skillInstance);
            return skillInstance;
        }

        private NormalSkill GetNormalSkillFromPool()
        {
            while (skillPool.Count > 0)
            {
                NormalSkill skillInstance = skillPool.Pop();
                if (skillInstance != null)
                    return skillInstance;
            }

            return CreateNormalSkillInstance();
        }

        private void ReturnNormalSkillToPool(NormalSkill skillInstance)
        {
            if (skillInstance == null)
                return;

            skillInstance.Clear();
            skillInstance.gameObject.SetActive(false);

            if (!skillPool.Contains(skillInstance))
                skillPool.Push(skillInstance);
        }

        private void FireNormalSkill(bool isEnhanced = false)
        {
            if (normalSkill == null)
            {
                Debug.LogWarning($"[{nameof(TankBrain_BlackShadow)}] Chưa gán NormalSkill.", this);
                return;
            }

            if (View == null || View.Muzzle == null)
            {
                Debug.LogWarning($"[{nameof(TankBrain_BlackShadow)}] Không tìm thấy View hoặc Muzzle (nòng súng).", this);
                return;
            }

            if (!HasLookTarget)
                return;

            Transform muzzle = View.Muzzle;

            Vector2 direction = LookTarget - (Vector2)muzzle.position;
            if (direction.sqrMagnitude <= 0.0001f)
                return;

            direction.Normalize();

            float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
            Quaternion rotation = Quaternion.Euler(0f, 0f, angle);

            NormalSkill skillInstance = GetNormalSkillFromPool();
            if (skillInstance == null)
                return;

            skillInstance.transform.SetParent(null);
            skillInstance.transform.SetPositionAndRotation(muzzle.position, rotation);

            skillInstance.Initialize(direction, ReturnNormalSkillToPool,isEnhanced);
            skillInstance.TargetFound += OnNormalSkillTargetFound;

            skillInstance.gameObject.SetActive(true);
        }

        private void OnNormalSkillTargetFound(NormalSkill skillInstance, EnemyBrain enemy)
        {
            if (enemy == null)
                return;

            // Sát thương gốc = Tấn công * Scale kỹ năng * (1 + Tỉ lệ sát thương).
            // Với Shadow Claw: Scale = normalSkillScale (mặc định 0.9 = 90% Tấn công).
            float damage = CombatUtility.CalculateTankRawDamage(Stats.Attack, normalSkillScale, Stats.DamageRate);

            bool hadAmbushBuff = optionalSkill2 != null && optionalSkill2.HasBackstabBuff;

            DamageInfo info = new DamageInfo(this, enemy, damage, Stats.ArmorPenetration, skillInstance.transform.position, sourceType: DamageSourceType.NormalSkill);
            enemy.TakeDamage(info);

            // Hồi 10 EN khi đánh trúng mục tiêu (GDD)
            GainEnergy(normalSkillEnergyGain, normalSkillIndex);

            // Shadow Ambush: nếu đòn đánh tiếp theo đánh trúng từ phía sau lưng địch thì gây thêm 1 đòn riêng 200% ATK
            if (hadAmbushBuff && enemy.IsAlive && optionalSkill2 != null && optionalSkill2.HasBackstabBuff)
            {
                if (optionalSkill2.CheckAndConsumeBackstab(transform.position, enemy))
                {
                    float bonusDamage = CombatUtility.CalculateTankRawDamage(Stats.Attack, 2.0f, Stats.DamageRate);
                    DamageInfo bonusInfo = new DamageInfo(this, enemy, bonusDamage, Stats.ArmorPenetration, enemy.transform.position, sourceType: DamageSourceType.OptionSkill2);
                    enemy.TakeDamage(bonusInfo);
                }
            }

            if (!enemy.IsAlive && isEnhanced)
            {
                ReduceSkillCooldown(specializedSkillIndex, cooldownReductionKillingInEnhanced);
                SpawnOptionalSkill1Orb(enemy.transform.position);
            }
        }
        #endregion

        #region Specialized Skill Logic
        private void PrewarmSpecializedSkillPool()
        {
            if (specializedSkill == null)
            {
                Debug.LogWarning($"[{nameof(TankBrain_BlackShadow)}] Chưa gán prefab/mẫu SpecializedSkill.", this);
                return;
            }

            for (int i = 0; i < specializedPoolSize; i++)
            {
                SpecializedSkill skillInstance = CreateSpecializedSkillInstance();
                if (skillInstance != null)
                    specializedSkillPool.Push(skillInstance);
            }
        }

        private SpecializedSkill CreateSpecializedSkillInstance()
        {
            if (specializedSkill == null)
                return null;

            SpecializedSkill skillInstance = Instantiate(specializedSkill, transform.position, Quaternion.identity);
            if (skillInstance == null)
                return null;

            skillInstance.transform.SetParent(null);
            skillInstance.gameObject.SetActive(true);
            skillInstance.Clear();
            skillInstance.gameObject.SetActive(false);

            allSpecializedSkills.Add(skillInstance);
            return skillInstance;
        }

        private SpecializedSkill GetSpecializedSkillFromPool()
        {
            while (specializedSkillPool.Count > 0)
            {
                SpecializedSkill skillInstance = specializedSkillPool.Pop();
                if (skillInstance != null)
                    return skillInstance;
            }

            return CreateSpecializedSkillInstance();
        }

        private void ReturnSpecializedSkillToPool(SpecializedSkill skillInstance)
        {            if (skillInstance == null)
                return;

            if (activeSpecializedSkill == skillInstance)
            {
                activeSpecializedSkill = null;
            }

            skillInstance.Clear();
            skillInstance.gameObject.SetActive(false);

            if (!specializedSkillPool.Contains(skillInstance))
                specializedSkillPool.Push(skillInstance);
        }

        /// <summary>
        /// Dựng lại hình ảnh ShadowStep trên client theo đúng 2 nhịp như host:
        /// nhịp 1 đặt ảo ảnh tại điểm ngắm, nhịp 2 nổ ảo ảnh + bùng khói tại vị trí cũ và vị trí mới.
        /// </summary>
        private void ReplaySpecializedVisual()
        {
            Vector2 aim = HasLookTarget ? LookTarget : (Vector2)transform.position;

            if (!m_ReplayIllusionPlaced)
            {
                SpecializedSkill illusion = GetSpecializedSkillFromPool();
                if (illusion == null)
                    return;

                illusion.transform.SetParent(null);
                illusion.transform.position = aim;
                illusion.Initialize(aim, ReturnSpecializedSkillToPool);
                illusion.gameObject.SetActive(true);

                m_ReplayIllusion = illusion;
                m_ReplayIllusionPlaced = true;
                return;
            }

            // Nhịp 2: nổ ảo ảnh (khói ở vị trí mới) rồi bùng khói ở vị trí cũ do host gửi kèm.
            if (m_ReplayIllusion != null && m_ReplayIllusion.gameObject.activeSelf)
            {
                m_ReplayIllusion.Explode();
            }
            else
            {
                SpawnReplaySmoke(aim);
            }

            m_ReplayIllusion = null;
            m_ReplayIllusionPlaced = false;

            SpawnReplaySmoke(RemoteFxOrigin);
        }

        /// <summary>Bùng một cột khói tại vị trí chỉ định (dùng pool sẵn có của ShadowStep).</summary>
        private void SpawnReplaySmoke(Vector2 position)
        {
            SpecializedSkill smoke = GetSpecializedSkillFromPool();
            if (smoke == null)
                return;

            smoke.transform.SetParent(null);
            smoke.transform.position = position;
            smoke.Initialize(position, ReturnSpecializedSkillToPool);
            smoke.gameObject.SetActive(true);
            smoke.Explode();
        }

        private void UseSpecializedSkill()
        {
            // Chơi mạng: client chỉ dựng hình ảnh cho 2 nhịp của ShadowStep (đặt ảo ảnh → đổi chỗ).
            // Không dựa vào trạng thái ảo ảnh cục bộ vì host mới là bên quyết định; vị trí cũ lấy từ gói replay.
            if (IsRemoteFxReplay)
            {
                ReplaySpecializedVisual();
                return;
            }

            if (specializedSkill == null)
            {
                Debug.LogWarning($"[{nameof(TankBrain_BlackShadow)}] Chưa gán SpecializedSkill.", this);
                return;
            }

            // GIAI ĐOẠN 2: Ảo ảnh đang ở State 0 (chờ đổi chỗ) -> Đổi vị trí và kích nổ
            if (activeSpecializedSkill != null && activeSpecializedSkill.SkillState == 0)
            {
                Vector2 oldPosition = transform.position;
                Vector2 targetPosition = activeSpecializedSkill.CopyPosition;

                // Đổi vị trí xe tăng tới vị trí ảo ảnh (đi qua NetTeleport để server cho phép
                // dịch chuyển tức thời và gửi vị trí xuống chủ xe trong phiên mạng).
                NetTeleport.Move(this, targetPosition);

                // Kích nổ ảo ảnh
                SpecializedSkill explodingSkill = activeSpecializedSkill;
                activeSpecializedSkill = null;
                explodingSkill.Explode();

                SpecializedSkill tankSmoke = GetSpecializedSkillFromPool();
                if(tankSmoke != null)
                {
                    tankSmoke.transform.SetParent(null);
                    tankSmoke.transform.position =oldPosition;
                    tankSmoke.Initialize(oldPosition, ReturnSpecializedSkillToPool);
                    tankSmoke.gameObject.SetActive(true);
                    tankSmoke.Explode();
                }
                return;
            }

            // GIAI ĐOẠN 1: Chưa có ảo ảnh -> Đặt ảo ảnh tại vị trí chuột (LookTarget)
            if (!HasLookTarget)
                return;

            SpecializedSkill skillInstance = GetSpecializedSkillFromPool();
            if (skillInstance == null)
                return;

            Vector2 spawnPosition = LookTarget;
            skillInstance.transform.SetParent(null);
            skillInstance.transform.position = spawnPosition;

            skillInstance.Initialize(spawnPosition, ReturnSpecializedSkillToPool);
            skillInstance.TargetFound += OnSpecializedSkillTargetFound;

            skillInstance.gameObject.SetActive(true);
            activeSpecializedSkill = skillInstance;
        }

        private void OnSpecializedSkillTargetFound(SpecializedSkill skillInstance, EnemyBrain enemy)
        {
            if (enemy == null)
                return;

            // Sát thương nổ của ShadowStep: Tấn công * 1.5 * (1 + Tỉ lệ sát thương).
            float damage = CombatUtility.CalculateTankRawDamage(Stats.Attack, specializedSkillScale, Stats.DamageRate);

            DamageInfo info = new DamageInfo(this, enemy, damage, Stats.ArmorPenetration, skillInstance.transform.position, sourceType: DamageSourceType.SpecialSkill);
            enemy.TakeDamage(info);

            if (!enemy.IsAlive && isEnhanced)
            {
                ReduceSkillCooldown(specializedSkillIndex, cooldownReductionKillingInEnhanced);
                SpawnOptionalSkill1Orb(enemy.transform.position);
            }
        }
        #endregion

        #region Optional Skill 1 Orb Logic
        /// <summary>
        /// Khởi tạo sẵn một lượng đốm tàn hỏa đen trong Object Pool.
        /// </summary>
        private void PrewarmOrbPool()
        {
            if (optionalSkill1OrbPrefab == null)
                return;

            for (int i = 0; i < orbPoolSize; i++)
            {
                OptionalSkill1Orb orbInstance = CreateOrbInstance();
                if (orbInstance != null)
                    orbPool.Push(orbInstance);
            }
        }

        /// <summary>
        /// Tạo instance mới cho OptionalSkill1Orb và đưa vào danh sách quản lý.
        /// </summary>
        private OptionalSkill1Orb CreateOrbInstance()
        {
            if (optionalSkill1OrbPrefab == null)
                return null;

            OptionalSkill1Orb orbInstance = Instantiate(optionalSkill1OrbPrefab, transform.position, Quaternion.identity);
            if (orbInstance == null)
                return null;

            orbInstance.transform.SetParent(null);
            orbInstance.gameObject.SetActive(true);
            orbInstance.Clear();
            orbInstance.gameObject.SetActive(false);

            allOrbs.Add(orbInstance);
            return orbInstance;
        }

        /// <summary>
        /// Lấy một đốm tàn hỏa đen khả dụng từ Pool (hoặc tạo mới nếu rỗng).
        /// </summary>
        private OptionalSkill1Orb GetOrbFromPool()
        {
            while (orbPool.Count > 0)
            {
                OptionalSkill1Orb orb = orbPool.Pop();
                if (orb != null)
                    return orb;
            }

            return CreateOrbInstance();
        }

        /// <summary>
        /// Thu hồi đốm tàn hỏa đen về Pool sau khi đã chạm vào thân xe.
        /// </summary>
        private void ReturnOrbToPool(OptionalSkill1Orb orb)
        {
            if (orb == null)
                return;

            orb.Clear();
            orb.gameObject.SetActive(false);

            if (!orbPool.Contains(orb))
                orbPool.Push(orb);
        }

        /// <summary>Client dựng lại orb tàn hỏa đen khi máy chủ hạ gục mục tiêu trong trạng thái Shadow Predator.</summary>
        public override void PlayRemoteTankFx(byte fxCode, Vector3 position)
        {
            if (HasGameplayAuthority) return;
            if (fxCode != FxCodeShadowPredatorOrb) return;
            SpawnOptionalSkill1Orb(position);
        }

        /// <summary>
        /// Sinh tàn hỏa đen tại vị trí kẻ địch chết và bắt đầu bay hút về thân xe tank.
        /// </summary>
        private void SpawnOptionalSkill1Orb(Vector2 spawnPosition)
        {
            if (optionalSkill1OrbPrefab == null)
                return;

            OptionalSkill1Orb orb = GetOrbFromPool();
            if (orb == null)
                return;

            orb.transform.SetParent(null);
            orb.Initialize(spawnPosition, transform, ReturnOrbToPool);

            if (HasGameplayAuthority && NetworkSessionActive)
            {
                NetSkillFx.Instance?.BroadcastTankFx(this, FxCodeShadowPredatorOrb, spawnPosition);
            }
        }
        #endregion

        private void OnDestroy()
        {
            foreach (NormalSkill skillInstance in allSkills)
            {
                if (skillInstance != null)
                    Destroy(skillInstance.gameObject);
            }
            allSkills.Clear();
            skillPool.Clear();

            foreach (SpecializedSkill skillInstance in allSpecializedSkills)
            {
                if (skillInstance != null)
                    Destroy(skillInstance.gameObject);
            }
            allSpecializedSkills.Clear();
            specializedSkillPool.Clear();

            foreach (OptionalSkill1Orb orb in allOrbs)
            {
                if (orb != null)
                    Destroy(orb.gameObject);
            }
            allOrbs.Clear();
            orbPool.Clear();
            if (optionalSkill1 != null)
                optionalSkill1.OnIsEnhancedChange -= OptionalSkill1_OnTimeEnhancedRunOut;
            if (optionalSkill2_2 != null)
                optionalSkill2_2.OnCloneExpired -= HandleOptionalSkill2CloneExpired;
        }
    }
}
