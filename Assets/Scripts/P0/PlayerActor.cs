using UnityEngine;

namespace P0
{
    /// <summary>
    /// 盾战玩家。P0 的全部输入与状态机都在这里：
    /// 轻击三连 / 重击 / 格挡（耗能、0 能量锁格挡）/ 闪避（免费）/ 处决 / 药水 / 占位技能。
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class PlayerActor : MonoBehaviour
    {
        public enum State { Idle, Block, Attack, Dodge, Execute, Cast, Potion, Stagger, Dead }

        public Tuning t;
        public P0Energy energy;
        public P0CameraRig rig;
        public CombatEntity entity;
        public ArcVisual swingArc;
        public Transform weapon;

        public State Current { get; private set; }
        public bool IsBlocking => Current == State.Block && energy != null && !energy.IsEmpty;
        public int Potions { get; private set; }
        public float FlameTime { get; private set; }
        public float GcdTimer { get; private set; }
        public int ComboIndex { get; private set; }
        public bool FlameActive => FlameTime > 0f;
        public string LastAction { get; private set; } = "";
        public bool CanBlock => energy != null && !energy.IsEmpty;

        public bool Invulnerable =>
            entity.invulnerable ||
            (Current == State.Dodge && dodgeTimer >= t.dodgeIframeStart && dodgeTimer <= t.dodgeIframeEnd);

        private CharacterController cc;
        private AttackDef def;
        private float stateTime;
        private float dodgeTimer;
        private float dodgeCooldown;
        private Vector3 dodgeDir;
        private bool swingResolved;
        private bool queuedLight;
        private bool queuedHeavy;
        private float verticalSpeed;
        private GuardEnemy executeTarget;
        private float executeTimer;
        private bool executeDamageDone;
        private float castTimer;
        private float potionTimer;
        private float staggerTimer;
        private P0Shrine shrine;
        private bool blockingHeld;

        private void Awake()
        {
            cc = GetComponent<CharacterController>();
            if (t == null) t = new Tuning();
            if (entity == null) entity = GetComponent<CombatEntity>();
            if (energy == null) energy = GetComponent<P0Energy>();
            Potions = t.potionCharges;
        }

        public void Setup(Tuning tuning, P0Energy energyPool, P0CameraRig cameraRig, CombatEntity combat)
        {
            t = tuning;
            energy = energyPool;
            rig = cameraRig;
            entity = combat;
            CacheWeapon();
        }

        private void Start()
        {
            shrine = FindObjectOfType<P0Shrine>();
            CacheWeapon();
        }

        private void CacheWeapon()
        {
            if (weapon == null)
            {
                Transform found = transform.Find("Weapon");
                if (found != null)
                    weapon = found;
            }
            if (swingArc == null)
            {
                Transform arc = transform.Find("SwingArc");
                if (arc != null)
                    swingArc = arc.GetComponent<ArcVisual>();
            }
        }

        /// <summary>回到神龛 / 重开房间时的完整复位。</summary>
        public void ResetTo(Vector3 position)
        {
            cc.enabled = false;
            transform.position = position;
            transform.rotation = Quaternion.identity;
            cc.enabled = true;
            verticalSpeed = 0f;
            Current = State.Idle;
            stateTime = 0f;
            dodgeTimer = 0f;
            executeTarget = null;
            FlameTime = 0f;
            GcdTimer = 0f;
            ComboIndex = 0;
            Potions = t.potionCharges;
            entity.RestoreFull();
            energy.Refill();
            if (rig != null)
            {
                rig.ReleaseLock();
                rig.ResetView();
            }
            if (swingArc != null)
                swingArc.Hide();
            P0Notifier.Show("神龛：HP / 能量 / 药水已补满", 2.5f);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (t == null)
                return;

            if (GcdTimer > 0f) GcdTimer -= dt;
            if (dodgeCooldown > 0f) dodgeCooldown -= dt;
            if (FlameTime > 0f) FlameTime -= dt;

            if (Current == State.Dead)
                return;

            switch (Current)
            {
                case State.Stagger: TickStagger(dt); return;
                case State.Dodge: TickDodge(dt); return;
                case State.Attack: TickAttack(dt); return;
                case State.Execute: TickExecute(dt); return;
                case State.Cast: TickCast(dt); return;
                case State.Potion: TickPotion(dt); return;
            }

            TickFree(dt);
        }

        // ---------------------------------------------------------------- 自由移动
        private void TickFree(float dt)
        {
            if (Cursor.lockState != CursorLockMode.Locked)
            {
                Current = State.Idle;
                ApplyMotion(Vector3.zero, dt);
                return;
            }

            // 刚点回画面那一帧的点击不算攻击
            if (P0CursorGate.BlockedNow)
            {
                Current = State.Idle;
                ApplyMotion(Vector3.zero, dt);
                return;
            }

            blockingHeld = Input.GetMouseButton(1) && Cursor.lockState == CursorLockMode.Locked;
            Current = blockingHeld && CanBlock ? State.Block : State.Idle;

            Vector3 input = new Vector3(Input.GetAxisRaw("Horizontal"), 0f, Input.GetAxisRaw("Vertical"));
            Vector3 wish = Quaternion.Euler(0f, rig != null ? rig.Yaw : transform.eulerAngles.y, 0f)
                           * Vector3.ClampMagnitude(input, 1f);
            float speed = Current == State.Block ? t.blockMoveSpeed : t.moveSpeed;
            ApplyMotion(wish * speed, dt);

            if (blockingHeld && !CanBlock && Input.GetMouseButtonDown(1))
            {
                P0Feedback.Instance.Play("noenergy", 0.7f);
                P0Notifier.Show("能量为 0：无法格挡，只能闪避或走位", 2f);
            }

            if (Input.GetKeyDown(KeyCode.Space) && dodgeCooldown <= 0f)
            {
                StartDodge(input);
                return;
            }

            if (Input.GetMouseButtonDown(0))
            {
                if (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift))
                    StartAttack(t.heavy, 0);
                else
                    StartAttack(t.LightAt(0), 0);
                return;
            }

            if (Input.GetKeyDown(KeyCode.Alpha1))
                TryCastSkill();

            if (Input.GetKeyDown(KeyCode.Alpha4))
                TryPotion();

            if (Input.GetKeyDown(KeyCode.E))
                TryInteract();
        }

