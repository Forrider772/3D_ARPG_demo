using UnityEngine;

namespace P0
{
    /// <summary>
    /// P0 场景的搭建与总控。整个战斗沙盒（18m×18m 房间、玩家、盾卫、神龛、相机）
    /// 都在运行时由这个脚本生成，所以不需要手摆任何东西：
    /// 新建空场景 → 挂上 P0Bootstrap → Play。
    /// </summary>
    public sealed class P0Bootstrap : MonoBehaviour
    {
        public Tuning t = new Tuning();

        [Header("房间")]
        public float roomSize = 18f;
        public float wallHeight = 3.4f;

        [Header("引用（自动生成，可手动替换）")]
        public PlayerActor player;
        public GuardEnemy enemy;
        public P0CameraRig rig;
        public P0Shrine shrine;
        public P0Hud hud;

        public bool built;

        private void Awake()
        {
            if (!built)
                Build();
        }

        private void Start()
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            P0Notifier.Show("P0：轻击 / 重击开盾 / 格挡烧能 / 闪避免费 / F1 调参", 6f);
        }

        private void Build()
        {
            built = true;

            // 反馈系统要最先存在，其它组件会立刻用到它
            P0Feedback feedback = gameObject.GetComponent<P0Feedback>();
            if (feedback == null)
                feedback = gameObject.AddComponent<P0Feedback>();

            BuildArena();
            BuildPlayer();
            BuildEnemy();
            BuildShrine();
            BuildCamera();
            BuildHud();

            // 数值同步：Tuning 变化后 maxHp / maxEnergy 跟着走
            player.entity.SetMaxHp(t.playerMaxHp, true);
            enemy.Entity.SetMaxHp(t.enemyMaxHp, true);
            player.energy.SetTuning(t);
            player.energy.Refill();
        }

