using UnityEngine;

namespace P0
{
    /// <summary>
    /// 圣火能量：唯一战斗资源。只做"存 / 花 / 回 / 暂停被动回复"四件事，
    /// 所有收支数值都在 Tuning 里。
    /// </summary>
    public sealed class P0Energy : MonoBehaviour
    {
        public Tuning t;

        public float Value { get; private set; }
        public float Max => t == null ? 100f : t.energyMax;
        public float Ratio => Max <= 0f ? 0f : Mathf.Clamp01(Value / Max);
        public bool IsEmpty => Value <= 0.01f;

        private float pauseTimer;
        private float idleTimer;   // 距离上次"参与战斗"过了多久

        private void Awake()
        {
            if (t == null)
                t = new Tuning();
            Value = t.energyMax;
        }

        public void SetTuning(Tuning tuning)
        {
            bool wasFull = t == null || Mathf.Approximately(Value, t.energyMax);
            t = tuning;
            if (wasFull)
                Value = t.energyMax;
            Value = Mathf.Min(Value, t.energyMax);
        }

        /// <summary>打架了（出手命中 / 被打 / 格挡 / 处决）。重置脱战计时。</summary>
        public void MarkCombat() => idleTimer = 0f;

        public bool InCombat => t != null && idleTimer < t.outOfCombatDelay;

        /// <summary>花能量。不够就返回 false，调用方自己决定后果（格挡破防 / 技能不可用）。</summary>
        public bool TrySpend(float cost)
        {
            if (cost <= 0f)
                return true;
            if (Value + 0.0001f < cost)
                return false;
            Value -= cost;
            pauseTimer = t.spendPause;
            MarkCombat();
            return true;
        }

        /// <summary>扣能量但不检查够不够（格挡破防时把能量清到 0）。</summary>
        public void Drain(float amount)
        {
            Value = Mathf.Max(0f, Value - Mathf.Max(0f, amount));
            pauseTimer = t.spendPause;
            MarkCombat();
        }

        public void Gain(float amount)
        {
            if (amount <= 0f)
                return;
            Value = Mathf.Min(t.energyMax, Value + amount);
            MarkCombat();
        }

        public void Refill()
        {
            Value = t.energyMax;
            pauseTimer = 0f;
            idleTimer = 999f;
        }

        private void Update()
        {
            if (t == null)
                return;
            float dt = Time.deltaTime;
            idleTimer += dt;
            if (pauseTimer > 0f)
                pauseTimer -= dt;

            // 满能量：溢出浪费（HUD 会高亮提示花掉）
            if (Value >= t.energyMax)
            {
                Value = t.energyMax;
                return;
            }

            float regen = InCombat || pauseTimer > 0f ? (pauseTimer > 0f ? 0f : t.energyRegenCombat)
                                                      : t.energyRegenOutOfCombat;
            if (regen > 0f)
                Value = Mathf.Min(t.energyMax, Value + regen * dt);
        }
    }
}
