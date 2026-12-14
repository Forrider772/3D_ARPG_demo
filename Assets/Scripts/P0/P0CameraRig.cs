using UnityEngine;

namespace P0
{
    /// <summary>
    /// 第三人称肩后相机 + 锁定 + SphereCast 防穿墙（设计文档 18.1 第 4 条的核心风险）。
    /// 相机是独立对象，不挂在玩家下面，避免继承玩家旋转。
    /// </summary>
    public sealed class P0CameraRig : MonoBehaviour
    {
        public Tuning t;
        public Transform body;          // 玩家根节点（CharacterController 所在）
        public Camera cam;

        public float Yaw { get; private set; }
        public float Pitch { get; private set; }
        public GuardEnemy LockTarget { get; private set; }
        public bool Locked => LockTarget != null && !LockTarget.Entity.dead;

        private readonly RaycastHit[] hits = new RaycastHit[16];
        private float currentDistance;

        public void Setup(Tuning tuning, Transform playerBody)
        {
            t = tuning;
            body = playerBody;
            cam = GetComponentInChildren<Camera>();
            if (cam == null)
            {
                var go = new GameObject("P0 Camera");
                go.transform.SetParent(transform, false);
                cam = go.AddComponent<Camera>();
                go.AddComponent<AudioListener>();
            }
            cam.fieldOfView = 62f;
            cam.nearClipPlane = 0.05f;
            Yaw = body.eulerAngles.y;
            Pitch = 12f;
            currentDistance = t.camDistance;
        }

        public void ResetView()
        {
            if (body != null)
                Yaw = body.eulerAngles.y;
            Pitch = 12f;
            currentDistance = t.camDistance;
        }

        public void ToggleLock()
        {
            if (Locked)
            {
                LockTarget = null;
                return;
            }
            LockTarget = FindLockTarget();
        }

        public void ReleaseLock() => LockTarget = null;

        private GuardEnemy FindLockTarget()
        {
            GuardEnemy best = null;
            float bestScore = float.MaxValue;
            Vector3 origin = body.position + Vector3.up * 1.2f;
            Vector3 view = Quaternion.Euler(0f, Yaw, 0f) * Vector3.forward;
            foreach (GuardEnemy e in FindObjectsOfType<GuardEnemy>())
            {
                if (e == null || e.Entity == null || e.Entity.dead)
                    continue;
                Vector3 to = e.transform.position - origin;
                float dist = to.magnitude;
                if (dist > t.lockRange)
                    continue;
                float angle = Vector3.Angle(view, new Vector3(to.x, 0f, to.z));
                if (angle > t.lockCone)
                    continue;
                float score = angle * 0.6f + dist;
                if (score < bestScore)
                {
                    bestScore = score;
                    best = e;
                }
            }
            return best;
        }

        private void LateUpdate()
        {
            if (t == null || body == null || cam == null)
                return;

            bool captured = Cursor.lockState == CursorLockMode.Locked;

            if (Locked)
            {
                Vector3 to = LockTarget.transform.position - body.position;
                float want = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
                Yaw = Mathf.LerpAngle(Yaw, want, 1f - Mathf.Exp(-10f * Time.deltaTime));

                Vector3 pivot = body.position + Vector3.up * t.camHeight;
                Vector3 aim = LockTarget.Entity.Center;
                Vector3 flat = aim - pivot;
                float wantPitch = -Mathf.Atan2(flat.y, new Vector2(flat.x, flat.z).magnitude) * Mathf.Rad2Deg;
                Pitch = Mathf.Lerp(Pitch, Mathf.Clamp(wantPitch, t.camPitchMin, t.camPitchMax),
                                   1f - Mathf.Exp(-6f * Time.deltaTime));
            }
            else if (captured)
            {
                Yaw += Input.GetAxisRaw("Mouse X") * t.camMouseSensitivity;
                Pitch -= Input.GetAxisRaw("Mouse Y") * t.camMouseSensitivity;
            }

            Pitch = Mathf.Clamp(Pitch, t.camPitchMin, t.camPitchMax);

            // 身体朝向跟随相机偏航（鼠标转身）
            body.rotation = Quaternion.Euler(0f, Yaw, 0f);

            Quaternion rot = Quaternion.Euler(Pitch, Yaw, 0f);
            Vector3 focus = body.position + Vector3.up * t.camHeight;
            Vector3 offset = rot * new Vector3(t.camShoulder, 0f, -t.camDistance);
            Vector3 desired = focus + offset;

            currentDistance = Collide(focus, desired);
            Vector3 finalPos = focus + offset.normalized * currentDistance;
            Vector3 shake = P0Feedback.Instance != null ? P0Feedback.Instance.ShakeOffset : Vector3.zero;
            cam.transform.position = finalPos + shake;
            cam.transform.rotation = rot;
        }

        /// <summary>从焦点到理想机位做一次球形扫掠，撞墙就把相机拉近。</summary>
        private float Collide(Vector3 focus, Vector3 desired)
        {
            Vector3 dir = desired - focus;
            float dist = dir.magnitude;
            if (dist < 0.01f)
                return dist;
            dir /= dist;

            int count = Physics.SphereCastNonAlloc(focus, t.camCollisionRadius, dir, hits, dist,
                                                   ~0, QueryTriggerInteraction.Ignore);
            float nearest = dist;
            for (int i = 0; i < count; i++)
            {
                RaycastHit h = hits[i];
                if (h.collider == null)
                    continue;
                if (h.collider.transform.IsChildOf(body))
                    continue;
                if (h.distance < 0.05f)
                    continue;
                nearest = Mathf.Min(nearest, h.distance);
            }
            return Mathf.Max(0.7f, nearest - 0.06f);
        }
    }
}
