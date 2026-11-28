using UnityEngine;

namespace Popgun
{
    /// Every sound effect is synthesised at start: no audio files except the music track.
    public class Sfx : MonoBehaviour
    {
        const int Rate = 44100;
        AudioClip pop, dry, reload, land, goon, combo, wall, death, milestone, crack, start, spring;
        AudioSource[] pool;
        AudioSource musicSrc;
        int next;

        public void Init(AudioClip music)
        {
            pop = Make("pop", 0.32f, Pop);
            dry = Make("dry", 0.08f, t => (Hash(t * 5) - 0.5f) * Env(t, 0.0005f, 0.012f) * 0.9f + Sq(2 * Mathf.PI * 2400 * t) * Env(t, 0.0005f, 0.008f) * 0.15f);
            reload = Make("reload", 0.22f, Reload);
            land = Make("land", 0.16f, t => Mathf.Sin(2 * Mathf.PI * (180 - 400 * t) * t) * Env(t, 0.002f, 0.05f) * 0.7f + (Hash(t) - 0.5f) * Env(t, 0.001f, 0.02f) * 0.3f);
            goon = Make("goon", 0.4f, Goon);
            combo = Make("combo", 0.32f, Combo);
            wall = Make("wall", 0.12f, t => Mathf.Sin(2 * Mathf.PI * (240 - 500 * t) * t) * Env(t, 0.002f, 0.05f) * 0.6f);
            death = Make("death", 1.0f, Death);
            milestone = Make("milestone", 0.9f, Milestone);
            crack = Make("crack", 0.22f, t => (Hash(t * 7) - 0.5f) * Env(t, 0.001f, 0.06f) * 0.9f + Mathf.Sin(2 * Mathf.PI * 90 * t) * Env(t, 0.005f, 0.08f) * 0.3f);
            start = Make("start", 0.5f, Start);
            spring = Make("spring", 0.35f, t => Mathf.Sin(2 * Mathf.PI * (300 * t + 1600 * t * t) * (1 + 0.08f * Mathf.Sin(2 * Mathf.PI * 30 * t))) * Env(t, 0.003f, 0.2f) * 0.35f);
            pool = new AudioSource[14];
            for (int i = 0; i < pool.Length; i++) { pool[i] = gameObject.AddComponent<AudioSource>(); pool[i].playOnAwake = false; }
            musicSrc = gameObject.AddComponent<AudioSource>();
            musicSrc.clip = music; musicSrc.loop = true; musicSrc.volume = 0.5f; musicSrc.playOnAwake = false;
        }

        public void Music(bool on)
        {
            if (musicSrc.clip == null) return;
            if (on && !musicSrc.isPlaying) musicSrc.Play(); else if (!on) musicSrc.Stop();
        }
        public void MusicVolume(float v) { musicSrc.volume = v; }

        void Play(AudioClip c, float vol, float pitch)
        {
            var s = pool[next]; next = (next + 1) % pool.Length;
            s.clip = c; s.volume = vol; s.pitch = pitch; s.Play();
        }

        public void Pop(int shotsLeft) => Play(pop, 0.75f, Random.Range(0.94f, 1.06f) + (3 - shotsLeft) * 0.04f);
        public void Dry() => Play(dry, 0.6f, 1f);
        public void Reload() => Play(reload, 0.55f, 1f);
        public void Land(float speed) => Play(land, Mathf.Clamp(0.3f + speed * 0.03f, 0.3f, 0.8f), Random.Range(0.92f, 1.08f));
        public void Goon(int combo) => Play(goon, 0.7f, 1f + Mathf.Min(combo, 8) * 0.06f);
        public void Combo(int n) => Play(combo, 0.5f, 1f + Mathf.Min(n, 10) * 0.07f);
        public void Wall() => Play(wall, 0.45f, Random.Range(0.9f, 1.1f));
        public void Death() => Play(death, 0.85f, 1f);
        public void Milestone() => Play(milestone, 0.7f, 1f);
        public void Crack() => Play(crack, 0.5f, Random.Range(0.85f, 1.1f));
        public void StartJingle() => Play(start, 0.6f, 1f);
        public void Spring() => Play(spring, 0.6f, 1f);

