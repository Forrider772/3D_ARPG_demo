using UnityEngine;

namespace P0
{
    /// <summary>
    /// 神龛：回满 HP / 能量 / 药水，并重置这个房间里的敌人。
    /// P0 只有一座，作用是让测试者能快速重复同一次战斗（§9 神龛规则的最小版）。
    /// </summary>
    public sealed class P0Shrine : MonoBehaviour
    {
        public Tuning t;
        public float range = 2.8f;
        public GuardEnemy enemy;
        public Vector3 enemySpawnPosition = new Vector3(0f, 0.12f, 4.5f);
        public Quaternion enemySpawnRotation = Quaternion.Euler(0f, 180f, 0f);

        public bool InRange(Vector3 position)
        {
            Vector3 d = position - transform.position;
            d.y = 0f;
            return d.magnitude <= range;
        }

        public void Use(PlayerActor player)
        {
            if (player == null)
                return;
            player.ResetTo(ArrivalPoint());
            if (enemy != null)
                enemy.ResetTo(enemySpawnPosition, enemySpawnRotation);
            if (P0Feedback.Instance != null)
                P0Feedback.Instance.Play("execute", 0.45f);
        }

        public Vector3 ArrivalPoint()
        {
            Vector3 p = transform.position + transform.forward * 1.6f;
            p.y = 0.12f;
            return p;
        }
    }
}
