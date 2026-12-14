using UnityEngine;
using UnityEngine.Rendering;

namespace P0
{
    /// <summary>白盒构件工厂：P0 不需要任何美术资源，所有方块/胶囊都在运行时生成。</summary>
    public static class Prim
    {
        static Shader cachedShader;

        static Shader GetShader()
        {
            if (cachedShader != null)
                return cachedShader;
            cachedShader = UnityEngine.Shader.Find("Standard");
            if (cachedShader == null) cachedShader = UnityEngine.Shader.Find("Legacy Shaders/Diffuse");
            if (cachedShader == null) cachedShader = UnityEngine.Shader.Find("Unlit/Color");
            if (cachedShader == null) cachedShader = UnityEngine.Shader.Find("Sprites/Default");
            return cachedShader;
        }

        public static Material Mat(Color color, bool emissive = false)
        {
            var m = new Material(GetShader());
            m.color = color;
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.08f);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
            if (emissive)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", color * 0.6f);
            }
            return m;
        }

        /// <summary>创建一个带 MeshRenderer 的方块；collider = true 时保留 BoxCollider。</summary>
        public static GameObject Box(string name, Transform parent, Vector3 localPos, Vector3 size, Color color,
                                     bool collider = true, bool shadows = true)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = size;
            if (!collider)
                Object.Destroy(go.GetComponent<Collider>());
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = Mat(color);
            r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return go;
        }

        /// <summary>胶囊体（玩家/敌人身体）。碰撞体默认移除，移动由 CharacterController 负责。</summary>
        public static GameObject Capsule(string name, Transform parent, Vector3 localPos, Vector3 scale, Color color,
                                         bool collider = false)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            if (!collider)
                Object.Destroy(go.GetComponent<Collider>());
            go.GetComponent<MeshRenderer>().sharedMaterial = Mat(color);
            return go;
        }

        public static GameObject Cylinder(string name, Transform parent, Vector3 localPos, Vector3 scale, Color color,
                                          bool collider = true)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            if (!collider)
                Object.Destroy(go.GetComponent<Collider>());
            go.GetComponent<MeshRenderer>().sharedMaterial = Mat(color);
            return go;
        }

        public static void SetColor(Renderer r, Color c)
        {
            if (r == null || r.sharedMaterial == null)
                return;
            r.sharedMaterial.color = c;
        }
    }

    /// <summary>
    /// 地面上的扇形弧线。两个用途：
    /// 1) 敌人的前摇预警（半径从 0 长到满，红色）；
    /// 2) 玩家挥击的轨迹（一闪而过）。
    /// 无动画的白盒全靠它把"前摇 / 判定范围"读出来。
    /// </summary>
    public sealed class ArcVisual : MonoBehaviour
    {
        public int segments = 20;

        private LineRenderer line;
        private float radius;
        private float angle;
        private float alpha = 1f;
        private Color color = Color.white;
        private float holdUntil;
        private float fadeDuration;

        private void Awake()
        {
            EnsureLine();
        }

        private void EnsureLine()
        {
            if (line != null)
                return;
            line = gameObject.GetComponent<LineRenderer>();
            if (line == null)
                line = gameObject.AddComponent<LineRenderer>();
            line.useWorldSpace = false;
            line.loop = false;
            line.widthMultiplier = 0.09f;
            line.numCapVertices = 2;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.material = Prim.Mat(Color.white, true);
            line.positionCount = 0;
        }

        public void Show(float arcRadius, float arcAngle, Color arcColor, float holdSeconds = 0.08f)
        {
            EnsureLine();
            radius = arcRadius;
            angle = arcAngle;
            color = arcColor;
            alpha = arcColor.a;
            holdUntil = Time.time + holdSeconds;
            fadeDuration = Mathf.Max(0.05f, holdSeconds);
            Rebuild();
            line.enabled = true;
        }

        public void Hide()
        {
            if (line != null)
                line.enabled = false;
        }

        private void Rebuild()
        {
            int count = Mathf.Max(2, segments);
            if (line.positionCount != count + 1)
                line.positionCount = count + 1;
            float half = angle * 0.5f;
            for (int i = 0; i <= count; i++)
            {
                float a = Mathf.Lerp(-half, half, i / (float)count) * Mathf.Deg2Rad;
                line.SetPosition(i, new Vector3(Mathf.Sin(a) * radius, 0.06f, Mathf.Cos(a) * radius));
            }
            ApplyColor();
        }

        private void ApplyColor()
        {
            var c = new Color(color.r, color.g, color.b, alpha);
            line.startColor = c;
            line.endColor = c;
            if (line.sharedMaterial != null)
                line.sharedMaterial.color = c;
        }

        private void Update()
        {
            if (line == null || !line.enabled)
                return;
            if (Time.time > holdUntil)
            {
                alpha = Mathf.Max(0f, alpha - Time.deltaTime / fadeDuration);
                ApplyColor();
                if (alpha <= 0.01f)
                    line.enabled = false;
            }
        }
    }
}