        private void ApplyMotion(Vector3 horizontal, float dt)
        {
            if (cc.isGrounded && verticalSpeed < 0f)
                verticalSpeed = -2f;
            verticalSpeed -= t.gravity * dt;
            Vector3 motion = horizontal + Vector3.up * verticalSpeed;
            cc.Move(motion * dt);
        }

        // ---------------------------------------------------------------- 攻击
        private void StartAttack(AttackDef attack, int combo)
        {
            def = attack;
            ComboIndex = combo;
            Current = State.Attack;
            stateTime = 0f;
            swingResolved = false;
            queuedLight = false;
            queuedHeavy = false;
            energy.MarkCombat();
            P0Feedback.Instance.Play("swing", 0.5f);
        }

        private void TickAttack(float dt)
        {
            stateTime += dt;
            ApplyMotion(Vector3.zero, dt);

            float activeStart = def.windup;
            if (!swingResolved && stateTime >= activeStart)
            {
                swingResolved = true;
                ResolveSwing();
            }

            // 输入缓冲：判定帧之后按 LMB 可以直接接下一段
            if (stateTime > activeStart + def.active * 0.5f)
            {
                if (Input.GetMouseButtonDown(0))
                    queuedLight = true;
                if (Input.GetMouseButtonDown(1))
                    queuedHeavy = true;
            }

            AnimateWeapon(stateTime);

            if (stateTime < def.windup + def.active + def.recover)
                return;

            if (queuedLight && ComboIndex < 2)
            {
                StartAttack(t.LightAt(ComboIndex + 1), ComboIndex + 1);
                return;
            }
            if (queuedHeavy)
            {
                StartAttack(t.heavy, 0);
                return;
            }
            Current = State.Idle;
            stateTime = 0f;
        }

