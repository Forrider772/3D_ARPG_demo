using System.Collections.Generic;
using UnityEngine;
using static GardenLevel.WhiteboxMarker.Kind;

namespace GardenLevel
{
    [RequireComponent(typeof(CharacterController))]
    public sealed class WhiteboxPlaytest : MonoBehaviour
    {
        [SerializeField] private Camera view;
        private readonly HashSet<string> progress = new HashSet<string>();
        private WhiteboxMarker[] markers;
        private WhiteboxMarker shrine;
        private WhiteboxMarker hub;
        private WhiteboxMarker nearby;
        private CharacterController body;
        private Vector3 start;
        private Quaternion startRotation;
        private float pitch;
        private float verticalSpeed;
        private string area = "山路";
        private string notice;
        private float noticeUntil;
        private GUIStyle hudText;

        private void Start()
        {
            body = GetComponent<CharacterController>();
            if (view == null)
                view = GetComponentInChildren<Camera>();
            start = transform.position;
            startRotation = transform.rotation;
            markers = FindObjectsOfType<WhiteboxMarker>();
            Font signFont = Font.CreateDynamicFontFromOSFont("Arial", 72);
            foreach (WhiteboxMarker marker in markers)
            {
                if (marker.kind == Hub)
                    hub = marker;
                if (marker.kind == Sign && signFont != null)
                    CreateSign(marker, signFont);
            }
            CaptureMouse(true);
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                CaptureMouse(false);
                return;
            }
            if (Cursor.lockState != CursorLockMode.Locked)
            {
                if (Input.GetMouseButtonDown(0))
                    CaptureMouse(true);
                return;
            }

            transform.Rotate(0f, Input.GetAxisRaw("Mouse X") * 2.1f, 0f);
            pitch = Mathf.Clamp(pitch - Input.GetAxisRaw("Mouse Y") * 2.1f, -85f, 85f);
            view.transform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
            var input = new Vector3(Input.GetAxisRaw("Horizontal"), 0f, Input.GetAxisRaw("Vertical"));
            float speed = Input.GetKey(KeyCode.LeftShift) ? 7.5f : 4.8f;
            verticalSpeed = body.isGrounded ? -2f : Mathf.Max(verticalSpeed - 22f * Time.deltaTime, -32f);
            Vector3 motion = transform.TransformDirection(Vector3.ClampMagnitude(input, 1f)) * speed;
            motion.y = verticalSpeed;
            body.Move(motion * Time.deltaTime);

            if (transform.position.y < -26f)
            {
                if (shrine != null)
                    Travel(shrine);
                else
                    MoveTo(start, startRotation);
                Notify("已从坠落处返回");
                return;
            }

            FindNearby();
            if (Input.GetKeyDown(KeyCode.R))
            {
                if (shrine != null)
                    Travel(shrine);
                else
                    Notify("先在一座神龛按 E 保存");
            }
            else if (Input.GetKeyDown(KeyCode.Q) && nearby != null && nearby.kind == Shrine)
            {
                Travel(hub);
            }
            else if (Input.GetKeyDown(KeyCode.E) && nearby != null)
            {
                Use(nearby);
            }
        }

        private void FindNearby()
        {
            Vector3 player = transform.position;
            float closest = 2.7f * 2.7f;
            nearby = null;
            foreach (WhiteboxMarker marker in markers)
            {
                if (!marker.isActiveAndEnabled)
                    continue;
                Vector3 delta = marker.transform.position - player;
                if (marker.kind == Area)
                {
                    if (Mathf.Abs(delta.x) < marker.size.x * 0.5f &&
                        Mathf.Abs(delta.z) < marker.size.z * 0.5f && Mathf.Abs(delta.y) < 1.9f)
                        area = marker.title;
                    continue;
                }
                if (marker.kind == Sign || (marker.kind == Action && Has(marker.flag)))
                    continue;
                if (delta.sqrMagnitude < closest)
                {
                    nearby = marker;
                    closest = delta.sqrMagnitude;
                }
            }
        }

