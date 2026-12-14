using UnityEngine;

namespace P0
{
    /// <summary>屏幕底部的一行提示（格挡扣能 / 破防 / 处决窗口之类）。</summary>
    public static class P0Notifier
    {
        private static string text = "";
        private static float until;

        public static void Show(string message, float seconds = 2f)
        {
            text = message;
            until = Time.unscaledTime + seconds;
        }

        public static string Current => Time.unscaledTime < until ? text : "";
    }

    /// <summary>
    /// 刚点击画面重新捕获鼠标的那一帧，不要把这一下点击当成攻击。
    /// </summary>
    public static class P0CursorGate
    {
        private static int suppressFrame = -1;

        public static void SuppressNextFrame() => suppressFrame = Time.frameCount + 1;

        public static bool BlockedNow => Time.frameCount <= suppressFrame;
    }

    /// <summary>
    /// P0 的全部 HUD（OnGUI，无 uGUI 依赖）：
    /// HP / 能量（带技能耗能刻度）/ 格挡状态 / 技能状态 / 敌人削韧条 / F1 调参面板 / F2 调试信息。
    /// </summary>
    public sealed class P0Hud : MonoBehaviour
    {
        public Tuning t;
        public PlayerActor player;
        public GuardEnemy enemy;
        public P0CameraRig rig;
        public P0Bootstrap bootstrap;

        public bool ShowTuning;
        public bool ShowDebug;

        private GUIStyle label;
        private GUIStyle small;
        private GUIStyle big;
        private GUIStyle center;
        private Texture2D white;
        private Font font;
        private float fps;

        private void Awake()
        {
            white = new Texture2D(1, 1);
            white.SetPixel(0, 0, Color.white);
            white.Apply();
            font = Font.CreateDynamicFontFromOSFont(
                new[] { "Microsoft YaHei", "PingFang SC", "Noto Sans CJK SC", "SimHei", "Arial" }, 16);
        }

        private void EnsureStyles()
        {
            if (label != null)
                return;
            label = new GUIStyle(GUI.skin.label) { fontSize = 15 };
            small = new GUIStyle(GUI.skin.label) { fontSize = 12 };
            big = new GUIStyle(GUI.skin.label)
            {
                fontSize = 30, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter
            };
            center = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 15 };
            if (font != null)
            {
                label.font = font;
                small.font = font;
                big.font = font;
                center.font = font;
            }
            label.normal.textColor = Color.white;
            small.normal.textColor = new Color(0.85f, 0.85f, 0.85f);
            big.normal.textColor = Color.white;
            center.normal.textColor = Color.white;
        }

        private void Update()
        {
            fps = Mathf.Lerp(fps, 1f / Mathf.Max(0.0001f, Time.unscaledDeltaTime), 0.1f);
        }

        private void Bar(Rect r, float ratio, Color fill, Color background)
        {
            GUI.color = background;
            GUI.DrawTexture(r, white);
            GUI.color = fill;
            GUI.DrawTexture(new Rect(r.x, r.y, r.width * Mathf.Clamp01(ratio), r.height), white);
            GUI.color = Color.white;
        }

        private void OnGUI()
        {
            if (t == null)
                return;
            EnsureStyles();

            DrawVitals();
            DrawSkill();
            DrawEnemyPoise();
            DrawPrompts();
            DrawCrosshair();
            DrawDeath();

            if (ShowTuning)
                DrawTuningPanel();
            if (ShowDebug)
                DrawDebugPanel();
        }

