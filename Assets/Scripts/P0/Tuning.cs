using System;
using System.IO;
using UnityEngine;

namespace P0
{
    /// <summary>
    /// P0 唯一的一份调参表。设计文档第 5、6、8 节的数值都在这里；
    /// 运行中改字段立刻生效（P0Hud 的 F1 面板就是直接改它）。
    /// </summary>
    [Serializable]
    public class Tuning
    {
        [Header("玩家（盾战）")]
        public float playerMaxHp = 100f;
        public float moveSpeed = 3.4f;          // m/s，无精力条
        public float blockMoveSpeed = 0.8f;     // 格挡时被压在 0.8
        public float turnRate = 900f;           // 度/秒
        public float gravity = 22f;

        [Header("闪避（免费，没能量时的逃生手段）")]
        public float dodgeDuration = 0.32f;
        public float dodgeIframeStart = 0.06f;
        public float dodgeIframeEnd = 0.26f;    // 共 0.20s 无敌
        public float dodgeDistance = 2.4f;
        public float dodgeCooldown = 0.25f;

        [Header("圣火能量")]
        public float energyMax = 100f;
        public float energyRegenCombat = 3f;     // 战斗内 3/s
        public float energyRegenOutOfCombat = 6f;// 脱战 6/s
        public float outOfCombatDelay = 2f;      // 脱战 2s 后生效
        public float spendPause = 1f;            // 消耗后暂停被动回复 1s
        public float killEnergy = 15f;           // 任意来源击杀 +15
        public float executeEnergy = 30f;

        [Header("格挡（盾战）")]
        public float blockDamageReduction = 0.8f;    // 挡下 80%
        public float blockEnergyMul = 1f;            // 盾战 1.0 / 刺客 1.2 / 狂战士 1.2
        public float blockCostFlat = 10f;            // 耗能 = (10 + 原始伤害*0.8) * 系数
        public float blockCostPerDamage = 0.8f;
        public float blockCostMin = 15f;
        public float guardBreakDamage = 0.5f;        // 破防时承受 50%
        public float guardBreakStagger = 1f;

        [Header("药水")]
        public float potionHeal = 35f;
        public float potionDuration = 0.8f;
        public int potionCharges = 3;

        [Header("轻击 1/2/3")]
        public AttackDef light1 = new AttackDef
        {
            name = "轻击 1", windup = 0.28f, active = 0.10f, recover = 0.34f,
            damage = 14f, poise = 10f, poiseVsShield = 0f, damageVsShield = 0f,
            shieldPressure = 0f, energyGain = 10f, reach = 2.2f, arc = 110f
        };

        public AttackDef light2 = new AttackDef
        {
            name = "轻击 2", windup = 0.24f, active = 0.10f, recover = 0.36f,
            damage = 15f, poise = 12f, poiseVsShield = 0f, damageVsShield = 0f,
            shieldPressure = 0f, energyGain = 10f, reach = 2.2f, arc = 110f
        };

        public AttackDef light3 = new AttackDef
        {
            name = "轻击 3", windup = 0.32f, active = 0.12f, recover = 0.45f,
            damage = 18f, poise = 16f, poiseVsShield = 0f, damageVsShield = 0f,
            shieldPressure = 0f, energyGain = 12f, reach = 2.4f, arc = 130f, knockback = 1.2f
        };

        [Header("重击（唯一不耗能的开盾手段）")]
        public AttackDef heavy = new AttackDef
        {
            name = "重击", windup = 0.60f, active = 0.12f, recover = 0.68f,
            damage = 34f, poise = 25f, poiseVsShield = 35f, damageVsShield = 0.4f,
            shieldPressure = 1f, energyGain = 20f, reach = 2.5f, arc = 90f, knockback = 0.8f
        };

        [Header("处决")]
        public float executeDamage = 45f;
        public float executeDuration = 1f;
        public float executeRange = 2.6f;

        [Header("敌人：盾卫")]
        public float enemyMaxHp = 110f;
        public float enemyPoise = 70f;
        public float enemyStagger = 1.2f;          // 削韧归零后硬直
        public float enemyShieldOpenTime = 3f;     // 两次重击后开盾时长
        public float enemyShieldPressureNeeded = 2f;
        public float enemyPoiseRegenDelay = 3f;
        public float enemyPoiseRegenRate = 8f;
        public float enemyMoveSpeed = 2.6f;
        public float enemyAttackCooldown = 1.6f;
        public float enemyAggroRange = 14f;
        public float enemyBashDamage = 14f;
        public float enemyBashWindup = 0.45f;
        public float enemyBashPoiseToPlayer = 0f;
        public float enemyOverheadDamage = 26f;
        public float enemyOverheadWindup = 0.70f;
        public float enemyReach = 2.4f;
        public float enemyArc = 100f;

        [Header("占位技能：焰击（示例，非定稿）")]
        public float skillCost = 25f;
        public float skillCast = 0.35f;
        public float skillCooldown = 0f;           // 焰击无冷却
        public float gcd = 0.8f;
        public float flameDuration = 6f;
        public float flameDamageMul = 1.4f;
        public float flamePoiseMul = 1.5f;
        public float flameShieldPierce = 0.5f;

        [Header("反馈")]
        public float hitStopMs = 60f;
        public float hitStopScale = 0.05f;
        public float shakeAmp = 0.16f;
        public float shakeDuration = 0.16f;

        [Header("相机")]
        public float camDistance = 4.2f;
        public float camHeight = 1.55f;
        public float camShoulder = 0.55f;
        public float camPitchMin = -30f;
        public float camPitchMax = 55f;
        public float camMouseSensitivity = 2.1f;
        public float camCollisionRadius = 0.28f;
        public float lockRange = 14f;
        public float lockCone = 70f;

        // ------------------------------------------------------------------

        public AttackDef LightAt(int index)
        {
            switch (index)
            {
                case 0: return light1;
                case 1: return light2;
                default: return light3;
            }
        }

        /// <summary>格挡一次攻击要扣多少能量（按未减伤的原始伤害算）。</summary>
        public float BlockCost(float rawDamage)
        {
            float cost = (blockCostFlat + rawDamage * blockCostPerDamage) * blockEnergyMul;
            return Mathf.Max(blockCostMin, cost);
        }

        public Tuning Clone()
        {
            return JsonUtility.FromJson<Tuning>(JsonUtility.ToJson(this));
        }

        public static string SavePath =>
            Path.Combine(Application.persistentDataPath, "P0_Tuning.json");

        public void SaveToDisk()
        {
            File.WriteAllText(SavePath, JsonUtility.ToJson(this, true));
        }

        /// <summary>读盘；没有文件就返回 null（用代码里的默认值）。</summary>
        public static Tuning LoadFromDisk()
        {
            if (!File.Exists(SavePath))
                return null;
            try
            {
                Tuning loaded = JsonUtility.FromJson<Tuning>(File.ReadAllText(SavePath));
                return loaded ?? Defaults();
            }
            catch (Exception e)
            {
                Debug.LogWarning("P0 调参表读取失败：" + e.Message);
                return null;
            }
        }

        public static Tuning Defaults()
        {
            return new Tuning();
        }
    }
}
