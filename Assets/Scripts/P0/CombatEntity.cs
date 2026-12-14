using UnityEngine;

namespace P0
{
    /// <summary>
    /// 玩家和敌人共用的"能被伤害的实体"：HP、死亡、受击闪白。
    /// 死亡/硬直这类状态差异留给各自的 Actor 处理。
    /// </summary>
    public class CombatEntity : MonoBehaviour
    {
        public Team team = Team.Player;
        public float maxHp = 100f;
        public float hp = 100f;
        public bool dead;
        public bool invulnerable;

        private Renderer[] renderers;
        private Color[] baseColors;
        private float flashUntil;
        private bool cached;

        protected virtual void Awake()
        {
            CacheRenderers();
            hp = maxHp;
        }

        public void CacheRenderers()
        {
            var all = GetComponentsInChildren<Renderer>(true);
            var list = new System.Collections.Generic.List<Renderer>();
            foreach (Renderer r in all)
            {
                if (r is MeshRenderer || r is SkinnedMeshRenderer)
                    list.Add(r);
            }
            renderers = list.ToArray();
            baseColors = new Color[renderers.Length];
            for (int i = 0; i < renderers.Length; i++)
                baseColors[i] = renderers[i].sharedMaterial != null ? renderers[i].sharedMaterial.color : Color.white;
            cached = true;
        }

        public Vector3 Center => transform.position + Vector3.up * 1.0f;

        public void SetMaxHp(float value, bool healToFull)
        {
            maxHp = Mathf.Max(1f, value);
            if (healToFull)
                hp = maxHp;
            else
                hp = Mathf.Min(hp, maxHp);
        }

        public void Heal(float amount)
        {
            if (dead)
                return;
            hp = Mathf.Min(maxHp, hp + amount);
        }

        public void RestoreFull()
        {
            dead = false;
            hp = maxHp;
            flashUntil = 0f;
            ApplyFlash(0f);
        }

        public void Flash() => flashUntil = Time.time + 0.09f;

        protected virtual void Update()
        {
            if (!cached)
                return;
            if (flashUntil > 0f && Time.time > flashUntil)
            {
                flashUntil = 0f;
                ApplyFlash(0f);
            }
            else if (flashUntil > 0f)
            {
                ApplyFlash(0.85f);
            }
        }

        private void ApplyFlash(float t)
        {
            if (!cached)
                return;
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] == null)
                    continue;
                renderers[i].material.color = Color.Lerp(baseColors[i], Color.white, t);
            }
        }

        /// <summary>扣血。返回 true 表示这一下打死了。</summary>
        public bool ApplyDamage(float amount)
        {
            if (dead || invulnerable || amount <= 0f)
                return false;
            hp -= amount;
            Flash();
            if (hp <= 0f)
            {
                hp = 0f;
                dead = true;
                return true;
            }
            return false;
        }
    }
}