        private void DrawVitals()
        {
            float x = 24f;
            float y = Screen.height - 118f;
            float w = 320f;

            // HP
            GUI.Label(new Rect(x, y - 20f, 120f, 20f),
                      "HP  " + Mathf.CeilToInt(player.entity.hp) + " / " + Mathf.CeilToInt(player.entity.maxHp), small);
            Bar(new Rect(x, y, w, 16f), player.entity.hp / Mathf.Max(1f, player.entity.maxHp),
                new Color(0.82f, 0.28f, 0.25f), new Color(0.1f, 0.08f, 0.08f, 0.85f));

            // 能量
            P0Energy e = player.energy;
            float energyY = y + 26f;
            bool full = e.Value >= t.energyMax - 0.5f;
            GUI.Label(new Rect(x, energyY - 20f, 300f, 20f),
                      "圣火能量  " + Mathf.CeilToInt(e.Value) + " / " + Mathf.CeilToInt(t.energyMax) +
                      (full ? "   [溢出浪费，花掉它]" : ""), small);
            Color energyFill = full ? new Color(1f, 0.92f, 0.55f) : new Color(0.95f, 0.68f, 0.24f);
            if (e.IsEmpty)
                energyFill = new Color(0.5f, 0.2f, 0.15f);
            Bar(new Rect(x, energyY, w, 18f), e.Ratio, energyFill, new Color(0.1f, 0.09f, 0.05f, 0.85f));

            // 技能耗能刻度
            float skillMark = x + w * Mathf.Clamp01(t.skillCost / Mathf.Max(1f, t.energyMax));
            GUI.color = new Color(1f, 1f, 1f, 0.65f);
            GUI.DrawTexture(new Rect(skillMark, energyY, 2f, 18f), white);
            GUI.color = Color.white;
            GUI.Label(new Rect(skillMark + 4f, energyY - 18f, 80f, 18f), "技能 " + Mathf.RoundToInt(t.skillCost), small);

            // 格挡状态
            string blockText;
            Color blockColor;
            if (player.IsBlocking)
            {
                blockText = "格挡中（被击中扣能量）";
                blockColor = new Color(0.55f, 0.85f, 0.55f);
            }
            else if (e.IsEmpty)
            {
                blockText = "无法防御（能量为 0）";
                blockColor = new Color(1f, 0.35f, 0.3f);
            }
            else
            {
                blockText = "可格挡（下一次抵挡约 " + Mathf.RoundToInt(t.BlockCost(14f)) + " 能量）";
                blockColor = new Color(0.85f, 0.85f, 0.8f);
            }
            Color prev = label.normal.textColor;
            label.normal.textColor = blockColor;
            GUI.Label(new Rect(x + w + 20f, y - 4f, 380f, 22f), blockText, label);
            label.normal.textColor = prev;

            // 药水
            GUI.Label(new Rect(x, y + 52f, 320f, 20f),
                      "药水 " + player.Potions + " / " + t.potionCharges + "   [4]      Tab 锁定      R 回神龛", small);
        }

        private void DrawSkill()
        {
            float x = Screen.width - 210f;
            float y = Screen.height - 118f;
            bool ready = !player.FlameActive || player.GcdTimer <= 0f;
            bool affordable = player.energy.Value >= t.skillCost;

            GUI.Box(new Rect(x, y, 180f, 74f), GUIContent.none);
            Color c = affordable ? Color.white : new Color(0.55f, 0.55f, 0.55f);
            Color prev = label.normal.textColor;
            label.normal.textColor = c;
            GUI.Label(new Rect(x + 10f, y + 6f, 170f, 24f), "[1] 焰击   " + Mathf.RoundToInt(t.skillCost) + " 能量", label);
            string state;
            if (player.Current == PlayerActor.State.Cast) state = "施法中…（站桩）";
            else if (player.GcdTimer > 0f) state = "GCD " + player.GcdTimer.ToString("0.0") + "s";
            else if (!affordable) state = "能量不足";
            else if (player.FlameActive) state = "生效中 " + player.FlameTime.ToString("0.0") + "s";
            else state = ready ? "就绪" : "";
            label.normal.textColor = c;
            GUI.Label(new Rect(x + 10f, y + 32f, 170f, 22f), state, small);
            label.normal.textColor = prev;
        }

        private void DrawEnemyPoise()
        {
            if (enemy == null || enemy.Entity == null || enemy.Entity.dead)
                return;
            if (rig == null || rig.cam == null)
                return;
            Vector3 world = enemy.transform.position + Vector3.up * 2.35f;
            Vector3 sp = rig.cam.WorldToScreenPoint(world);
            if (sp.z < 0f)
                return;
            var r = new Rect(sp.x - 70f, Screen.height - sp.y - 10f, 140f, 9f);
            Bar(r, enemy.Poise / Mathf.Max(1f, enemy.PoiseMax),
                enemy.Staggered ? new Color(1f, 0.85f, 0.3f) : new Color(0.75f, 0.55f, 0.95f),
                new Color(0f, 0f, 0f, 0.7f));

            string tag = enemy.Staggered ? "削韧归零 · 处决窗口" :
                         (enemy.ShieldUp ? "举盾（重击开盾）" : "盾牌敞开");
            Color prev = center.normal.textColor;
            center.normal.textColor = enemy.Staggered ? new Color(1f, 0.9f, 0.4f) : Color.white;
            GUI.Label(new Rect(sp.x - 110f, Screen.height - sp.y + 2f, 220f, 20f), tag, center);
            center.normal.textColor = prev;
        }