        delegate float Wave(float t);
        static AudioClip Make(string name, float seconds, Wave w)
        {
            int n = Mathf.CeilToInt(seconds * Rate);
            var d = new float[n];
            for (int i = 0; i < n; i++) d[i] = Mathf.Clamp(w(i / (float)Rate), -1f, 1f);
            var c = AudioClip.Create(name, n, 1, Rate, false);
            c.SetData(d, 0);
            return c;
        }

        static float Env(float t, float a, float r) => t < a ? t / a : Mathf.Exp(-(t - a) / r * 3f);
        static float Sq(float ph) => Mathf.Sin(ph) > 0 ? 1f : -1f;
        static float Tri(float ph) { float x = ph / (2 * Mathf.PI); x -= Mathf.Floor(x); return 4f * Mathf.Abs(x - 0.5f) - 1f; }
        static float Hash(float t) { float x = Mathf.Sin(t * 12345.678f) * 43758.5453f; return x - Mathf.Floor(x); }

        static float Pop(float t)
        {
            // a fat cork-gun pop: noise crack, a low thump that drops, and a little rubbery tail
            float crackN = (Hash(t) - 0.5f) * Env(t, 0.0005f, 0.025f) * 1.2f;
            float thump = Mathf.Sin(2 * Mathf.PI * (150 * t - 160 * t * t)) * Env(t, 0.001f, 0.12f) * 0.9f;
            float boing = Mathf.Sin(2 * Mathf.PI * (520 * t + 300 * t * t)) * Env(t, 0.004f, 0.06f) * 0.22f;
            return (crackN + thump + boing) * 0.8f;
        }

        static float Reload(float t)
        {
            float s = (Hash(t * 3) - 0.5f) * Env(t, 0.0005f, 0.01f) * 0.8f;
            if (t > 0.09f) { float u = t - 0.09f; s += (Hash(u * 5) - 0.5f) * Env(u, 0.0005f, 0.012f) * 0.9f + Sq(2 * Mathf.PI * 1800 * u) * Env(u, 0.001f, 0.03f) * 0.12f; }
            return s;
        }

        static float Goon(float t)
        {
            // balloon pop + sparkle
            float s = (Hash(t * 2) - 0.5f) * Env(t, 0.0005f, 0.03f) * 1.0f;
            s += Mathf.Sin(2 * Mathf.PI * (900 - 500 * t) * t) * Env(t, 0.002f, 0.06f) * 0.3f;
            if (t > 0.05f) { float u = t - 0.05f; s += Mathf.Sin(2 * Mathf.PI * 1568f * u) * Env(u, 0.002f, 0.12f) * 0.28f; }
            if (t > 0.11f) { float u = t - 0.11f; s += Mathf.Sin(2 * Mathf.PI * 2093f * u) * Env(u, 0.002f, 0.18f) * 0.24f; }
            return s;
        }

        static float Combo(float t)
        {
            float[] n = { 659.25f, 830.6f, 987.8f, 1318.5f };
            float s = 0;
            for (int i = 0; i < 4; i++) { float st = i * 0.045f; if (t < st) continue; float u = t - st; s += Sq(2 * Mathf.PI * n[i] * u) * Env(u, 0.002f, 0.07f) * 0.1f; }
            return s;
        }

        static float Death(float t)
        {
            float ph = 2 * Mathf.PI * (700 * t - 320f * t * t);
            float s = Tri(ph) * 0.35f * Env(t, 0.01f, 0.6f);
            s += (Hash(t) - 0.5f) * 0.35f * Env(t, 0.003f, 0.25f);
            return s;
        }

        static float Milestone(float t)
        {
            float[] n = { 523.25f, 659.25f, 783.99f, 1046.5f };
            float s = 0;
            for (int i = 0; i < 4; i++)
            {
                float st = i * 0.08f; if (t < st) continue; float u = t - st;
                float ph = 2 * Mathf.PI * n[i] * u;
                s += (Tri(ph) * 0.4f + Mathf.Sin(ph * 2f) * 0.12f) * Env(u, 0.004f, i == 3 ? 0.45f : 0.15f);
            }
            return s * 0.5f;
        }

        static float Start(float t)
        {
            float[] n = { 392f, 587.3f, 784f };
            float s = 0;
            for (int i = 0; i < 3; i++) { float st = i * 0.1f; if (t < st) continue; float u = t - st; s += Tri(2 * Mathf.PI * n[i] * u) * Env(u, 0.004f, 0.2f) * 0.35f; }
            return s;
        }
    }
}