        private void ResolveSwing()
        {
            if (swingArc != null)
                swingArc.Show(def.reach, def.arc, Palette.SwingArc, 0.12f);

            bool empowered = FlameActive;
            float damageMul = empowered ? t.flameDamageMul : 1f;
            float poiseMul = empowered ? t.flamePoiseMul : 1f;
            float pierce = empowered ? t.flameShieldPierce : 0f;

            float bestEnergy = 0f;
            HitResult best = HitResult.Miss;
            bool anyHit = false;

            foreach (GuardEnemy enemy in FindObjectsOfType<GuardEnemy>())
            {
                if (enemy == null || enemy.Entity == null || enemy.Entity.dead)
                    continue;
                Vector3 delta = enemy.transform.position - transform.position;
                delta.y = 0f;
                float dist = delta.magnitude;
                if (dist > def.reach + 0.45f)
                    continue;
                if (dist > 0.01f && Vector3.Angle(transform.forward, delta) > def.arc * 0.5f)
                    continue;

                HitResult r = enemy.ReceiveAttack(def, transform.position, damageMul, poiseMul, pierce);
                if (!r.hit)
                    continue;
                anyHit = true;
                // 一次挥击命中多人只结算一次回能
                if (r.energy > bestEnergy)
                {
                    bestEnergy = r.energy;
                    best = r;
                }
            }

            if (!anyHit)
                return;

            if (bestEnergy > 0f)
                energy.Gain(bestEnergy);

            energy.MarkCombat();
            if (best.shielded)
                P0Feedback.Instance?.Play("shield", 0.8f);
            else
                P0Feedback.Instance?.Play("hit", 0.9f);

            P0Feedback.Instance?.HitStop(t.hitStopMs, t.hitStopScale);
            P0Feedback.Instance?.Shake(best.shielded ? 0.5f : 1f, t.shakeAmp);

            if (best.killed)
                energy.Gain(t.killEnergy);
        }

        private void AnimateWeapon(float time)
        {
            if (weapon == null)
                return;
            float w = Mathf.Max(0.01f, def.windup);
            float a = Mathf.Max(0.01f, def.active);
            float angle;
            if (time < w)
            {
                angle = Mathf.Lerp(0f, -80f, time / w);          // 抬手蓄力
            }
            else if (time < w + a)
            {
                angle = Mathf.Lerp(-80f, 70f, (time - w) / a);    // 挥出
            }
            else
            {
                float r = Mathf.Clamp01((time - w - a) / Mathf.Max(0.01f, def.recover));
                angle = Mathf.Lerp(70f, 0f, r);
            }
            weapon.localRotation = Quaternion.Euler(0f, angle * 0.6f, angle);
        }

        // ---------------------------------------------------------------- 闪避
        private void StartDodge(Vector3 input)
        {
            Vector3 dir = input.sqrMagnitude > 0.01f
                ? Quaternion.Euler(0f, rig != null ? rig.Yaw : transform.eulerAngles.y, 0f) * Vector3.ClampMagnitude(input, 1f)
                : -transform.forward;
            dodgeDir = dir.normalized;
            dodgeTimer = 0f;
            Current = State.Dodge;
            entity.invulnerable = false;
            P0Feedback.Instance.Play("swing", 0.35f);
        }

        private void TickDodge(float dt)
        {
            dodgeTimer += dt;
            float p = Mathf.Clamp01(dodgeTimer / t.dodgeDuration);
            float step = t.dodgeDistance * (2f * (1f - p)) * (dt / t.dodgeDuration);
            ApplyMotion(dodgeDir * (step / Mathf.Max(dt, 0.0001f)), dt);

            if (dodgeTimer >= t.dodgeDuration)
            {
                Current = State.Idle;
                dodgeCooldown = t.dodgeCooldown;
                stateTime = 0f;
            }
        }