        private void DrawCrosshair()
        {
            if (Cursor.lockState != CursorLockMode.Locked)
            {
                GUI.Label(new Rect(Screen.width * 0.5f - 120f, Screen.height * 0.5f - 14f, 240f, 28f),
                          "点击画面进入游戏", center);
                return;
            }
            GUI.color = new Color(1f, 1f, 1f, 0.6f);
            GUI.DrawTexture(new Rect(Screen.width * 0.5f - 3f, Screen.height * 0.5f - 1f, 6f, 2f), white);
            GUI.DrawTexture(new Rect(Screen.width * 0.5f - 1f, Screen.height * 0.5f - 3f, 2f, 6f), white);
            GUI.color = Color.white;

            if (rig != null && rig.Locked)
            {
                Vector3 sp = rig.cam.WorldToScreenPoint(rig.LockTarget.Entity.Center);
                if (sp.z > 0f)
                    GUI.Label(new Rect(sp.x - 12f, Screen.height - sp.y - 42f, 24f, 24f), "◇", center);
            }
        }

        private void DrawPrompts()
        {
            string prompt = "";
            if (player.Current == PlayerActor.State.Dead)
                prompt = "你死了 —— 按 R 回神龛";
            else if (player.Current == PlayerActor.State.Stagger)
                prompt = "硬直中…";
            else if (enemy != null && enemy.Executable)
                prompt = "按 E 处决（削韧已归零）";

            string notice = P0Notifier.Current;
            if (!string.IsNullOrEmpty(notice))
            {
                GUI.Box(new Rect(Screen.width * 0.5f - 260f, Screen.height - 190f, 520f, 34f), GUIContent.none);
                GUI.Label(new Rect(Screen.width * 0.5f - 250f, Screen.height - 185f, 500f, 26f), notice, center);
            }
            if (!string.IsNullOrEmpty(prompt))
            {
                GUI.Box(new Rect(Screen.width * 0.5f - 200f, Screen.height * 0.62f, 400f, 32f), GUIContent.none);
                GUI.Label(new Rect(Screen.width * 0.5f - 190f, Screen.height * 0.62f + 5f, 380f, 24f), prompt, center);
            }
        }

