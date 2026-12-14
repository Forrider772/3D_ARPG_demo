using System;
using UnityEngine;

namespace P0
{
    /// <summary>
    /// 单次攻击的完整定义。玩家与敌人共用同一套结构，
    /// 让"前摇 / 判定 / 后摇 + 削韧 + 回能"成为一张可调的表。
    /// </summary>
    [Serializable]
    public class AttackDef
    {
        public string name = "attack";

        [Header("时序（秒）")]
        public float windup = 0.28f;   // 前摇：可被读招
        public float active = 0.10f;   // 判定帧
        public float recover = 0.34f;  // 后摇：承诺感来源

        [Header("伤害与削韧")]
        public float damage = 14f;
        public float poise = 10f;          // 命中身体时的削韧
        public float poiseVsShield = 0f;   // 打到盾牌时的削韧
        public float damageVsShield = 0f;  // 打到盾牌时的伤害倍率（1 = 全额）
        public float shieldPressure = 0f;  // 对盾累积压力，满 2 次开盾

        [Header("资源")]
        public float energyGain = 10f;     // 命中身体才回能；打盾为 0

        [Header("判定范围")]
        public float reach = 2.2f;
        public float arc = 110f;           // 总张角（度）
        public float knockback = 0f;

        public float Total => windup + active + recover;

        public static AttackDef New(string name, float windup, float active, float recover,
                                    float damage, float poise, float energyGain)
        {
            return new AttackDef
            {
                name = name,
                windup = windup,
                active = active,
                recover = recover,
                damage = damage,
                poise = poise,
                poiseVsShield = poise,
                damageVsShield = 1f,
                energyGain = energyGain
            };
        }
    }

    /// <summary>一次伤害结算的结果，用于决定回能 / 反馈 / 处决窗口。</summary>
    public struct HitResult
    {
        public bool hit;
        public bool shielded;    // 被盾牌挡住
        public bool dodged;      // 被闪避无敌帧躲过
        public bool staggered;   // 削韧归零，进入处决窗口
        public bool killed;
        public float damage;     // 实际扣血
        public float energy;     // 攻击方获得的能量
        public Vector3 point;

        public static HitResult Miss => new HitResult { hit = false };
    }

    public enum Team { Player, Enemy }

    public static class Palette
    {
        public static readonly Color Floor = new Color(0.30f, 0.29f, 0.27f);
        public static readonly Color Wall = new Color(0.42f, 0.40f, 0.36f);
        public static readonly Color Pillar = new Color(0.36f, 0.34f, 0.31f);
        public static readonly Color Player = new Color(0.55f, 0.72f, 0.95f);
        public static readonly Color Enemy = new Color(0.78f, 0.32f, 0.28f);
        public static readonly Color Shield = new Color(0.62f, 0.58f, 0.50f);
        public static readonly Color Weapon = new Color(0.80f, 0.78f, 0.72f);
        public static readonly Color Shrine = new Color(0.95f, 0.72f, 0.30f);
        public static readonly Color Telegraph = new Color(1f, 0.35f, 0.25f, 0.85f);
        public static readonly Color SwingArc = new Color(1f, 0.95f, 0.75f, 0.55f);
    }
}
