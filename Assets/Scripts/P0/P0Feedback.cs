using System.Collections.Generic;
using UnityEngine;

namespace P0
{
    /// <summary>
    /// 无动画白盒的全部反馈：顿帧、震屏、程序化占位音效。
    /// 音效是运行时合成的噪声/正弦，不依赖任何 .wav 资源。
    /// </summary>
    public sealed class P0Feedback : MonoBehaviour
    {
        public static P0Feedback Instance { get; private set; }

        private AudioSource source;
        private readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        private float shakeUntil;
        private float shakeStrength;
        private float shakeAmp;
        private bool freezing;

        public Vector3 ShakeOffset
        {
            get
            {
                if (Time.time >= shakeUntil)
                    return Vector3.zero;
                float remain = Mathf.Clamp01((shakeUntil - Time.time) / 0.2f);
                float a = shakeAmp * shakeStrength * remain;
                return new Vector3(
                    (Mathf.PerlinNoise(Time.time * 60f, 0.3f) - 0.5f) * 2f * a,
                    (Mathf.PerlinNoise(0.7f, Time.time * 60f) - 0.5f) * 2f * a,
                    0f);
            }
        }

        private void Awake()
        {
            Instance = this;
            source = gameObject.GetComponent<AudioSource>();
            if (source == null)
                source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.volume = 0.55f;
        }

        public void Shake(float strength, float amp)
        {
            shakeStrength = Mathf.Max(shakeStrength * 0.6f, strength);
            shakeAmp = amp;
            shakeUntil = Mathf.Max(shakeUntil, Time.time + 0.2f);
        }

        public void HitStop(float milliseconds, float scale)
        {
            if (milliseconds <= 0f)
                return;
            if (freezing)
                return;
            StartCoroutine(FreezeRoutine(milliseconds / 1000f, scale));
        }

        private System.Collections.IEnumerator FreezeRoutine(float seconds, float scale)
        {
            freezing = true;
            float prev = Time.timeScale;
            Time.timeScale = scale;
            yield return new WaitForSecondsRealtime(seconds);
            Time.timeScale = prev <= 0f ? 1f : prev;
            freezing = false;
        }

        public void Play(string id, float volume = 1f)
        {
            AudioClip clip = GetClip(id);
            if (clip != null && source != null)
                source.PlayOneShot(clip, volume);
        }

        private AudioClip GetClip(string id)
        {
            if (clips.TryGetValue(id, out AudioClip existing))
                return existing;
            AudioClip created = Build(id);
            if (created != null)
                clips[id] = created;
            return created;
        }

        private static float Noise(ref uint state)
        {
            state = state * 1664525u + 1013904223u;
            return (state >> 8) / 8388608f - 1f;   // -1..1
        }

        private static AudioClip Build(string id)
        {
            const int rate = 44100;
            float duration;
            switch (id)
            {
                case "hit": duration = 0.20f; break;
                case "shield": duration = 0.24f; break;
                case "block": duration = 0.18f; break;
                case "break": duration = 0.55f; break;
                case "execute": duration = 1.10f; break;
                case "swing": duration = 0.22f; break;
                case "flame": duration = 0.65f; break;
                case "noenergy": duration = 0.16f; break;
                case "death": duration = 1.20f; break;
                case "telegraph": duration = 0.30f; break;
                default: return null;
            }

            int count = Mathf.CeilToInt(duration * rate);
            var data = new float[count];
            uint seed = 12345u + (uint)id.GetHashCode();
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)rate;
                float n = Noise(ref seed);
                float v;
                switch (id)
                {
                    case "hit":
                        v = Mathf.Sin(2f * Mathf.PI * 110f * t) * 0.9f * Mathf.Exp(-22f * t)
                            + n * 0.45f * Mathf.Exp(-40f * t);
                        break;
                    case "shield":
                        v = (Mathf.Sin(2f * Mathf.PI * 720f * t) * 0.35f
                             + Mathf.Sin(2f * Mathf.PI * 1090f * t) * 0.25f) * Mathf.Exp(-30f * t)
                            + n * 0.30f * Mathf.Exp(-60f * t);
                        break;
                    case "block":
                        v = n * 0.55f * Mathf.Exp(-50f * t)
                            + Mathf.Sin(2f * Mathf.PI * 240f * t) * 0.30f * Mathf.Exp(-25f * t);
                        break;
                    case "break":
                        v = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(300f, 70f, t / duration) * t) * 0.7f * Mathf.Exp(-6f * t)
                            + n * 0.4f * Mathf.Exp(-18f * t);
                        break;
                    case "execute":
                        v = (Mathf.Sin(2f * Mathf.PI * 220f * t)
                             + Mathf.Sin(2f * Mathf.PI * 331f * t)
                             + Mathf.Sin(2f * Mathf.PI * 442f * t)) / 3f * Mathf.Exp(-3.2f * t);
                        break;
                    case "swing":
                        v = n * 0.30f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / duration)) * Mathf.Exp(-10f * t);
                        break;
                    case "flame":
                        v = (n * 0.35f + Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(180f, 520f, t / duration) * t) * 0.4f)
                            * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / duration));
                        break;
                    case "noenergy":
                        v = Mathf.Sign(Mathf.Sin(2f * Mathf.PI * 90f * t)) * 0.35f * Mathf.Exp(-30f * t);
                        break;
                    default: // death / telegraph
                        v = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(180f, 45f, t / duration) * t) * 0.5f
                            * Mathf.Exp(-2.5f * t) + n * 0.15f;
                        break;
                }
                data[i] = Mathf.Clamp(v, -1f, 1f) * 0.8f;
            }

            AudioClip clip = AudioClip.Create("p0_" + id, count, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
