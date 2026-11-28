using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Popgun
{
    public enum GameState { Title, Playing, Dead, Over }
    public enum LedgeKind { Floor, Normal, Mover, Spring }

    public class Ledge
    {
        public Transform t; public LedgeKind kind;
        public float x, baseX, y, halfW, phase, amp, speed;
        public float crumble = -1f, vy, pulse;
        public bool falling, touched;
        public Vector3 Top => new Vector3(x, y, 0);
    }

    public class Goon { public Transform t, body; public Vector3 basePos, pos; public float phase, amp; public bool dead; }
    public class Spike { public Transform t; public Vector3 basePos, pos; public float phase, amp, r; }
    public class Bullet { public Transform t; public Vector3 pos, vel; public float life; }

    /// Builds the whole game at start and runs it: a jelly bean with a far-too-strong popgun.
    /// Every shot kicks you the other way, so you shoot down to fly up the tower.
    public class Game : MonoBehaviour
    {
        [SerializeField] Shader toonShader, backdropShader;
        [SerializeField] TMP_FontAsset font;
        [SerializeField] Material fontOutline;
        [SerializeField] AudioClip music;

        public static Game I;
        static bool skipTitle;

        public const float HalfWidth = 4.15f, Gravity = -25f, Kick = 13.5f, PlayerR = 0.4f, MaxSpeed = 20f, BulletSpeed = 32f;
        public const int MaxAmmo = 4;

        public GameState state;
        public Vector3 pos, vel;
        public Ledge ground;
        public int ammo = MaxAmmo, shots, pops, combo, bestCombo, bonus, best, landings, dries;
        public float maxY, startY, aliveTime, camY, viewHalfH = 7.4f;
        public bool bot;
        public string deathCause = "";
        public int Score => Mathf.FloorToInt(Height) + bonus;
        public float Height => Mathf.Max(0f, maxY - startY);

        float shake, deadT, camX, squash, nextMilestone = 50f, gunKick, aimShow, lastTouch = -10f, botCool, hintT, endT;
        int nextMarker = 25;
        float nextLedgeY, lastLedgeX;
        Vector3 aim = Vector3.down, aimPoint;
        public readonly List<Ledge> ledges = new List<Ledge>();
        public readonly List<Goon> goons = new List<Goon>();
        public readonly List<Spike> spikes = new List<Spike>();
        readonly List<Bullet> bullets = new List<Bullet>();
        readonly Queue<Transform> bulletPool = new Queue<Transform>();
        readonly List<GameObject> markers = new List<GameObject>();

        // world
        public Camera cam;
        Transform player, visual, gunPivot, gun, reticle, backdrop, wallL, wallR;
        LineRenderer aimLine;
        TrailRenderer trail;
        ParticleSystem sparks, confetti;
        Material beanMat, beanDark, eyeMat, pupilMat, gunMat, gunTip, corkMat, ledgeMat, ledgeTop, moverMat, springMat, crackMat,
            goonMat, goonDark, spikeMat, spikeCore, wallMat, wallEdge, markMat, partMat, confMat, trailMat, aimMat, reticleMat, backMat;
        Sfx sfx;

        // UI
        Canvas canvas; RectTransform canvasRt;
        GameObject hud, titleScreen, endScreen;
        TextMeshProUGUI heightText, bestText, comboText, bannerText, bannerSub, tapText, hintText, endHeight, endPops, endScore, endBest, endTap;
        Image[] shellIcons;
        float bannerT = -1f, comboT = -1f;
        readonly List<(TextMeshProUGUI t, Vector3 world, float age)> floats = new List<(TextMeshProUGUI, Vector3, float)>();
        readonly Queue<TextMeshProUGUI> floatPool = new Queue<TextMeshProUGUI>();

        static Color Hex(string h) { ColorUtility.TryParseHtmlString(h, out var c); return c; }
        static Color HDR(string h, float k) { var c = Hex(h); return new Color(c.r * k, c.g * k, c.b * k, 1f); }

        Material Toon(string name, Color c, float lit = 1f, float rim = 0f, Color? rimC = null)
        {
            var m = new Material(toonShader) { name = name };
            m.SetColor("_Color", c); m.SetFloat("_Lit", lit); m.SetFloat("_Rim", rim);
            m.SetColor("_RimColor", rimC ?? Color.white);
            return m;
        }

        Material Blend(string name, Color c, float soft, bool additive)
        {
            var m = Toon(name, c, 0f);
            m.SetFloat("_UseVC", 1f); m.SetFloat("_Soft", soft);
            m.SetFloat("_Src", additive ? (float)BlendMode.One : (float)BlendMode.SrcAlpha);
            m.SetFloat("_Dst", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZW", 0f); m.SetFloat("_Cull", 0f);
            m.renderQueue = 3000;
            return m;
        }

        void Awake()
        {
            I = this;
            Application.targetFrameRate = 60;
            UIKit.Font = font; UIKit.Outline = fontOutline;
            try { best = PlayerPrefs.GetInt("popgun_best", 0); } catch { best = 0; }

            beanMat = Toon("Bean", Hex("#ff6a1a"), 1f, 0.7f, Hex("#ffc08a"));
            beanDark = Toon("BeanDark", Hex("#3a1638"), 1f, 0.4f, Hex("#ff7ab8"));
            eyeMat = Toon("Eye", Hex("#ffffff"), 0.3f);
            pupilMat = Toon("Pupil", Hex("#1b0d24"), 0.2f);
            gunMat = Toon("Gun", Hex("#4fd3ff"), 1f, 1.0f, HDR("#c9f4ff", 1.2f));
            gunTip = Toon("GunTip", Hex("#ffe14a"), 1f, 0.6f);
            corkMat = Toon("Cork", HDR("#ffd84a", 1.6f), 0.4f, 0.6f);
            ledgeMat = Toon("Ledge", Hex("#3fd6a8"), 1f, 0.5f, Hex("#c8fff0"));
            ledgeTop = Toon("LedgeTop", Hex("#fff3d6"), 1f, 0.2f);
            moverMat = Toon("Mover", Hex("#57a8ff"), 1f, 0.5f, Hex("#d0e6ff"));
            springMat = Toon("Spring", HDR("#ff5fa8", 1.2f), 1f, 0.6f, Hex("#ffd0e6"));
            crackMat = Toon("Crack", Hex("#ffb14a"), 1f, 0.4f);
            goonMat = Toon("Goon", Hex("#86f04a"), 1f, 0.9f, Hex("#eaffd0"));
            goonDark = Toon("GoonDark", Hex("#2a1240"), 0.3f);
            spikeMat = Toon("Spike", Hex("#ff3b5c"), 1f, 0.8f, HDR("#ffb0c0", 1f));
            spikeCore = Toon("SpikeCore", Hex("#5a0a24"), 1f, 0.5f, Hex("#ff3b5c"));
            wallMat = Toon("Wall", Hex("#2b0f33"), 1f, 0f);
            wallEdge = Toon("WallEdge", HDR("#ffb35c", 1.6f), 0f);
            markMat = Blend("Mark", new Color(1f, 0.85f, 0.6f, 0.35f), 2f, false);
            partMat = Blend("Particles", Color.white, 1f, true);
            confMat = Blend("Confetti", Color.white, 0f, false);
            trailMat = Blend("Trail", Color.white, 2f, true);
            aimMat = Blend("Aim", new Color(1f, 1f, 1f, 0.5f), 0f, false);
            reticleMat = Toon("Reticle", HDR("#ffffff", 1.3f), 0f);
            backMat = new Material(backdropShader) { name = "Backdrop" };

            SetupWorld();
            BuildPlayer();
            sfx = gameObject.AddComponent<Sfx>();
            sfx.Init(music);
            BuildUI();
            ResetRun();
            if (skipTitle) StartRound(); else ShowTitle();
        }

        ParticleSystem MakeParticles(string name, Transform parent, Material mat, float gravity)
        {
            var pgo = new GameObject(name);
            pgo.transform.SetParent(parent, false);
            var ps = pgo.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = false; main.playOnAwake = false; main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = 0.5f; main.startSpeed = 0f; main.startSize = 0.2f; main.gravityModifier = gravity; main.maxParticles = 800;
            var em = ps.emission; em.enabled = false;
            var sh = ps.shape; sh.enabled = false;
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(1, 0.6f), new GradientAlphaKey(0, 1) });
            col.color = g;
            var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 1, 1, 0.2f));
            var rot = ps.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-8f, 8f);
            var pr = pgo.GetComponent<ParticleSystemRenderer>();
            pr.sharedMaterial = mat; pr.renderMode = ParticleSystemRenderMode.Billboard;
            ps.Play();
            return ps;
        }

        void SetupWorld()
        {
            cam = Camera.main;
            if (cam == null) cam = new GameObject("Main Camera") { tag = "MainCamera" }.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Hex("#1a0820");
            cam.fieldOfView = 52f; cam.nearClipPlane = 0.3f; cam.farClipPlane = 120f;
            cam.transform.rotation = Quaternion.identity;
            var data = cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
            foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None)) l.enabled = false;

            var vgo = new GameObject("PostFX");
            var vol = vgo.AddComponent<Volume>();
            vol.isGlobal = true; vol.priority = 10;
            var prof = ScriptableObject.CreateInstance<VolumeProfile>();
            var bloom = prof.Add<Bloom>(true);
            bloom.intensity.Override(0.8f); bloom.threshold.Override(1.0f); bloom.scatter.Override(0.6f);
            var vig = prof.Add<Vignette>(true);
            vig.intensity.Override(0.3f); vig.smoothness.Override(0.5f);
            vol.sharedProfile = prof;

            if (FindFirstObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem");
                es.AddComponent<EventSystem>();
                es.AddComponent<InputSystemUIInputModule>();
            }

            var world = new GameObject("World").transform;
            backdrop = MeshKit.Obj("Backdrop", world, MeshKit.Quad, backMat, new Vector3(0, 0, 14f), new Vector3(120f, 80f, 1f)).transform;
            wallL = BuildWall(world, -1);
            wallR = BuildWall(world, 1);

            reticle = MeshKit.Obj("Reticle", world, MeshKit.ThinTorus, reticleMat, Vector3.zero, Vector3.one * 0.6f).transform;
            MeshKit.Obj("Dot", reticle, MeshKit.Sphere, reticleMat, Vector3.zero, Vector3.one * 0.14f);
            var agoo = new GameObject("AimLine");
            agoo.transform.SetParent(world, false);
            aimLine = agoo.AddComponent<LineRenderer>();
            aimLine.sharedMaterial = aimMat; aimLine.positionCount = 2; aimLine.widthMultiplier = 0.05f;
            aimLine.useWorldSpace = true; aimLine.shadowCastingMode = ShadowCastingMode.Off;
            aimLine.startColor = new Color(1, 1, 1, 0.55f); aimLine.endColor = new Color(1, 1, 1, 0f);

            sparks = MakeParticles("Sparks", world, partMat, 0.5f);
            confetti = MakeParticles("Confetti", world, confMat, 1.2f);
        }

        Transform BuildWall(Transform parent, int side)
        {
            var w = new GameObject(side < 0 ? "WallL" : "WallR").transform;
            w.SetParent(parent, false);
            float x = side * (HalfWidth + 0.55f);
            MeshKit.Obj("Block", w, MeshKit.Cube, wallMat, new Vector3(x + side * 0.6f, 0, 0), new Vector3(1.4f, 60f, 2.4f));
            MeshKit.Obj("Edge", w, MeshKit.Cube, wallEdge, new Vector3(side * (HalfWidth + 0.08f), 0, -0.4f), new Vector3(0.08f, 60f, 0.08f));
            for (int i = 0; i < 16; i++)
                MeshKit.Obj("Stud", w, MeshKit.Sphere, wallEdge, new Vector3(side * (HalfWidth + 0.12f), -30f + i * 4f, -0.45f), Vector3.one * 0.16f);
            return w;
        }

        void BuildPlayer()
        {
            player = new GameObject("Pip").transform;
            visual = new GameObject("Visual").transform;
            visual.SetParent(player, false);
            // jelly bean body: a squashed capsule leaning a little
            var body = MeshKit.Obj("Body", visual, MeshKit.Capsule, beanMat, Vector3.zero, new Vector3(0.62f, 0.42f, 0.55f));
            body.transform.localRotation = Quaternion.Euler(0, 0, 12f);
            MeshKit.Obj("Belly", visual, MeshKit.Sphere, Toon("Belly", Hex("#ffc07a"), 1f, 0.5f), new Vector3(0.04f, -0.12f, -0.18f), new Vector3(0.42f, 0.36f, 0.3f));
            MeshKit.Obj("Goggle", visual, MeshKit.Torus, beanDark, new Vector3(0, 0.18f, -0.25f), new Vector3(0.62f, 0.4f, 0.6f));
            MeshKit.Obj("EyeL", visual, MeshKit.Sphere, eyeMat, new Vector3(-0.12f, 0.18f, -0.3f), Vector3.one * 0.17f);
            MeshKit.Obj("EyeR", visual, MeshKit.Sphere, eyeMat, new Vector3(0.12f, 0.18f, -0.3f), Vector3.one * 0.17f);
            MeshKit.Obj("PupilL", visual, MeshKit.Sphere, pupilMat, new Vector3(-0.11f, 0.17f, -0.38f), Vector3.one * 0.08f);
            MeshKit.Obj("PupilR", visual, MeshKit.Sphere, pupilMat, new Vector3(0.11f, 0.17f, -0.38f), Vector3.one * 0.08f);
            MeshKit.Obj("Tuft", visual, MeshKit.Sphere, beanDark, new Vector3(0.02f, 0.43f, 0), new Vector3(0.14f, 0.12f, 0.14f));

            gunPivot = new GameObject("GunPivot").transform;
            gunPivot.SetParent(player, false);
            gunPivot.localPosition = new Vector3(0, -0.04f, -0.45f);
            gunPivot.localScale = Vector3.one * 1.3f;
            gun = new GameObject("Gun").transform;
            gun.SetParent(gunPivot, false);
            // the gun points along +X of the pivot
            var barrel = MeshKit.Obj("Barrel", gun, MeshKit.Cylinder, gunMat, new Vector3(0.48f, 0, 0), new Vector3(0.26f, 0.3f, 0.26f));
            barrel.transform.localRotation = Quaternion.Euler(0, 0, 90);
            var muzzle = MeshKit.Obj("Muzzle", gun, MeshKit.Cylinder, gunTip, new Vector3(0.8f, 0, 0), new Vector3(0.36f, 0.06f, 0.36f));
            muzzle.transform.localRotation = Quaternion.Euler(0, 0, 90);
            MeshKit.Obj("Grip", gun, MeshKit.Cube, gunMat, new Vector3(0.22f, -0.16f, 0), new Vector3(0.12f, 0.26f, 0.14f));
            MeshKit.Obj("Drum", gun, MeshKit.Sphere, gunTip, new Vector3(0.3f, 0.08f, 0), new Vector3(0.24f, 0.24f, 0.24f));

            trail = player.gameObject.AddComponent<TrailRenderer>();
            trail.sharedMaterial = trailMat; trail.time = 0.28f; trail.minVertexDistance = 0.08f;
            trail.widthCurve = new AnimationCurve(new Keyframe(0, 0.5f), new Keyframe(1, 0f));
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(HDR("#ffb04a", 1.3f), 0), new GradientColorKey(HDR("#ff4f9a", 1.0f), 1) },
                      new[] { new GradientAlphaKey(0.9f, 0), new GradientAlphaKey(0, 1) });
            trail.colorGradient = g;
            trail.shadowCastingMode = ShadowCastingMode.Off;
        }

        // ---------- run setup ----------
        void ResetRun()
        {
            foreach (var l in ledges) Destroy(l.t.gameObject);
            foreach (var g in goons) if (g.t) Destroy(g.t.gameObject);
            foreach (var s in spikes) if (s.t) Destroy(s.t.gameObject);
            foreach (var m in markers) Destroy(m);
            foreach (var b in bullets) { b.t.gameObject.SetActive(false); bulletPool.Enqueue(b.t); }
            ledges.Clear(); goons.Clear(); spikes.Clear(); markers.Clear(); bullets.Clear();
            Random.InitState(System.Environment.TickCount);
            startY = 0f; maxY = 0f; pops = 0; combo = 0; bestCombo = 0; bonus = 0; shots = 0; landings = 0; dries = 0;
            ammo = MaxAmmo; nextMilestone = 50f; nextMarker = 25; aliveTime = 0f;
            var floor = SpawnLedge(0f, -0.2f, HalfWidth + 0.4f, LedgeKind.Floor);
            lastLedgeX = 0f; nextLedgeY = 3.3f;
            GenLevel(30f);
            pos = new Vector3(0, floor.y + PlayerR, 0); vel = Vector3.zero;
            ground = floor;
            camY = pos.y + 6.4f; camX = 0;
            player.gameObject.SetActive(true);
            player.position = pos; trail.Clear();
        }

        Ledge SpawnLedge(float x, float y, float halfW, LedgeKind kind)
        {
            var go = new GameObject("Ledge " + ledges.Count + " " + kind);
            go.transform.position = new Vector3(x, y, 0);
            var mat = kind == LedgeKind.Mover ? moverMat : kind == LedgeKind.Spring ? springMat : ledgeMat;
            if (kind == LedgeKind.Floor)
            {
                MeshKit.Obj("Slab", go.transform, MeshKit.Cube, ledgeMat, new Vector3(0, -1.5f, 0), new Vector3(halfW * 2f, 3f, 2.2f));
                MeshKit.Obj("Top", go.transform, MeshKit.Cube, ledgeTop, new Vector3(0, -0.06f, 0), new Vector3(halfW * 2f, 0.12f, 2.3f));
            }
            else
            {
                MeshKit.Obj("Slab", go.transform, MeshKit.Cube, mat, new Vector3(0, -0.22f, 0), new Vector3(halfW * 2f, 0.44f, 1.3f));
                MeshKit.Obj("Top", go.transform, MeshKit.Cube, ledgeTop, new Vector3(0, -0.04f, 0), new Vector3(halfW * 2f + 0.06f, 0.1f, 1.36f));
                MeshKit.Obj("CapL", go.transform, MeshKit.Sphere, mat, new Vector3(-halfW, -0.22f, 0), new Vector3(0.46f, 0.46f, 1.3f));
                MeshKit.Obj("CapR", go.transform, MeshKit.Sphere, mat, new Vector3(halfW, -0.22f, 0), new Vector3(0.46f, 0.46f, 1.3f));
                if (kind == LedgeKind.Spring)
                {
                    var c = MeshKit.Obj("Coil", go.transform, MeshKit.Torus, ledgeTop, new Vector3(0, 0.12f, 0), new Vector3(0.7f, 0.7f, 0.7f));
                    c.transform.localRotation = Quaternion.Euler(90, 0, 0);
                    MeshKit.Obj("Pad", go.transform, MeshKit.Cylinder, springMat, new Vector3(0, 0.22f, 0), new Vector3(0.6f, 0.04f, 0.6f));
                }
            }
            var l = new Ledge { t = go.transform, kind = kind, x = x, baseX = x, y = y, halfW = halfW, phase = Random.value * 6.28f };
            if (kind == LedgeKind.Mover)
            {
                l.amp = Random.Range(0.9f, 1.8f); l.speed = Random.Range(0.8f, 1.4f);
                l.baseX = Mathf.Clamp(x, -HalfWidth + halfW + l.amp + 0.1f, HalfWidth - halfW - l.amp - 0.1f);
                l.x = l.baseX;
            }
            ledges.Add(l);
            return l;
        }

        void SpawnGoon(Vector3 p)
        {
            var go = new GameObject("Goon " + goons.Count);
            go.transform.position = p;
            var body = MeshKit.Obj("Body", go.transform, MeshKit.Sphere, goonMat, Vector3.zero, new Vector3(0.82f, 0.74f, 0.74f)).transform;
            MeshKit.Obj("EyeL", body, MeshKit.Sphere, eyeMat, new Vector3(-0.17f, 0.1f, -0.42f), Vector3.one * 0.24f);
            MeshKit.Obj("EyeR", body, MeshKit.Sphere, eyeMat, new Vector3(0.17f, 0.1f, -0.42f), Vector3.one * 0.24f);
            MeshKit.Obj("PupL", body, MeshKit.Sphere, goonDark, new Vector3(-0.15f, 0.06f, -0.52f), Vector3.one * 0.11f);
            MeshKit.Obj("PupR", body, MeshKit.Sphere, goonDark, new Vector3(0.15f, 0.06f, -0.52f), Vector3.one * 0.11f);
            MeshKit.Obj("Mouth", body, MeshKit.Sphere, goonDark, new Vector3(0, -0.16f, -0.44f), new Vector3(0.22f, 0.08f, 0.1f));
            var knot = MeshKit.Obj("Knot", go.transform, MeshKit.Octa, goonMat, new Vector3(0, -0.45f, 0), Vector3.one * 0.1f);
            MeshKit.Obj("String", go.transform, MeshKit.Cube, ledgeTop, new Vector3(0, -0.75f, 0), new Vector3(0.03f, 0.5f, 0.03f));
            goons.Add(new Goon { t = go.transform, body = body, basePos = p, pos = p, phase = Random.value * 6.28f, amp = Random.Range(0.4f, 1.3f) });
        }

        void SpawnSpike(Vector3 p, float amp)
        {
            var go = new GameObject("Spike " + spikes.Count);
            go.transform.position = p;
            MeshKit.Obj("Core", go.transform, MeshKit.Sphere, spikeCore, Vector3.zero, Vector3.one * 0.62f);
            for (int i = 0; i < 8; i++)
            {
                float a = i * 45f;
                var s = MeshKit.Obj("Spine", go.transform, MeshKit.Octa, spikeMat, Quaternion.Euler(0, 0, a) * Vector3.up * 0.38f, new Vector3(0.12f, 0.3f, 0.12f));
                s.transform.localRotation = Quaternion.Euler(0, 0, a);
            }
            MeshKit.Obj("EyeL", go.transform, MeshKit.Sphere, eyeMat, new Vector3(-0.1f, 0.06f, -0.27f), Vector3.one * 0.12f);
            MeshKit.Obj("EyeR", go.transform, MeshKit.Sphere, eyeMat, new Vector3(0.1f, 0.06f, -0.27f), Vector3.one * 0.12f);
            spikes.Add(new Spike { t = go.transform, basePos = p, pos = p, phase = Random.value * 6.28f, amp = amp, r = 0.5f });
        }

        void GenLevel(float upTo)
        {
            while (nextLedgeY < upTo)
            {
                float h = nextLedgeY - startY;
                float halfW = Mathf.Lerp(1.35f, 0.8f, Mathf.Clamp01(h / 220f)) + Random.Range(-0.1f, 0.15f);
                float side = lastLedgeX > 0.4f ? -1f : lastLedgeX < -0.4f ? 1f : (Random.value < 0.5f ? -1f : 1f);
                if (Random.value < 0.2f) side = -side;
                float x = lastLedgeX + side * Random.Range(1.6f, 3.6f);
                float lim = HalfWidth - halfW - 0.15f;
                if (x > lim || x < -lim) x = lastLedgeX - side * Random.Range(1.6f, 3.0f);
                x = Mathf.Clamp(x, -lim, lim);
                var kind = LedgeKind.Normal;
                float r = Random.value;
                if (h > 15f && r < 0.1f) kind = LedgeKind.Spring;
                else if (h > 35f && r < 0.1f + Mathf.Min(0.3f, 0.12f + (h - 35f) / 400f)) kind = LedgeKind.Mover;
                float prevY = nextLedgeY - 3f;
                if (ledges.Count > 0) prevY = ledges[ledges.Count - 1].y;
                var l = SpawnLedge(x, nextLedgeY, halfW, kind);

                // goons float between ledges: shoot them (or bump them) for a shell
                if (h > 4f && Random.value < 0.62f)
                {
                    float gx = Mathf.Clamp(Mathf.Lerp(lastLedgeX, l.x, Random.Range(0.3f, 0.7f)) + Random.Range(-1.6f, 1.6f), -HalfWidth + 0.8f, HalfWidth - 0.8f);
                    SpawnGoon(new Vector3(gx, Mathf.Lerp(prevY, nextLedgeY, 0.5f) + Random.Range(-0.4f, 0.4f), 0));
                }
                // spike urchins from 20 m, away from the straight path between ledges
                if (h > 20f && Random.value < Mathf.Min(0.55f, 0.25f + (h - 20f) / 300f))
                {
                    float mid = (lastLedgeX + l.x) * 0.5f;
                    float sx = mid > 0 ? Random.Range(-HalfWidth + 0.7f, mid - 2.2f) : Random.Range(mid + 2.2f, HalfWidth - 0.7f);
                    sx = Mathf.Clamp(sx, -HalfWidth + 0.7f, HalfWidth - 0.7f);
                    if (Mathf.Abs(sx - mid) > 1.8f)
                        SpawnSpike(new Vector3(sx, Mathf.Lerp(prevY, nextLedgeY, Random.Range(0.35f, 0.75f)), 0), h > 60f ? Random.Range(0.3f, 0.9f) : 0f);
                }
                lastLedgeX = l.baseX;
                nextLedgeY += Random.Range(2.7f, 3.3f) + Mathf.Min(1.3f, h / 180f);
                while (startY + nextMarker < nextLedgeY)
                {
                    var mk = new GameObject("Marker " + nextMarker);
                    mk.transform.position = new Vector3(0, startY + nextMarker, 0.6f);
                    MeshKit.Obj("Line", mk.transform, MeshKit.Quad, markMat, Vector3.zero, new Vector3(HalfWidth * 2f, 0.35f, 1f));
                    var tgo = new GameObject("Label");
                    tgo.transform.SetParent(mk.transform, false);
                    tgo.transform.localPosition = new Vector3(HalfWidth - 1.6f, 0.42f, -0.3f);
                    var tm = tgo.AddComponent<TextMeshPro>();
                    tm.font = font; tm.fontSize = 4.2f; tm.text = nextMarker + " m"; tm.color = new Color(1f, 0.9f, 0.7f, 0.75f);
                    tm.alignment = TextAlignmentOptions.Right; tm.rectTransform.sizeDelta = new Vector2(3, 1);
                    markers.Add(mk);
                    nextMarker += 25;
                }
            }
        }

        // ---------- flow ----------
        void ShowTitle()
        {
            state = GameState.Title;
            titleScreen.SetActive(true); hud.SetActive(false); endScreen.SetActive(false);
        }

        public void StartRound()
        {
            if (state == GameState.Playing) return;
            state = GameState.Playing;
            titleScreen.SetActive(false); hud.SetActive(true); endScreen.SetActive(false);
            sfx.Music(true); sfx.StartJingle();
            hintT = 4f;
            Banner("SHOOT DOWN TO FLY UP!", "the kick throws you the other way", 1.8f);
        }

        void Die(string cause)
        {
            if (state != GameState.Playing) return;
            state = GameState.Dead; deadT = 0f; deathCause = cause;
            Burst(pos, HDR("#ff8a2a", 1.6f), 30, 8f);
            Confetti(pos, 30, 7f);
            player.gameObject.SetActive(false);
            aimLine.enabled = false; reticle.gameObject.SetActive(false);
            shake = 0.6f;
            sfx.Death(); sfx.MusicVolume(0.2f);
            Banner(cause == "spike" ? "OUCH, SPIKES!" : "TOO FAR DOWN!", "", 1.3f);
        }

        void ShowEnd()
        {
            state = GameState.Over; endT = 0f;
            int s = Score;
            bool newBest = s > best && s > 0;
            if (s > best) { best = s; try { PlayerPrefs.SetInt("popgun_best", best); PlayerPrefs.Save(); } catch { } }
            hud.SetActive(false); endScreen.SetActive(true);
            endHeight.text = Mathf.FloorToInt(Height) + " m";
            endPops.text = pops + " goons popped   ·   best combo x" + bestCombo;
            endScore.text = "SCORE  " + s.ToString("N0");
            endBest.text = newBest ? "NEW BEST!" : "BEST  " + best.ToString("N0");
            endBest.color = newBest ? Hex("#ffe14a") : new Color(1, 1, 1, 0.7f);
        }

        public static void Restart()
        {
            skipTitle = true;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        // ---------- input ----------
        Vector3 ScreenToWorld(Vector2 sp)
        {
            var ray = cam.ScreenPointToRay(new Vector3(sp.x, sp.y, 0));
            float t = -ray.origin.z / ray.direction.z;
            return ray.origin + ray.direction * t;
        }

        /// One press this frame (touch, click or key) and where it aims, as a world point.
        bool ReadPress(out Vector3 target)
        {
            target = pos + Vector3.down;
            var ts = Touchscreen.current;
            if (ts != null && ts.primaryTouch.press.wasPressedThisFrame)
            {
                lastTouch = Time.unscaledTime;
                target = ScreenToWorld(ts.primaryTouch.position.ReadValue());
                return true;
            }
            var m = Mouse.current;
            if (m != null && m.leftButton.wasPressedThisFrame && Time.unscaledTime - lastTouch > 0.6f)
            {
                target = ScreenToWorld(m.position.ReadValue());
                return true;
            }
            var k = Keyboard.current;
            if (k != null)
            {
                // keys name where you want to go; the gun fires the opposite way
                if (k.spaceKey.wasPressedThisFrame || k.upArrowKey.wasPressedThisFrame || k.wKey.wasPressedThisFrame) { target = pos + Vector3.down; return true; }
                if (k.leftArrowKey.wasPressedThisFrame || k.aKey.wasPressedThisFrame) { target = pos + new Vector3(0.8f, -1f, 0); return true; }
                if (k.rightArrowKey.wasPressedThisFrame || k.dKey.wasPressedThisFrame) { target = pos + new Vector3(-0.8f, -1f, 0); return true; }
                if (k.downArrowKey.wasPressedThisFrame || k.sKey.wasPressedThisFrame) { target = pos + Vector3.up; return true; }
            }
            return false;
        }

        void TrackPointer()
        {
            var m = Mouse.current;
            if (bot) return;
            if (m != null && Time.unscaledTime - lastTouch > 0.6f && Application.isFocused)
            {
                var w = ScreenToWorld(m.position.ReadValue());
                if (m.delta.ReadValue().sqrMagnitude > 0.01f) aimShow = 1.5f;
                aimPoint = w;
            }
        }

        // ---------- loop ----------
        void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, 1f / 30f);
            TrackPointer();
            bool pressed; Vector3 target;
            if (bot) pressed = BotThink(dt, out target);
            else pressed = ReadPress(out target);

            switch (state)
            {
                case GameState.Title:
                    if (pressed) StartRound();
                    break;
                case GameState.Playing:
                    aliveTime += dt;
                    if (pressed) Fire(target);
                    Simulate(dt);
                    if (pos.y < camY - viewHalfH - 0.8f) Die("fall");
                    break;
                case GameState.Dead:
                    deadT += dt;
                    if (deadT > 1.3f) ShowEnd();
                    break;
                case GameState.Over:
                    endT += dt;
                    if (pressed && endT > 0.6f) Restart();
                    break;
            }

            UpdateLedges(dt);
            UpdateGoons(dt);
            UpdateSpikes(dt);
            UpdateBullets(dt);
            UpdateVisuals(dt);
            UpdateCamera(dt);
            UpdateUI(dt);
            if (state == GameState.Playing) GenLevel(camY + 24f);
            Cull();
        }

        public void Fire(Vector3 target)
        {
            if (state != GameState.Playing) return;
            var d = target - pos; d.z = 0;
            if (d.sqrMagnitude < 0.04f) d = Vector3.down;
            d.Normalize();
            aim = d; aimPoint = target; aimShow = 1.2f;
            if (ammo <= 0)
            {
                dries++;
                sfx.Dry();
                Float(pos + Vector3.up * 0.9f, "EMPTY!", new Color(1f, 0.8f, 0.8f), 46);
                gunKick = 0.4f;
                return;
            }
            ammo--; shots++;
            // the kick: cancel some of the current motion, then shove the other way
            vel = vel * 0.3f + (-d) * Kick;
            if (vel.magnitude > MaxSpeed) vel = vel.normalized * MaxSpeed;
            if (ground != null) { ground = null; Burst(pos + Vector3.down * PlayerR, new Color(1f, 0.95f, 0.85f), 8, 3f); }
            var muzzle = pos + d * 1.0f;
            SpawnBullet(muzzle, d * BulletSpeed);
            Burst(muzzle, HDR("#ffd84a", 2.2f), 12, 5f);
            Burst(muzzle, HDR("#ffffff", 1.6f), 5, 2f);
            shake = Mathf.Max(shake, 0.16f);
            squash = 0.4f; gunKick = 1f;
            sfx.Pop(ammo);
            if (ammo == 0) Float(pos + Vector3.up * 1.0f, "LAST SHOT!", Hex("#ffb35c"), 40);
        }

        void SpawnBullet(Vector3 p, Vector3 v)
        {
            Transform t;
            if (bulletPool.Count > 0) { t = bulletPool.Dequeue(); t.gameObject.SetActive(true); }
            else
            {
                t = MeshKit.Obj("Cork", null, MeshKit.Capsule, corkMat, p, new Vector3(0.22f, 0.2f, 0.22f)).transform;
                var tr = t.gameObject.AddComponent<TrailRenderer>();
                tr.sharedMaterial = trailMat; tr.time = 0.12f; tr.widthMultiplier = 0.22f; tr.minVertexDistance = 0.05f;
                var g = new Gradient();
                g.SetKeys(new[] { new GradientColorKey(HDR("#ffe14a", 1.5f), 0), new GradientColorKey(HDR("#ff8a2a", 1f), 1) }, new[] { new GradientAlphaKey(0.9f, 0), new GradientAlphaKey(0, 1) });
                tr.colorGradient = g;
            }
            t.position = p;
            t.rotation = Quaternion.FromToRotation(Vector3.up, v);
            var trl = t.GetComponent<TrailRenderer>(); if (trl) trl.Clear();
            bullets.Add(new Bullet { t = t, pos = p, vel = v, life = 0.55f });
        }

        void Land(Ledge l, float impact)
        {
            ground = l; landings++;
            vel = Vector3.zero;
            pos.y = l.y + PlayerR;
            squash = Mathf.Clamp(impact / 20f, 0.15f, 0.5f);
            sfx.Land(impact);
            Burst(pos + Vector3.down * PlayerR, new Color(1f, 0.95f, 0.85f), 6, 2.5f);
            if (combo >= 2) { combo = 0; }
            combo = 0;
            if (ammo < MaxAmmo)
            {
                ammo = MaxAmmo;
                sfx.Reload();
                Float(pos + Vector3.up * 0.9f, "RELOAD", Hex("#9dffd8"), 42);
            }
            if (l.kind == LedgeKind.Spring)
            {
                ground = null;
                vel = Vector3.up * 19f;
                l.pulse = 1f;
                sfx.Spring();
                Float(l.Top + Vector3.up * 0.8f, "BOING!", Hex("#ff8ac4"), 56);
                Burst(l.Top, HDR("#ff5fa8", 1.6f), 14, 5f);
                return;
            }
            if (l.kind != LedgeKind.Floor && !l.touched) l.crumble = 1.7f;
            l.touched = true;
        }

        void Simulate(float dt)
        {
            const int steps = 4;
            float h = dt / steps;
            for (int i = 0; i < steps; i++)
            {
                if (ground != null)
                {
                    if (ground.falling) { ground = null; }
                    else { pos.x = Mathf.Clamp(pos.x, ground.x - ground.halfW - 0.1f, ground.x + ground.halfW + 0.1f); pos.y = ground.y + PlayerR; vel = Vector3.zero; continue; }
                }
                var prev = pos;
                vel.y += Gravity * h;
                vel.x *= 1f - 0.5f * h;
                pos += vel * h;

                // one-way ledges: land when falling onto the top
                if (vel.y <= 0f)
                {
                    foreach (var l in ledges)
                    {
                        if (l.falling) continue;
                        float top = l.y + PlayerR;
                        if (prev.y >= top - 0.06f && pos.y < top && Mathf.Abs(pos.x - l.x) < l.halfW + PlayerR * 0.6f)
                        {
                            float impact = -vel.y;
                            pos.y = top;
                            Land(l, impact);
                            break;
                        }
                    }
                    if (ground != null) continue;
                }

                float lim = HalfWidth - PlayerR;
                if (pos.x > lim || pos.x < -lim)
                {
                    float s = Mathf.Sign(pos.x);
                    pos.x = s * lim;
                    if (vel.x * s > 0)
                    {
                        if (Mathf.Abs(vel.x) > 3f) { sfx.Wall(); Burst(pos + Vector3.right * s * PlayerR, HDR("#ffb35c", 1.5f), 6, 3f); shake = Mathf.Max(shake, 0.08f); }
                        vel.x = -vel.x * 0.55f;
                    }
                }
            }
            if (vel.magnitude > MaxSpeed) vel = vel.normalized * MaxSpeed;

            // goons: bump into one and it pops too (and bounces you up a little if you were falling)
            foreach (var g in goons)
            {
                if (g.dead) continue;
                if ((g.pos - pos).sqrMagnitude < (PlayerR + 0.45f) * (PlayerR + 0.45f))
                {
                    PopGoon(g, true);
                    if (vel.y < 8f) vel.y = 10f;
                }
            }
            foreach (var s in spikes)
                if ((s.pos - pos).sqrMagnitude < (PlayerR + s.r * 0.8f) * (PlayerR + s.r * 0.8f)) { Die("spike"); return; }

            maxY = Mathf.Max(maxY, pos.y - PlayerR);
        }

        void PopGoon(Goon g, bool bumped)
        {
            g.dead = true;
            pops++; combo++;
            if (combo > bestCombo) bestCombo = combo;
            int pts = 10 * combo;
            bonus += pts;
            ammo = Mathf.Min(MaxAmmo, ammo + 1);
            sfx.Goon(combo);
            Confetti(g.pos, 26, 6f);
            Burst(g.pos, HDR("#b6ff7a", 1.6f), 10, 5f);
            Float(g.pos + Vector3.up * 0.5f, "+" + pts, Hex("#ffe14a"), 60);
            Float(g.pos + Vector3.down * 0.2f, "+1 SHELL", Hex("#9dffd8"), 36);
            if (combo >= 2) { ShowCombo(); sfx.Combo(combo); }
            shake = Mathf.Max(shake, 0.12f);
            g.t.gameObject.SetActive(false);
        }

        void UpdateLedges(float dt)
        {
            float t = Time.time;
            foreach (var l in ledges)
            {
                float oldX = l.x;
                if (l.kind == LedgeKind.Mover && !l.falling) l.x = l.baseX + Mathf.Sin(t * l.speed + l.phase) * l.amp;
                if (ground == l && state == GameState.Playing) pos.x += l.x - oldX;
                l.pulse = Mathf.Max(0, l.pulse - dt * 3f);
                Vector3 jitter = Vector3.zero;
                if (l.crumble > 0f && !l.falling)
                {
                    l.crumble -= dt;
                    if (l.crumble < 0.8f) jitter = (Vector3)Random.insideUnitCircle * 0.05f * (1f - l.crumble / 0.8f + 0.3f);
                    if (l.crumble <= 0f)
                    {
                        l.falling = true; l.vy = 0f;
                        sfx.Crack();
                        Burst(l.Top, Hex("#fff3d6"), 10, 3f);
                        if (ground == l) ground = null;
                    }
                }
                if (l.falling) { l.vy += Gravity * 0.6f * dt; l.y += l.vy * dt; }
                l.t.position = new Vector3(l.x, l.y, 0) + jitter;
                l.t.localScale = new Vector3(1f + l.pulse * 0.15f, 1f - l.pulse * 0.3f, 1f);
                if (l.falling) l.t.rotation = Quaternion.Euler(0, 0, Mathf.Clamp(l.vy * -1.5f, 0, 25f) * (l.phase > 3.14f ? 1 : -1));
            }
        }

        void UpdateGoons(float dt)
        {
            float t = Time.time;
            foreach (var g in goons)
            {
                if (g.dead) continue;
                g.pos = g.basePos + new Vector3(Mathf.Sin(t * 0.9f + g.phase) * g.amp, Mathf.Sin(t * 2.1f + g.phase) * 0.18f, 0);
                g.t.position = g.pos;
                float s = 1f + Mathf.Sin(t * 5f + g.phase) * 0.05f;
                g.body.localScale = new Vector3(0.82f * s, 0.74f / s, 0.74f);
                g.t.rotation = Quaternion.Euler(0, 0, Mathf.Sin(t * 1.7f + g.phase) * 10f);
            }
        }

        void UpdateSpikes(float dt)
        {
            float t = Time.time;
            foreach (var s in spikes)
            {
                s.pos = s.basePos + Vector3.right * Mathf.Sin(t * 1.2f + s.phase) * s.amp;
                s.t.position = s.pos;
                s.t.rotation = Quaternion.Euler(0, 0, t * 60f + s.phase * 30f);
            }
        }

        void UpdateBullets(float dt)
        {
            for (int i = bullets.Count - 1; i >= 0; i--)
            {
                var b = bullets[i];
                b.life -= dt;
                var prev = b.pos;
                b.pos += b.vel * dt;
                bool kill = b.life <= 0f || Mathf.Abs(b.pos.x) > HalfWidth;
                if (Mathf.Abs(b.pos.x) > HalfWidth) Burst(new Vector3(Mathf.Sign(b.pos.x) * HalfWidth, b.pos.y, 0), HDR("#ffd84a", 1.5f), 5, 3f);
                if (!kill)
                {
                    foreach (var g in goons)
                    {
                        if (g.dead) continue;
                        if (SegDist(prev, b.pos, g.pos) < 0.62f) { PopGoon(g, false); kill = true; break; }
                    }
                }
                if (!kill)
                {
                    foreach (var s in spikes)
                        if (SegDist(prev, b.pos, s.pos) < s.r) { Burst(b.pos, HDR("#ff3b5c", 1.5f), 6, 3f); kill = true; break; }
                }
                if (!kill)
                {
                    foreach (var l in ledges)
                        if (!l.falling && Mathf.Abs(b.pos.x - l.x) < l.halfW + 0.2f && b.pos.y < l.y && b.pos.y > l.y - 0.45f) { Burst(b.pos, Hex("#fff3d6"), 5, 2.5f); kill = true; break; }
                }
                if (kill) { b.t.gameObject.SetActive(false); bulletPool.Enqueue(b.t); bullets.RemoveAt(i); continue; }
                b.t.position = b.pos;
            }
        }

        static float SegDist(Vector3 a, Vector3 b, Vector3 p)
        {
            var ab = b - a; float l2 = ab.sqrMagnitude;
            float t = l2 < 1e-6f ? 0f : Mathf.Clamp01(Vector3.Dot(p - a, ab) / l2);
            return (a + ab * t - p).magnitude;
        }

        void Cull()
        {
            float lim = camY - viewHalfH - 6f;
            for (int i = ledges.Count - 1; i >= 0; i--)
                if (ledges[i].y < lim && ledges[i] != ground) { Destroy(ledges[i].t.gameObject); ledges.RemoveAt(i); }
            for (int i = goons.Count - 1; i >= 0; i--)
                if (goons[i].basePos.y < lim) { Destroy(goons[i].t.gameObject); goons.RemoveAt(i); }
            for (int i = spikes.Count - 1; i >= 0; i--)
                if (spikes[i].basePos.y < lim) { Destroy(spikes[i].t.gameObject); spikes.RemoveAt(i); }
            for (int i = markers.Count - 1; i >= 0; i--)
                if (markers[i].transform.position.y < lim) { Destroy(markers[i]); markers.RemoveAt(i); }
        }

        void UpdateVisuals(float dt)
        {
            player.position = pos + Vector3.back * 0.75f;
            squash = Mathf.MoveTowards(squash, 0f, dt * 1.8f);
            gunKick = Mathf.MoveTowards(gunKick, 0f, dt * 5f);
            // lean with the motion; stretch along speed
            float lean = Mathf.Clamp(-vel.x * 2.2f, -25f, 25f);
            visual.localRotation = Quaternion.Slerp(visual.localRotation, Quaternion.Euler(0, 0, lean), dt * 10f);
            float st = ground != null ? 1f : 1f + Mathf.Clamp01(vel.magnitude / MaxSpeed) * 0.14f;
            float sq = 1f - squash * 0.45f;
            visual.localScale = new Vector3(1f / Mathf.Sqrt(st * sq), st * sq, 1f) * 1.55f;

            // gun follows the aim
            Vector3 ad = aim;
            if (!bot && aimShow > 0f && state == GameState.Playing) { var d = aimPoint - pos; d.z = 0; if (d.sqrMagnitude > 0.05f) ad = d.normalized; }
            float ang = Mathf.Atan2(ad.y, ad.x) * Mathf.Rad2Deg;
            gunPivot.localRotation = Quaternion.Slerp(gunPivot.localRotation, Quaternion.Euler(0, 0, ang), dt * 20f);
            gun.localPosition = Vector3.left * gunKick * 0.25f;
            gun.localScale = new Vector3(1f, ad.x < 0 ? -1f : 1f, 1f);

            aimShow = Mathf.Max(0f, aimShow - dt);
            bool showAim = state == GameState.Playing && aimShow > 0f;
            aimLine.enabled = showAim; reticle.gameObject.SetActive(showAim);
            if (showAim)
            {
                var a = Mathf.Clamp01(aimShow / 0.4f);
                aimLine.SetPosition(0, pos + ad * 0.9f);
                aimLine.SetPosition(1, pos + ad * 4.5f);
                aimLine.startColor = new Color(1, 1, 1, 0.5f * a);
                reticle.position = new Vector3(aimPoint.x, aimPoint.y, -0.3f);
                reticle.localScale = Vector3.one * (0.6f + Mathf.Sin(Time.time * 10f) * 0.04f) * (0.6f + 0.4f * a);
            }
        }

        void UpdateCamera(float dt)
        {
            float dist = Mathf.Clamp((HalfWidth + 0.45f) / (Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * Mathf.Min(cam.aspect, 0.5625f)), 15f, 24f);
            viewHalfH = dist * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            // the camera only ever goes up: fall below the screen and the run is over
            float target = pos.y + 1.2f;
            if (state == GameState.Playing || state == GameState.Title) { if (target > camY) camY = Mathf.Lerp(camY, target, 1f - Mathf.Exp(-dt * 5f)); }
            camX = Mathf.Lerp(camX, pos.x * 0.08f, 1f - Mathf.Exp(-dt * 3f));
            shake = Mathf.Max(0, shake - dt * 1.8f);
            var off = (Vector3)(Random.insideUnitCircle * shake * 0.35f);
            cam.transform.position = new Vector3(camX, camY, -dist) + off;
            backdrop.position = new Vector3(0, camY, 14f);
            backMat.SetFloat("_CamY", camY);
            wallL.position = new Vector3(0, Mathf.Round(camY / 4f) * 4f, 0);
            wallR.position = wallL.position;
        }

        // ---------- fx ----------
        void Burst(Vector3 at, Color c, int n, float speed)
        {
            var ep = new ParticleSystem.EmitParams();
            for (int i = 0; i < n; i++)
            {
                ep.position = at + (Vector3)(Random.insideUnitCircle * 0.12f);
                var v = Random.insideUnitSphere; v.z *= 0.3f;
                ep.velocity = v.normalized * speed * Random.Range(0.4f, 1f);
                ep.startColor = c;
                ep.startSize = Random.Range(0.1f, 0.26f);
                ep.startLifetime = Random.Range(0.3f, 0.6f);
                sparks.Emit(ep, 1);
            }
        }

        static readonly string[] confColors = { "#ffe14a", "#ff5fa8", "#4fd3ff", "#9dffd8", "#b27cff", "#ff8a2a" };
        void Confetti(Vector3 at, int n, float speed)
        {
            var ep = new ParticleSystem.EmitParams();
            for (int i = 0; i < n; i++)
            {
                ep.position = at + (Vector3)(Random.insideUnitCircle * 0.2f);
                var v = Random.insideUnitSphere; v.z *= 0.2f; v.y = Mathf.Abs(v.y) * 0.8f + 0.2f;
                ep.velocity = v.normalized * speed * Random.Range(0.5f, 1f);
                ep.startColor = Hex(confColors[Random.Range(0, confColors.Length)]);
                ep.startSize = Random.Range(0.12f, 0.22f);
                ep.startLifetime = Random.Range(0.6f, 1.1f);
                ep.rotation = Random.Range(0f, 360f);
                confetti.Emit(ep, 1);
            }
        }

        // ---------- UI ----------
        void BuildUI()
        {
            var cgo = new GameObject("UI", typeof(RectTransform));
            canvas = cgo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = cgo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080, 1920);
            scaler.matchWidthOrHeight = 0f; // scale by width: nothing clips on narrow phones
            cgo.AddComponent<GraphicRaycaster>();
            canvasRt = (RectTransform)cgo.transform;

            hud = new GameObject("HUD", typeof(RectTransform)); hud.transform.SetParent(cgo.transform, false); UIKit.Stretch((RectTransform)hud.transform);
            heightText = UIKit.Text("Height", hud.transform, "0 m", 128, Color.white, new Vector2(0.5f, 1f), new Vector2(0, -150), new Vector2(800, 150));
            bestText = UIKit.Text("Best", hud.transform, "", 40, new Color(1f, 0.9f, 0.8f, 0.9f), new Vector2(0.5f, 1f), new Vector2(0, -245), new Vector2(900, 60));
            shellIcons = new Image[MaxAmmo];
            for (int i = 0; i < MaxAmmo; i++)
            {
                var bg = UIKit.Img("ShellSlot" + i, hud.transform, UIKit.Rounded, new Color(0, 0, 0, 0.35f), new Vector2(0.5f, 0f), new Vector2((i - 1.5f) * 96f, 120), new Vector2(70, 110));
                shellIcons[i] = UIKit.Img("Shell" + i, bg.transform, UIKit.Rounded, Hex("#ffd84a"), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(48, 86));
            }
            comboText = UIKit.Text("Combo", hud.transform, "", 84, Hex("#ff8ac4"), new Vector2(0.5f, 1f), new Vector2(0, -360), new Vector2(900, 110));
            hintText = UIKit.Text("Hint", hud.transform, "TAP BELOW PIP TO FLY UP", 50, Hex("#fff3d6"), new Vector2(0.5f, 0f), new Vector2(0, 260), new Vector2(1000, 80));

            bannerText = UIKit.Text("Banner", cgo.transform, "", 92, Color.white, new Vector2(0.5f, 0.5f), new Vector2(0, 300), new Vector2(1060, 130));
            bannerSub = UIKit.Text("BannerSub", cgo.transform, "", 44, new Color(1f, 0.92f, 0.85f), new Vector2(0.5f, 0.5f), new Vector2(0, 215), new Vector2(1000, 70));

            // title
            titleScreen = new GameObject("Title", typeof(RectTransform)); titleScreen.transform.SetParent(cgo.transform, false); UIKit.Stretch((RectTransform)titleScreen.transform);
            UIKit.Img("Glow", titleScreen.transform, UIKit.Glow, new Color(1f, 0.55f, 0.25f, 0.4f), new Vector2(0.5f, 1f), new Vector2(0, -430), new Vector2(1100, 700));
            UIKit.Text("T1", titleScreen.transform, "POPGUN", 200, Hex("#ffd84a"), new Vector2(0.5f, 1f), new Vector2(0, -330), new Vector2(1060, 230));
            UIKit.Text("T2", titleScreen.transform, "PEAK", 200, Hex("#ff8ac4"), new Vector2(0.5f, 1f), new Vector2(0, -530), new Vector2(1060, 230));
            UIKit.Img("HowPanel", titleScreen.transform, UIKit.Rounded, new Color(0.1f, 0.02f, 0.12f, 0.72f), new Vector2(0.5f, 0f), new Vector2(0, 745), new Vector2(1000, 470));
            UIKit.Text("How1", titleScreen.transform, "TAP to shoot: the kick flies you", 52, Color.white, new Vector2(0.5f, 0f), new Vector2(0, 900), new Vector2(1040, 70));
            UIKit.Text("How1b", titleScreen.transform, "the other way", 52, Color.white, new Vector2(0.5f, 0f), new Vector2(0, 835), new Vector2(1040, 70));
            UIKit.Text("How2", titleScreen.transform, "4 shells · reload on a ledge", 48, Hex("#9dffd8"), new Vector2(0.5f, 0f), new Vector2(0, 750), new Vector2(1000, 70));
            UIKit.Text("How3", titleScreen.transform, "pop goons for more · don't fall!", 48, Hex("#b6ff7a"), new Vector2(0.5f, 0f), new Vector2(0, 680), new Vector2(1000, 70));
            tapText = UIKit.Text("Tap", titleScreen.transform, "TAP TO START", 76, Hex("#ffe14a"), new Vector2(0.5f, 0f), new Vector2(0, 560), new Vector2(1000, 90));
            if (best > 0) UIKit.Text("TBest", titleScreen.transform, "BEST  " + best.ToString("N0"), 42, new Color(1f, 0.9f, 0.8f, 0.9f), new Vector2(0.5f, 0f), new Vector2(0, 480), new Vector2(800, 60));

            // end
            endScreen = new GameObject("End", typeof(RectTransform)); endScreen.transform.SetParent(cgo.transform, false); UIKit.Stretch((RectTransform)endScreen.transform);
            var panel = UIKit.Img("Panel", endScreen.transform, UIKit.Rounded, new Color(0.13f, 0.04f, 0.16f, 0.9f), new Vector2(0.5f, 0.5f), new Vector2(0, 60), new Vector2(860, 900));
            UIKit.Text("ETitle", panel.transform, "PIP REACHED", 54, new Color(1f, 0.9f, 0.8f), new Vector2(0.5f, 1f), new Vector2(0, -110), new Vector2(800, 80));
            endHeight = UIKit.Text("EHeight", panel.transform, "0 m", 170, Hex("#ffd84a"), new Vector2(0.5f, 1f), new Vector2(0, -270), new Vector2(820, 210));
            endPops = UIKit.Text("EPops", panel.transform, "", 42, Hex("#b6ff7a"), new Vector2(0.5f, 1f), new Vector2(0, -420), new Vector2(820, 70));
            endScore = UIKit.Text("EScore", panel.transform, "", 74, Color.white, new Vector2(0.5f, 1f), new Vector2(0, -540), new Vector2(820, 100));
            endBest = UIKit.Text("EBest", panel.transform, "", 50, Color.white, new Vector2(0.5f, 1f), new Vector2(0, -640), new Vector2(820, 80));
            endTap = UIKit.Text("ETap", panel.transform, "TAP TO CLIMB AGAIN", 54, Hex("#ffe14a"), new Vector2(0.5f, 0f), new Vector2(0, 110), new Vector2(820, 80));
        }

        void Banner(string big, string sub, float seconds)
        {
            bannerText.text = big; bannerSub.text = sub; bannerT = seconds;
            bannerText.transform.localScale = Vector3.one * 1.4f;
        }

        void ShowCombo()
        {
            comboText.text = "COMBO x" + combo;
            comboT = 1.1f;
            comboText.transform.localScale = Vector3.one * 1.5f;
        }

        void Float(Vector3 world, string text, Color c, float size)
        {
            var t = floatPool.Count > 0 ? floatPool.Dequeue() : UIKit.Text("Float", canvas.transform, "", size, c, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(600, 100));
            t.gameObject.SetActive(true);
            t.text = text; t.color = c; t.fontSize = size;
            floats.Add((t, world, 0f));
        }

        void UpdateUI(float dt)
        {
            if (state == GameState.Playing)
            {
                heightText.text = Mathf.FloorToInt(Height) + " m";
                bestText.text = best > 0 ? "BEST " + best.ToString("N0") + "   ·   SCORE " + Score.ToString("N0") : "SCORE " + Score.ToString("N0");
                for (int i = 0; i < MaxAmmo; i++)
                {
                    bool full = i < ammo;
                    shellIcons[i].color = full ? Hex("#ffd84a") : new Color(1, 1, 1, 0.12f);
                    float target = full ? 1f : 0.8f;
                    shellIcons[i].transform.localScale = Vector3.Lerp(shellIcons[i].transform.localScale, Vector3.one * target, dt * 12f);
                }
                if (Height >= nextMilestone)
                {
                    Banner(Mathf.RoundToInt(nextMilestone) + " M!", nextMilestone >= 100 ? "ledges are getting smaller" : "keep popping", 1.4f);
                    sfx.Milestone();
                    Confetti(pos + Vector3.up * 2f, 40, 8f);
                    nextMilestone += 50f;
                }
                hintT -= dt;
                hintText.gameObject.SetActive(hintT > 0f && Height < 6f);
                if (hintText.gameObject.activeSelf) hintText.alpha = 0.6f + 0.4f * Mathf.Sin(Time.time * 6f);
            }

            if (bannerT > 0f)
            {
                bannerT -= dt;
                float a = Mathf.Clamp01(bannerT / 0.3f);
                bannerText.alpha = a; bannerSub.alpha = a;
                bannerText.transform.localScale = Vector3.Lerp(bannerText.transform.localScale, Vector3.one, dt * 12f);
            }
            else { bannerText.alpha = 0; bannerSub.alpha = 0; }

            if (comboT > 0f)
            {
                comboT -= dt;
                comboText.alpha = Mathf.Clamp01(comboT / 0.3f);
                comboText.transform.localScale = Vector3.Lerp(comboText.transform.localScale, Vector3.one, dt * 12f);
            }
            else comboText.alpha = 0f;

            if (state == GameState.Title) tapText.alpha = 0.6f + 0.4f * Mathf.Sin(Time.time * 5f);
            if (state == GameState.Over) endTap.alpha = endT > 0.6f ? 0.6f + 0.4f * Mathf.Sin(Time.time * 5f) : 0.2f;

            for (int i = floats.Count - 1; i >= 0; i--)
            {
                var f = floats[i];
                f.age += dt;
                if (f.age > 0.9f) { f.t.gameObject.SetActive(false); floatPool.Enqueue(f.t); floats.RemoveAt(i); continue; }
                var sp = cam.WorldToScreenPoint(f.world + Vector3.up * f.age * 1.4f);
                RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRt, sp, null, out var lp);
                f.t.rectTransform.anchoredPosition = lp;
                f.t.alpha = 1f - Mathf.Clamp01((f.age - 0.5f) / 0.4f);
                f.t.transform.localScale = Vector3.one * (1f + Mathf.Max(0, 0.15f - f.age) * 3f);
                floats[i] = f;
            }
        }

        // ---------- bot (playtests and filming) ----------
        public float botSkill = 1f;
        float groundT;
        bool BotThink(float dt, out Vector3 target)
        {
            target = pos + Vector3.down;
            botCool -= dt;
            if (ground != null) groundT += dt; else groundT = 0f;
            if (state == GameState.Title) { if (botCool <= 0f) { botCool = 0.5f; return true; } return false; }
            if (state != GameState.Playing || botCool > 0f) return false;
            float feet = pos.y - PlayerR;

            // the next ledge to reach: the lowest standing ledge clearly above the feet
            Ledge next = null;
            foreach (var l in ledges)
            {
                if (l.falling || l == ground || l.kind == LedgeKind.Floor) continue;
                if (l.y < feet + 0.5f) continue;
                if (next == null || l.y < next.y) next = l;
            }
            // a ledge right below that we are already falling onto
            Ledge under = null;
            if (ground == null && vel.y < 0f)
                foreach (var l in ledges)
                    if (!l.falling && l.y < feet && l.y > feet - 3.5f && Mathf.Abs(pos.x + vel.x * 0.25f - l.x) < l.halfW + 0.1f && (l.crumble < 0f || l.crumble > 0.6f)) { under = l; break; }

            // a goon below or beside: shooting it pays a shell back and pushes us up
            Goon shootable = null;
            foreach (var g in goons)
            {
                if (g.dead) continue;
                var d = g.pos - pos;
                if (d.magnitude < 5f && d.y < -0.4f && Mathf.Abs(d.x) < 3f) { shootable = g; break; }
            }

            bool go;
            if (ground != null) go = groundT > 0.22f;
            else if (under != null && ammo < MaxAmmo) go = false;
            else go = next != null && vel.y < 2.5f && feet < next.y + 0.5f;
            if (!go && ground == null && ammo > 0 && !PathSafe(vel)) go = true;
            if (!go || ammo <= 0) return false;

            if (shootable != null && ammo > 1 && vel.y < 4f && PathSafe(vel * 0.3f - (shootable.pos - pos).normalized * Kick))
            {
                target = shootable.pos; botCool = 0.2f; return true;
            }
            if (next == null) return false;
            // try aims around straight-down and keep the safe one that brings us closest to the next ledge
            var goal = new Vector3(next.x, next.y + 1.2f, 0);
            float bestS = float.MaxValue; Vector3 bestD = Vector3.zero;
            for (int i = -6; i <= 6; i++)
            {
                float a = i * 10f * Mathf.Deg2Rad;
                var up = new Vector3(Mathf.Sin(a), Mathf.Cos(a), 0);
                var v = vel * 0.3f + up * Kick;
                if (!PathSafe(v)) continue;
                // closest approach of the flight to the goal
                float sc = float.MaxValue; var p = pos; var vv = v;
                for (int s = 0; s < 30; s++) { vv.y += Gravity * 0.04f; p += vv * 0.04f; sc = Mathf.Min(sc, (p - goal).sqrMagnitude + (p.y < goal.y ? 2f : 0f)); }
                if (sc < bestS) { bestS = sc; bestD = up; }
            }
            if (bestD == Vector3.zero) return false;
            target = pos - bestD * 2f;
            botCool = 0.2f;
            return true;
        }

        bool PathSafe(Vector3 v)
        {
            var p = pos;
            for (int s = 0; s < 30; s++)
            {
                v.y += Gravity * 0.04f; p += v * 0.04f;
                if (Mathf.Abs(p.x) > HalfWidth - PlayerR) { p.x = Mathf.Sign(p.x) * (HalfWidth - PlayerR); v.x = -v.x * 0.55f; }
                foreach (var sp in spikes) if ((sp.pos - p).sqrMagnitude < 1.3f * 1.3f) return false;
            }
            return true;
        }
    }
}