        private void Use(WhiteboxMarker marker)
        {
            if (!string.IsNullOrEmpty(marker.requires) && !Has(marker.requires))
            {
                Notify(marker.message);
                return;
            }
            switch (marker.kind)
            {
                case Shrine:
                    shrine = marker;
                    Notify("当前返回点已设为 " + marker.title);
                    break;
                case Hub:
                    if (shrine == null)
                        Notify("尚未保存神龛");
                    else
                        Travel(shrine);
                    break;
                case Action:
                    SetProgress(marker.flag);
                    if (marker.encounter != null)
                        marker.encounter.SetActive(false);
                    Notify(marker.title);
                    break;
                case Gate:
                    Notify(marker.message);
                    break;
                case Passage:
                    if (!Has(marker.flag) && !marker.canUnlock)
                    {
                        Notify(marker.message);
                        return;
                    }
                    SetProgress(marker.flag);
                    Travel(marker.destination);
                    break;
            }
        }

        private bool Has(string flag) => progress.Contains(flag);

        private void SetProgress(string flag)
        {
            if (string.IsNullOrEmpty(flag) || !progress.Add(flag))
                return;
            foreach (WhiteboxMarker marker in markers)
                if (marker.kind == Gate && marker.flag == flag)
                    marker.gameObject.SetActive(false);
        }

        private void Travel(WhiteboxMarker target)
        {
            MoveTo(target.Arrival, target.transform.rotation);
            Notify("已抵达 " + target.title);
        }

        private void MoveTo(Vector3 point, Quaternion rotation)
        {
            body.enabled = false;
            transform.SetPositionAndRotation(point, rotation);
            body.enabled = true;
            view.transform.localRotation = Quaternion.identity;
            pitch = 0f;
            verticalSpeed = 0f;
            FindNearby();
        }

        private static void CaptureMouse(bool capture)
        {
            Cursor.lockState = capture ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !capture;
        }

        private void OnDisable() => CaptureMouse(false);

        private void Notify(string text)
        {
            notice = text;
            noticeUntil = Time.unscaledTime + 3.5f;
        }

        private static void CreateSign(WhiteboxMarker marker, Font font)
        {
            var text = marker.gameObject.AddComponent<TextMesh>();
            text.font = font;
            var renderer = text.GetComponent<MeshRenderer>();
            if (renderer == null)
                renderer = marker.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = font.material;
            text.text = marker.title;
            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            text.fontSize = 72;
            text.characterSize = marker.size.x;
            text.color = new Color(0.96f, 0.97f, 1f);
        }

        private void OnGUI()
        {
            if (hudText == null)
            {
                hudText = new GUIStyle(GUI.skin.label) { fontSize = 17 };
                Font font = Font.CreateDynamicFontFromOSFont(
                    new[] { "Microsoft YaHei", "PingFang SC", "Noto Sans CJK SC", "Arial" }, 17);
                if (font != null)
                    hudText.font = font;
                hudText.normal.textColor = Color.white;
            }

            GUI.Box(new Rect(14, 14, 410, 85), GUIContent.none);
            GUI.Label(new Rect(26, 20, 390, 24), area + "  |  神龛 " + (shrine == null ? "未保存" : shrine.title), hudText);
            GUI.Label(new Rect(26, 46, 390, 24), "WASD 移动   Shift 快跑   R 返回神龛", hudText);
            GUI.Label(new Rect(26, 70, 390, 24), "E 交互   Q 神龛返回洗礼室   Esc 释放鼠标", hudText);
            GUI.Label(new Rect(Screen.width * 0.5f - 5, Screen.height * 0.5f - 12, 20, 24), "+", hudText);

            string prompt = Cursor.lockState != CursorLockMode.Locked ? "点击游戏画面继续" :
                Time.unscaledTime < noticeUntil ? notice : nearby == null ? "" :
                nearby.kind == Shrine ? "E 保存 " + nearby.title + "   /   Q 回洗礼室" :
                nearby.kind == Gate ? nearby.message : "E  " + nearby.title;
            if (string.IsNullOrEmpty(prompt))
                return;
            float width = Mathf.Min(600, Screen.width - 24);
            var rect = new Rect((Screen.width - width) * 0.5f, Screen.height - 76, width, 38);
            GUI.Box(rect, GUIContent.none);
            rect.x += 14;
            rect.y += 6;
            GUI.Label(rect, prompt, hudText);
        }
    }
}