        // ---------------------------------------------------------------- 处决
        private void TryInteract()
        {
            GuardEnemy target = FindExecutable();
            if (target != null)
            {
                StartExecute(target);
                return;
            }
            if (shrine == null)
                shrine = FindObjectOfType<P0Shrine>();
            if (shrine != null && shrine.InRange(transform.position))
            {
                shrine.Use(this);
                return;
            }
            P0Notifier.Show("附近没有可处决的敌人或神龛", 1.5f);
        }

        private GuardEnemy FindExecutable()
        {
            GuardEnemy best = null;
            float bestDist = t.executeRange;
            foreach (GuardEnemy e in FindObjectsOfType<GuardEnemy>())
            {
                if (e == null || e.Entity == null || e.Entity.dead || !e.Executable)
                    continue;
                float d = Vector3.Distance(transform.position, e.transform.position);
                if (d <= bestDist)
                {
                    bestDist = d;
                    best = e;
                }
            }
            return best;
        }

        private void StartExecute(GuardEnemy target)
        {
            executeTarget = target;
            executeTimer = 0f;
            executeDamageDone = false;
            Current = State.Execute;
            entity.invulnerable = true;
            Vector3 dir = (target.transform.position - transform.position);
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.001f)
                transform.rotation = Quaternion.LookRotation(dir);
            P0Notifier.Show("处决", 1.5f);
        }

        private void TickExecute(float dt)
        {
            executeTimer += dt;
            if (executeTarget != null)
            {
                Vector3 dir = (executeTarget.transform.position - transform.position);
                dir.y = 0f;
                if (dir.sqrMagnitude > 0.001f)
                    transform.rotation = Quaternion.LookRotation(dir);
            }

            if (!executeDamageDone && executeTimer >= t.executeDuration * 0.45f)
            {
                executeDamageDone = true;
                if (executeTarget != null && !executeTarget.Entity.dead)
                {
                    bool killed = executeTarget.Entity.ApplyDamage(t.executeDamage);
                    energy.Gain(t.executeEnergy);
                    if (killed)
                        energy.Gain(t.killEnergy);
                    P0Feedback.Instance.Play("execute", 1f);
                    P0Feedback.Instance.HitStop(90f, t.hitStopScale);
                    P0Feedback.Instance.Shake(1.2f, t.shakeAmp * 1.5f);
                }
            }

            if (executeTimer >= t.executeDuration)
            {
                entity.invulnerable = false;
                executeTarget = null;
                Current = State.Idle;
                stateTime = 0f;
            }
        }

        // ---------------------------------------------------------------- 占位技能：焰击
        private void TryCastSkill()
        {
            if (GcdTimer > 0f)
            {
                P0Notifier.Show("GCD 中（0.8s）", 1f);
                return;
            }
            if (!energy.TrySpend(t.skillCost))
            {
                P0Feedback.Instance.Play("noenergy", 0.8f);
                P0Notifier.Show("能量不足：" + t.skillCost + " 需要", 1.5f);
                return;
            }
            Current = State.Cast;
            castTimer = 0f;
            stateTime = 0f;
            LastAction = "焰击";
            P0Notifier.Show("焰击：施法中（站桩，可被打断）", 1f);
            P0Feedback.Instance.Play("flame", 0.6f);
        }

        private void TickCast(float dt)
        {
            castTimer += dt;
            ApplyMotion(Vector3.zero, dt);
            if (castTimer >= t.skillCast)
            {
                FlameTime = t.flameDuration;
                GcdTimer = t.gcd;
                Current = State.Idle;
                P0Notifier.Show("焰击生效：6s 内伤害 +40% / 削韧 +50% / 穿盾 50%", 3f);
            }
        }

        private void InterruptCast()
        {
            energy.Gain(t.skillCost * 0.5f);      // 打断返还 50%
            GcdTimer = t.gcd;
            Current = State.Stagger;
            staggerTimer = 0.25f;
            P0Notifier.Show("施法被打断，返还一半能量", 1.5f);
        }

        // ---------------------------------------------------------------- 药水
        private void TryPotion()
        {
            if (Potions <= 0)
            {
                P0Notifier.Show("药水用完了（神龛补充）", 1.5f);
                return;
            }
            if (entity.hp >= entity.maxHp)
            {
                P0Notifier.Show("HP 已满", 1f);
                return;
            }
            Current = State.Potion;
            potionTimer = 0f;
            Potions--;
        }

        private void TickPotion(float dt)
        {
            potionTimer += dt;
            ApplyMotion(Vector3.zero, dt);
            if (potionTimer >= t.potionDuration)
            {
                entity.Heal(t.potionHeal);
                Current = State.Idle;
                P0Notifier.Show("恢复 " + t.potionHeal + " HP", 1.5f);
            }
        }

        private void TickStagger(float dt)
        {
            staggerTimer -= dt;
            ApplyMotion(Vector3.zero, dt);
            if (staggerTimer <= 0f)
            {
                Current = State.Idle;
                stateTime = 0f;
            }
        }

        // ---------------------------------------------------------------- 受击（格挡耗能的核心）
        public void ReceiveAttack(float rawDamage, Vector3 point, Vector3 from)
        {
            if (Current == State.Dead || entity.dead)
                return;

            energy.MarkCombat();

            if (Invulnerable)
            {
                P0Notifier.Show("闪避：无敌帧躲过", 0.8f);
                return;
            }

            if (Current == State.Cast)
            {
                InterruptCast();
                rawDamage *= 0.5f;
            }

            if (IsBlocking)
            {
                float cost = t.BlockCost(rawDamage);
                if (energy.Value + 0.01f >= cost)
                {
                    energy.Drain(cost);
                    entity.ApplyDamage(rawDamage * (1f - t.blockDamageReduction));
                    P0Feedback.Instance.Play("block", 1f);
                    P0Feedback.Instance.Shake(0.7f, t.shakeAmp);
                    P0Feedback.Instance.HitStop(t.hitStopMs * 0.7f, t.hitStopScale);
                    P0Notifier.Show("格挡成功：-" + Mathf.RoundToInt(cost) + " 能量", 1.2f);
                }
                else
                {
                    // 能量不足：破防
                    energy.Drain(energy.Value);
                    entity.ApplyDamage(rawDamage * t.guardBreakDamage);
                    P0Feedback.Instance.Play("break", 1f);
                    P0Feedback.Instance.Shake(1.1f, t.shakeAmp * 1.4f);
                    EnterStagger(t.guardBreakStagger);
                    P0Notifier.Show("破防！能量归零，硬直 " + t.guardBreakStagger.ToString("0.0") + "s", 2f);
                }
            }
            else
            {
                entity.ApplyDamage(rawDamage);
                P0Feedback.Instance.Play("hit", 1f);
                P0Feedback.Instance.Shake(0.9f, t.shakeAmp);
            }

            if (entity.dead)
                Die();
        }

        public void EnterStagger(float seconds)
        {
            Current = State.Stagger;
            staggerTimer = seconds;
            stateTime = 0f;
        }

        private void Die()
        {
            Current = State.Dead;
            entity.invulnerable = false;
            P0Feedback.Instance.Play("death", 1f);
            P0Notifier.Show("你死了 —— 按 R 回神龛", 10f);
        }

        public void ReviveAt(Vector3 position) => ResetTo(position);

        public bool ConsumePotionCharge()
        {
            if (Potions <= 0)
                return false;
            Potions--;
            return true;
        }
    }
}