        // ------------------------------------------------------------------ 场景
        private void BuildArena()
        {
            var root = new GameObject("Arena").transform;
            root.SetParent(transform, false);

            float half = roomSize * 0.5f;

            Prim.Box("Floor", root, new Vector3(0f, -0.2f, 0f), new Vector3(roomSize, 0.4f, roomSize), Palette.Floor);

            const float thickness = 0.5f;
            Prim.Box("Wall N", root, new Vector3(0f, wallHeight * 0.5f, half), new Vector3(roomSize, wallHeight, thickness), Palette.Wall);
            Prim.Box("Wall S", root, new Vector3(0f, wallHeight * 0.5f, -half), new Vector3(roomSize, wallHeight, thickness), Palette.Wall);
            Prim.Box("Wall E", root, new Vector3(half, wallHeight * 0.5f, 0f), new Vector3(thickness, wallHeight, roomSize), Palette.Wall);
            Prim.Box("Wall W", root, new Vector3(-half, wallHeight * 0.5f, 0f), new Vector3(thickness, wallHeight, roomSize), Palette.Wall);

            // 柱子：专门用来测"相机贴墙/绕柱"是否可用（文档 18.1 第 4 条）
            float p = 5.2f;
            Vector3[] pillars =
            {
                new Vector3(-p, wallHeight * 0.5f, -p), new Vector3(p, wallHeight * 0.5f, -p),
                new Vector3(-p, wallHeight * 0.5f, p), new Vector3(p, wallHeight * 0.5f, p)
            };
            foreach (Vector3 pos in pillars)
                Prim.Cylinder("Pillar", root, pos, new Vector3(1.2f, wallHeight * 0.5f, 1.2f), Palette.Pillar);

            var lightGo = new GameObject("Directional Light");
            lightGo.transform.SetParent(root, false);
            lightGo.transform.rotation = Quaternion.Euler(48f, -34f, 0f);
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.05f;
            light.shadows = LightShadows.Soft;

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.42f, 0.42f, 0.46f);
        }

        private void BuildPlayer()
        {
            var go = new GameObject("Player");
            go.transform.SetParent(transform, false);
            go.transform.position = new Vector3(0f, 0.12f, -5f);

            var cc = go.AddComponent<CharacterController>();
            cc.height = 1.76f;
            cc.radius = 0.34f;
            cc.center = new Vector3(0f, 0.88f, 0f);
            cc.slopeLimit = 49f;
            cc.stepOffset = 0.3f;

            var entity = go.AddComponent<CombatEntity>();
            entity.team = Team.Player;
            entity.maxHp = t.playerMaxHp;

            var energy = go.AddComponent<P0Energy>();

            // 身体
            Prim.Capsule("Body", go.transform, new Vector3(0f, 0.9f, 0f),
                         new Vector3(0.68f, 0.86f, 0.68f), Palette.Player);
            // 朝向标记（第三人称下必须能看出角色正面）
            Prim.Box("Face", go.transform, new Vector3(0f, 1.5f, 0.28f),
                     new Vector3(0.22f, 0.12f, 0.18f), new Color(0.95f, 0.95f, 0.95f), collider: false);

            // 武器（挂在 pivot 上，挥击靠转 pivot）
            var pivotGo = new GameObject("Weapon");
            pivotGo.transform.SetParent(go.transform, false);
            pivotGo.transform.localPosition = new Vector3(0.42f, 1.05f, 0.12f);
            Prim.Box("Blade", pivotGo.transform, new Vector3(0f, 0f, 0.55f),
                     new Vector3(0.09f, 0.09f, 1.15f), Palette.Weapon, collider: false);

            // 挥击弧线
            var arcGo = new GameObject("SwingArc");
            arcGo.transform.SetParent(go.transform, false);
            arcGo.transform.localPosition = Vector3.zero;
            var arc = arcGo.AddComponent<ArcVisual>();
            arc.Hide();

            player = go.AddComponent<PlayerActor>();
            player.Setup(t, energy, null, entity);
            player.weapon = pivotGo.transform;
            player.swingArc = arc;

            // 身体是后加的，受击闪白要重新收集渲染器
            entity.CacheRenderers();
        }

        private void BuildEnemy()
        {
            var go = new GameObject("Shield Guard");
            go.transform.SetParent(transform, false);
            go.transform.position = new Vector3(0f, 0.12f, 4.5f);
            go.transform.rotation = Quaternion.Euler(0f, 180f, 0f);

            var cc = go.AddComponent<CharacterController>();
            cc.height = 1.9f;
            cc.radius = 0.42f;
            cc.center = new Vector3(0f, 0.95f, 0f);

            var entity = go.AddComponent<CombatEntity>();
            entity.team = Team.Enemy;
            entity.maxHp = t.enemyMaxHp;

            var body = Prim.Capsule("Body", go.transform, new Vector3(0f, 0.95f, 0f),
                                    new Vector3(0.82f, 0.92f, 0.82f), Palette.Enemy);
            Prim.Box("Face", go.transform, new Vector3(0f, 1.6f, 0.3f),
                     new Vector3(0.22f, 0.12f, 0.18f), new Color(0.15f, 0.1f, 0.1f), collider: false);

            var shield = Prim.Box("Shield", go.transform, new Vector3(0.52f, 1.15f, 0.34f),
                                  new Vector3(0.9f, 1.15f, 0.1f), Palette.Shield, collider: false);

            var weaponPivot = new GameObject("Weapon");
            weaponPivot.transform.SetParent(go.transform, false);
            weaponPivot.transform.localPosition = new Vector3(-0.45f, 1.05f, 0.1f);
            Prim.Box("Blade", weaponPivot.transform, new Vector3(0f, 0f, 0.6f),
                     new Vector3(0.1f, 0.1f, 1.25f), new Color(0.6f, 0.6f, 0.62f), collider: false);

            var teleGo = new GameObject("Telegraph");
            teleGo.transform.SetParent(go.transform, false);
            var arc = teleGo.AddComponent<ArcVisual>();
            arc.Hide();

            enemy = go.AddComponent<GuardEnemy>();
            enemy.Entity = entity;
            enemy.telegraph = arc;
            enemy.shield = shield.transform;
            enemy.weapon = weaponPivot.transform;
            enemy.SetBody(body.transform);
            enemy.Setup(t, player);
            enemy.Entity.CacheRenderers();
        }

        private void BuildShrine()
        {
            var go = new GameObject("Shrine");
            go.transform.SetParent(transform, false);
            go.transform.position = new Vector3(0f, 0f, -7.2f);
            go.transform.rotation = Quaternion.Euler(0f, 0f, 0f);

            Prim.Cylinder("Base", go.transform, new Vector3(0f, 0.35f, 0f),
                          new Vector3(1.1f, 0.35f, 1.1f), new Color(0.35f, 0.32f, 0.28f));
            Prim.Cylinder("Flame", go.transform, new Vector3(0f, 1.15f, 0f),
                          new Vector3(0.35f, 0.3f, 0.35f), Palette.Shrine, collider: false);

            var lightGo = new GameObject("Shrine Light");
            lightGo.transform.SetParent(go.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 1.4f, 0f);
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.72f, 0.35f);
            light.range = 7f;
            light.intensity = 1.6f;

            shrine = go.AddComponent<P0Shrine>();
            shrine.t = t;
            shrine.enemy = enemy;
            shrine.enemySpawnPosition = new Vector3(0f, 0.12f, 4.5f);
            shrine.enemySpawnRotation = Quaternion.Euler(0f, 180f, 0f);
        }

        private void BuildCamera()
        {
            var go = new GameObject("P0 Camera Rig");
            go.transform.SetParent(transform, false);
            go.transform.position = new Vector3(0f, 1.5f, -5f);

            var camGo = new GameObject("P0 Camera");
            camGo.transform.SetParent(go.transform, false);
            var cam = camGo.AddComponent<Camera>();
            camGo.AddComponent<AudioListener>();
            camGo.tag = "MainCamera";

            rig = go.AddComponent<P0CameraRig>();
            rig.Setup(t, player.transform);
            player.rig = rig;
        }

        private void BuildHud()
        {
            hud = gameObject.GetComponent<P0Hud>();
            if (hud == null)
                hud = gameObject.AddComponent<P0Hud>();
            hud.t = t;
            hud.player = player;
            hud.enemy = enemy;
            hud.rig = rig;
            hud.bootstrap = this;
        }

        // ------------------------------------------------------------------ 输入与总控
        private void Update()
        {
            // 调参面板改动的 maxHp 要跟着同步
            if (player != null && !Mathf.Approximately(player.entity.maxHp, t.playerMaxHp))
                player.entity.SetMaxHp(t.playerMaxHp, false);
            if (enemy != null && !Mathf.Approximately(enemy.Entity.maxHp, t.enemyMaxHp))
                enemy.Entity.SetMaxHp(t.enemyMaxHp, enemy.Entity.hp >= enemy.Entity.maxHp);

            if (Input.GetKeyDown(KeyCode.Escape))
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                return;
            }

            if (Input.GetKeyDown(KeyCode.F1))
            {
                if (hud != null)
                {
                    hud.ShowTuning = !hud.ShowTuning;
                    SetCursor(!hud.ShowTuning);
                }
            }
            if (Input.GetKeyDown(KeyCode.F2) && hud != null)
                hud.ShowDebug = !hud.ShowDebug;

            if (Input.GetKeyDown(KeyCode.R))
                ResetRoom();

            if (Cursor.lockState != CursorLockMode.Locked)
            {
                if (Input.GetMouseButtonDown(0) && (hud == null || !hud.ShowTuning))
                    SetCursor(true);
                return;
            }

            if (Input.GetKeyDown(KeyCode.Tab) && rig != null)
                rig.ToggleLock();
        }

        private static void SetCursor(bool captured)
        {
            Cursor.lockState = captured ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !captured;
            if (captured)
                P0CursorGate.SuppressNextFrame();
        }

        public void ResetRoom()
        {
            if (player == null)
                return;
            Vector3 spawn = shrine != null ? shrine.ArrivalPoint() : new Vector3(0f, 0.12f, -5f);
            player.ResetTo(spawn);
            if (enemy != null)
                enemy.ResetTo(new Vector3(0f, 0.12f, 4.5f), Quaternion.Euler(0f, 180f, 0f));
            if (rig != null)
                rig.ReleaseLock();
        }

        private void OnDisable()
        {
            Time.timeScale = 1f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }
}