        private void DrawDeath()
        {
            if (player.Current != PlayerActor.State.Dead)
                return;
            GUI.color = new Color(0f, 0f, 0f, 0.55f);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), white);
            GUI.color = Color.white;
            GUI.Label(new Rect(0f, Screen.height * 0.42f, Screen.width, 50f), "你死了", big);
            GUI.Label(new Rect(0f, Screen.height * 0.42f + 54f, Screen.width, 30f), "按 R 回神龛", center);
        }

        private void DrawDebugPanel()
        {
            float x = 24f;
            float y = 24f;
            GUI.Box(new Rect(x, y, 330f, 176f), GUIContent.none);
            GUI.Label(new Rect(x + 10f, y + 6f, 310f, 20f), "FPS " + Mathf.RoundToInt(fps) + "   F1 调参   F2 调试", small);
            GUI.Label(new Rect(x + 10f, y + 28f, 310f, 20f),
                      "玩家状态：" + player.Current + "   连段：" + player.ComboIndex, small);
            GUI.Label(new Rect(x + 10f, y + 50f, 310f, 20f),
                      "焰击：" + (player.FlameActive ? player.FlameTime.ToString("0.0") + "s" : "无") +
                      "   GCD：" + player.GcdTimer.ToString("0.0"), small);
            GUI.Label(new Rect(x + 10f, y + 72f, 310f, 20f),
                      "能量：" + player.energy.Value.ToString("0") +
                      "   战斗中：" + (player.energy.InCombat ? "是" : "否"), small);
            if (enemy != null)
            {
                GUI.Label(new Rect(x + 10f, y + 94f, 310f, 20f),
                          "盾卫：" + enemy.Current + "   盾：" + (enemy.ShieldUp ? "举着" : "敞开") +
                          "   盾压：" + (enemy.PoiseMax - enemy.Poise).ToString("0"), small);
                GUI.Label(new Rect(x + 10f, y + 116f, 310f, 20f),
                          "盾卫 HP " + Mathf.CeilToInt(enemy.Entity.hp) + " / " + Mathf.CeilToInt(enemy.Entity.maxHp) +
                          "   削韧 " + Mathf.CeilToInt(enemy.Poise) + " / " + Mathf.CeilToInt(enemy.PoiseMax), small);
            }
        }

        private void DrawTuningPanel()
        {
            var panel = new Rect(Screen.width - 372f, 24f, 348f, Screen.height - 48f);
            GUI.Box(panel, GUIContent.none);
            GUILayout.BeginArea(new Rect(panel.x + 8f, panel.y + 8f, panel.width - 16f, panel.height - 16f));
            GUILayout.Label("P0 调参面板（改动立刻生效）", label);

            if (GUILayout.Button("保存到磁盘 / 读取 / 重置本房间"))
            {
                t.SaveToDisk();
                P0Notifier.Show("已保存：" + Tuning.SavePath, 3f);
            }
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("读取"))
            {
                Tuning loaded = Tuning.LoadFromDisk();
                if (loaded != null)
                {
                    JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(loaded), t);
                    P0Notifier.Show("已读取调参表", 2f);
                }
            }
            if (GUILayout.Button("恢复默认"))
            {
                JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(Tuning.Defaults()), t);
                P0Notifier.Show("已恢复默认数值", 2f);
            }
            if (GUILayout.Button("重置房间"))
                bootstrap.ResetRoom();
            GUILayout.EndHorizontal();

            GUILayout.Space(6f);
            GUILayout.Label("— 玩家 —", small);
            t.playerMaxHp = Row("HP 上限", t.playerMaxHp, 40f, 300f);
            t.moveSpeed = Row("移速 m/s", t.moveSpeed, 1f, 8f);

            GUILayout.Space(6f);
            GUILayout.Label("— 圣火能量 —", small);
            t.energyMax = Row("能量上限", t.energyMax, 40f, 200f);
            t.energyRegenCombat = Row("战斗内回复 /s", t.energyRegenCombat, 0f, 20f);
            t.energyRegenOutOfCombat = Row("脱战回复 /s", t.energyRegenOutOfCombat, 0f, 30f);

            GUILayout.Space(6f);
            GUILayout.Label("— 格挡（核心验证项）—", small);
            t.blockDamageReduction = Row("格挡减伤", t.blockDamageReduction, 0f, 0.95f);
            t.blockCostPerDamage = Row("耗能 = 10 + 伤害 ×", t.blockCostPerDamage, 0f, 2f);
            t.blockCostMin = Row("最低耗能", t.blockCostMin, 0f, 50f);
            t.guardBreakStagger = Row("破防硬直 s", t.guardBreakStagger, 0f, 3f);

            GUILayout.Space(6f);
            GUILayout.Label("— 攻击 —", small);
            t.light1.damage = Row("轻击伤害", t.light1.damage, 0f, 60f);
            t.heavy.damage = Row("重击伤害", t.heavy.damage, 0f, 90f);
            t.heavy.windup = Row("重击前摇 s", t.heavy.windup, 0.2f, 1.6f);
            t.heavy.damageVsShield = Row("重击对盾伤害倍率", t.heavy.damageVsShield, 0f, 1f);

            GUILayout.Space(6f);
            GUILayout.Label("— 盾卫 —", small);
            t.enemyMaxHp = Row("盾卫 HP", t.enemyMaxHp, 30f, 400f);
            t.enemyPoise = Row("盾卫削韧", t.enemyPoise, 10f, 300f);
            t.enemyAttackCooldown = Row("出招间隔 s", t.enemyAttackCooldown, 0.2f, 5f);
            t.enemyBashDamage = Row("盾击伤害", t.enemyBashDamage, 0f, 60f);
            t.enemyOverheadDamage = Row("下劈伤害", t.enemyOverheadDamage, 0f, 80f);

            GUILayout.Space(6f);
            GUILayout.Label("— 焰击（占位技能）—", small);
            t.skillCost = Row("耗能", t.skillCost, 0f, 60f);
            t.flameDuration = Row("持续 s", t.flameDuration, 0f, 15f);
            t.flameDamageMul = Row("伤害倍率", t.flameDamageMul, 1f, 2.5f);

            GUILayout.Space(6f);
            GUILayout.Label("— 反馈 / 相机 —", small);
            t.hitStopMs = Row("顿帧 ms", t.hitStopMs, 0f, 160f);
            t.camDistance = Row("相机距离", t.camDistance, 1.5f, 7f);
            t.camMouseSensitivity = Row("鼠标灵敏度", t.camMouseSensitivity, 0.5f, 6f);

            GUILayout.Space(8f);
            if (GUILayout.Button("关闭面板（F1）"))
                ShowTuning = false;
            GUILayout.EndArea();
        }

        private float Row(string text, float value, float min, float max)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(text, small, GUILayout.Width(178f));
            float v = GUILayout.HorizontalSlider(value, min, max, GUILayout.Width(96f));
            GUILayout.Label(v.ToString("0.00"), small, GUILayout.Width(52f));
            GUILayout.EndHorizontal();
            return v;
        }
    }
}
