using UnityEngine;

namespace P0
{
    /// <summary>
    /// 盾卫：P0 唯一的敌人，也是"打盾不回能 / 重击开盾 / 削韧处决"三门课的考官。
    /// 只有两招（盾击、下劈），前摇全部可读；盾在正面才挡得住。
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class GuardEnemy : MonoBehaviour
    {
        public enum State { Idle, Chase, Telegraph, Strike, Recover, Staggered, Dead }

        public Tuning t;
        public CombatEntity Entity;
        public ArcVisual telegraph;
        public Transform shield;
        public Transform weapon;

        public State Current { get; private set; }
        public float Poise { get; private set; }
        public float PoiseMax => t == null ? 70f : t.enemyPoise;
        public bool ShieldUp => shieldOpenTimer <= 0f && shieldUp;
        public bool Executable => Current == State.Staggered && Entity != null && !Entity.dead;
        public bool Staggered => Current == State.Staggered;

        private CharacterController cc;
        private PlayerActor player;
        private float stateTime;
        private float poiseRegenTimer;
        private float shieldOpenTimer;
        private float attackCooldown;
        private bool shieldUp;
        private float shieldPressure;
        private bool strikeResolved;
        private bool overhead;
        private float verticalSpeed;
        private Vector3 spawn;
        private Quaternion spawnRotation;

        private void Awake()
        {
            cc = GetComponent<CharacterController>();
            if (t == null) t = new Tuning();
            if (Entity == null) Entity = GetComponent<CombatEntity>();
            spawn = transform.position;
            spawnRotation = transform.rotation;
            Poise = PoiseMax;
            shieldUp = true;
        }

        private void Start()
        {
            player = FindObjectOfType<PlayerActor>();
            ApplyVisualState();
        }

        public void Setup(Tuning tuning, PlayerActor target)
        {
            t = tuning;
            player = target;
            Poise = PoiseMax;
        }

        public void ResetTo(Vector3 position, Quaternion rotation)
        {
            spawn = position;
            spawnRotation = rotation;
            cc.enabled = false;
            transform.SetPositionAndRotation(position, rotation);
            cc.enabled = true;
            Poise = PoiseMax;
            shieldUp = true;
            shieldPressure = 0f;
            shieldOpenTimer = 0f;
            attackCooldown = 1f;
            Current = State.Chase;
            stateTime = 0f;
            Entity.RestoreFull();
            if (bodyRoot != null)
                bodyRoot.localRotation = Quaternion.identity;
            ApplyVisualState();
        }

        private Transform bodyRoot;

        public void SetBody(Transform body)
        {
            bodyRoot = body;
        }

        /// <summary>玩家打过来。返回的结果决定玩家回多少能、要不要播打盾音。</summary>
        public HitResult ReceiveAttack(AttackDef def, Vector3 from, float damageMul, float poiseMul, float pierce)
        {
            var result = new HitResult { hit = true, point = transform.position + Vector3.up * 1f };
            if (Entity.dead)
                return HitResult.Miss;

            Vector3 toAttacker = from - transform.position;
            toAttacker.y = 0f;
            bool frontal = toAttacker.sqrMagnitude < 0.0001f
                           || Vector3.Dot(transform.forward, toAttacker.normalized) > 0.15f;
            bool shielded = shieldUp && shieldOpenTimer <= 0f && frontal;

            float damage = def.damage * damageMul;
            float poiseDamage = def.poise * poiseMul;

            if (shielded)
            {
                result.shielded = true;
                result.energy = 0f;                     // 打盾：0 能量
                if (pierce > 0f)
                {
                    damage *= pierce;                    // 焰击穿盾
                    shieldPressure += def.shieldPressure;
                }
                else
                {
                    damage *= def.damageVsShield;
                    poiseDamage = def.poiseVsShield * poiseMul;
                    shieldPressure += def.shieldPressure;
                }
                if (shieldPressure >= t.enemyShieldPressureNeeded)
                    OpenShield();
            }
            else
            {
                result.energy = def.energyGain;          // 只有打中身体才回能
            }

            result.damage = damage;
            poiseRegenTimer = 0f;
            Poise -= poiseDamage;
            Entity.Flash();

            if (Entity.ApplyDamage(damage))
            {
                result.killed = true;
                Die();
                return result;
            }

            if (Poise <= 0f)
            {
                BreakPoise();
                result.staggered = true;
            }

            ApplyVisualState();
            return result;
        }

        private void BreakPoise()
        {
            Poise = 0f;
            Current = State.Staggered;
            stateTime = 0f;
            shieldOpenTimer = t.enemyShieldOpenTime;
            P0Feedback.Instance.Play("break", 0.8f);
            P0Feedback.Instance.HitStop(80f, t.hitStopScale);
            P0Notifier.Show("盾卫削韧归零：处决窗口开启（E）", 2f);
        }

        private void OpenShield()
        {
            shieldPressure = 0f;
            shieldOpenTimer = t.enemyShieldOpenTime;
            P0Notifier.Show("盾牌被打开 " + t.enemyShieldOpenTime.ToString("0.0") + "s", 2f);
            P0Feedback.Instance.Play("shield", 1f);
            ApplyVisualState();
        }

        private void Die()
        {
            Current = State.Dead;
            cc.enabled = false;
            if (bodyRoot != null)
                bodyRoot.localRotation = Quaternion.Euler(0f, 0f, 88f);
            if (shield != null)
                shield.gameObject.SetActive(false);
            P0Feedback.Instance.Play("death", 0.9f);
            P0Notifier.Show("盾卫倒下。按 R 重置房间再来一次", 4f);
        }

        private Vector3 FlatTo(Vector3 point)
        {
            Vector3 d = point - transform.position;
            d.y = 0f;
            return d;
        }

        private void Update()
        {
            if (t == null || Entity == null)
                return;

            float dt = Time.deltaTime;
            stateTime += dt;
            if (attackCooldown > 0f) attackCooldown -= dt;

            if (Current == State.Dead)
            {
                ApplyMotion(Vector3.zero, dt);
                return;
            }

            if (shieldOpenTimer > 0f)
            {
                shieldOpenTimer -= dt;
                if (shieldOpenTimer <= 0f)
                {
                    shieldUp = true;
                    P0Notifier.Show("盾卫重新举盾", 1.5f);
                }
                ApplyVisualState();
            }

            // 削韧回复
            if (Current != State.Staggered)
            {
                poiseRegenTimer += dt;
                if (poiseRegenTimer > t.enemyPoiseRegenDelay && Poise < PoiseMax)
                    Poise = Mathf.Min(PoiseMax, Poise + t.enemyPoiseRegenRate * dt);
            }

            if (player == null)
            {
                player = FindObjectOfType<PlayerActor>();
                return;
            }

            switch (Current)
            {
                case State.Idle:
                case State.Chase:
                    TickChase(dt);
                    break;
                case State.Telegraph:
                    TickTelegraph(dt);
                    break;
                case State.Strike:
                    TickStrike(dt);
                    break;
                case State.Recover:
                    TickRecover(dt);
                    break;
                case State.Staggered:
                    ApplyMotion(Vector3.zero, dt);
                    if (stateTime >= t.enemyStagger)
                    {
                        Poise = PoiseMax;
                        poiseRegenTimer = 0f;
                        Current = State.Chase;
                        stateTime = 0f;
                        ApplyVisualState();
                    }
                    break;
            }
        }

        private void TickChase(float dt)
        {
            Vector3 to = FlatTo(player.transform.position);
            float dist = to.magnitude;

            FaceAngle(to, dt, 360f);

            if (dist > t.enemyReach * 0.8f)
            {
                Vector3 wish = to.normalized * t.enemyMoveSpeed;
                ApplyMotion(wish, dt);
            }
            else
            {
                ApplyMotion(Vector3.zero, dt);
            }

            bool inCone = dist > 0.01f && Vector3.Angle(transform.forward, to) < t.enemyArc * 0.5f;
            if (attackCooldown <= 0f && dist <= t.enemyReach * 1.05f && inCone)
                StartTelegraph();
        }

        private void StartTelegraph()
        {
            overhead = Random.value < 0.35f;
            Current = State.Telegraph;
            stateTime = 0f;
            strikeResolved = false;
            ApplyVisualState();

            float windup = overhead ? t.enemyOverheadWindup : t.enemyBashWindup;
            if (telegraph != null)
                telegraph.Show(t.enemyReach, t.enemyArc, Palette.Telegraph, windup);
            P0Feedback.Instance.Play("telegraph", 0.35f);
        }

        private void TickTelegraph(float dt)
        {
            ApplyMotion(Vector3.zero, dt);
            FaceAngle(FlatTo(player.transform.position), dt, 120f);   // 前摇期间还能微调朝向

            float windup = overhead ? t.enemyOverheadWindup : t.enemyBashWindup;
            if (weapon != null)
            {
                float p = Mathf.Clamp01(stateTime / windup);
                weapon.localRotation = Quaternion.Euler(
                    Mathf.Lerp(0f, overhead ? -80f : -45f, p), 0f, 0f);
            }

            if (stateTime >= windup)
            {
                Current = State.Strike;
                stateTime = 0f;
            }
        }

        private void TickStrike(float dt)
        {
            ApplyMotion(Vector3.zero, dt);
            if (!strikeResolved)
            {
                strikeResolved = true;
                float damage = overhead ? t.enemyOverheadDamage : t.enemyBashDamage;
                Vector3 to = FlatTo(player.transform.position);
                float dist = to.magnitude;
                bool inCone = dist > 0.01f && Vector3.Angle(transform.forward, to) < t.enemyArc * 0.5f;
                if (dist <= t.enemyReach + 0.35f && inCone)
                    player.ReceiveAttack(damage, player.transform.position, transform.position);
                else
                    P0Notifier.Show("你绕开了这一下", 0.9f);

                if (weapon != null)
                    weapon.localRotation = Quaternion.Euler(55f, 0f, 0f);
            }
            if (stateTime >= 0.12f)
            {
                Current = State.Recover;
                stateTime = 0f;
            }
        }

        private void TickRecover(float dt)
        {
            ApplyMotion(Vector3.zero, dt);
            if (weapon != null)
                weapon.localRotation = Quaternion.RotateTowards(weapon.localRotation, Quaternion.identity, 400f * dt);

            float recover = overhead ? 0.75f : 0.55f;
            if (stateTime >= recover)
            {
                attackCooldown = t.enemyAttackCooldown;
                Current = State.Chase;
                stateTime = 0f;
                ApplyVisualState();
            }
        }

        private void FaceAngle(Vector3 to, float dt, float degPerSecond)
        {
            if (to.sqrMagnitude < 0.0001f)
                return;
            Quaternion want = Quaternion.LookRotation(to);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, want, degPerSecond * dt);
        }

        private void ApplyMotion(Vector3 horizontal, float dt)
        {
            if (cc == null || !cc.enabled)
                return;
            if (cc.isGrounded && verticalSpeed < 0f)
                verticalSpeed = -2f;
            verticalSpeed -= t.gravity * dt;
            cc.Move((horizontal + Vector3.up * verticalSpeed) * dt);
        }

        private void ApplyVisualState()
        {
            if (shield != null)
            {
                // 举盾：竖在身前；开盾：倒向一侧
                bool up = shieldUp && shieldOpenTimer <= 0f;
                shield.localRotation = Quaternion.Euler(0f, 0f, up ? 0f : 78f);
                shield.localPosition = new Vector3(0.52f, up ? 1.15f : 0.75f, 0.34f);
            }
            if (Entity != null && Entity.dead && bodyRoot != null)
                bodyRoot.localRotation = Quaternion.Euler(0f, 0f, 88f);
        }
    }
}
