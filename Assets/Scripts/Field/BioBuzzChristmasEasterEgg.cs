using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using BioBuzzSim.Game;

namespace BioBuzzSim.Field
{
    /// <summary>
    /// Self-contained, zero-physics-interference Christmas Easter Egg for BioBuzzSim:
    /// - Auto-enables during Christmas season (Dec 24 - Dec 26) and can be toggled anytime via F12.
    /// - 100% standalone-build safe: clones materials from primitive's built-in URP Lit material
    ///   (never fails on stripped shaders) and strips all colliders from decorative geometry.
    /// - Includes:
    ///   1. Mini Santa Hats with bobbing pom-poms on every active VESPA robot (Solo & 1..4 in 2v2)
    ///   2. Four decorated pine Christmas Trees with glowing stars & gift boxes at outer arena corners
    ///   3. Twinkling festive fairy-light string hugging the outer top lip of the 12x12 ft field walls
    ///   4. Gentle stadium snowfall particle system (Mesh-rendered, visibility-friendly)
    ///   5. Synthesized 44.1 kHz Jingle Bells glockenspiel + sleigh-bell chime on every Hive Tip (+20)
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public class BioBuzzChristmasEasterEgg : MonoBehaviour
    {
        private const string ManualTogglePrefsKey = "BioBuzzSim_ChristmasOverride";
        private const int SampleRate = 44100;

        public static bool IsActive { get; private set; }
        public static event Action<bool> OnChristmasModeChanged;
        public static event Action OnChristmas2026LaunchCelebration;

        private BioBuzzMatchManager matchManager;
        private GameObject decorRoot;
        private ParticleSystem snowParticles;
        private AudioSource chimeSource;
        private AudioClip jinglePhraseA;
        private AudioClip jinglePhraseB;
        private AudioClip toggleBellClip;
        private AudioClip launchFanfareClip;
        private int jingleIndex;
        private bool launchCelebrationTriggered;
        private bool pendingLaunchCelebration;
        private float launchCelebrationAtTime;
        private readonly List<ParticleSystem> celebrationBursts = new List<ParticleSystem>(6);
        private readonly List<float> celebrationWaveTimes = new List<float>(3);

        private Shader urpLitShader;
        private Mesh coneMesh;
        private Mesh sphereMesh;
        private Mesh cubeMesh;

        private readonly List<Material> createdMaterials = new List<Material>(16);
        private readonly List<Renderer> twinkleBulbs = new List<Renderer>(64);
        private readonly List<Color> twinkleBaseColors = new List<Color>(64);
        private readonly List<float> twinklePhases = new List<float>(64);
        private readonly List<SantaHatHandle> placedHats = new List<SantaHatHandle>(8);

        private Material matHatRed;
        private Material matHatWhite;
        private Material matPineGreen;
        private Material matTrunkBrown;
        private Material matGoldStar;
        private Material matGiftRed;
        private Material matGiftGreen;
        private Material matSnowFlake;

        private float lastHiveChimeTime = -10f;
        private bool builtVisuals;

        private struct SantaHatHandle
        {
            public Transform PomPivot;
            public float PhaseOffset;
        }

        private void Awake()
        {
            matchManager = GetComponent<BioBuzzMatchManager>() ?? FindAnyObjectByType<BioBuzzMatchManager>();
            IsActive = ResolveInitialActiveState();
        }

        private void Start()
        {
            CreateChimeAudio();
            if (matchManager != null)
            {
                matchManager.OnAllianceHiveTipScored += HandleAllianceHiveTip;
                matchManager.OnHiveTipScored += HandleSoloHiveTip;
            }

            if (IsActive)
            {
                EnsureVisualsBuilt();
                SetVisualsVisible(true);
            }
            OnChristmasModeChanged?.Invoke(IsActive);

            if (IsChristmas2026Day())
            {
                pendingLaunchCelebration = true;
                launchCelebrationAtTime = Time.unscaledTime + 0.85f;
            }
        }

        private void OnDestroy()
        {
            if (matchManager != null)
            {
                matchManager.OnAllianceHiveTipScored -= HandleAllianceHiveTip;
                matchManager.OnHiveTipScored -= HandleSoloHiveTip;
            }

            placedHats.Clear();

            for (int i = 0; i < createdMaterials.Count; i++)
            {
                if (createdMaterials[i] != null) Destroy(createdMaterials[i]);
            }
            createdMaterials.Clear();

            if (coneMesh != null) Destroy(coneMesh);
            if (decorRoot != null) Destroy(decorRoot);
            IsActive = false;
        }

        private void Update()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.f12Key.wasPressedThisFrame)
            {
                bool shiftHeld = (kb.leftShiftKey != null && kb.leftShiftKey.isPressed) ||
                                 (kb.rightShiftKey != null && kb.rightShiftKey.isPressed);
                if (shiftHeld)
                {
                    // Hidden preview shortcut so the 2026-12-25 launch celebration can be previewed before release
                    Trigger2026LaunchCelebration(forceReplay: true);
                }
                else
                {
                    ToggleChristmasMode();
                }
            }

            if (pendingLaunchCelebration && Time.unscaledTime >= launchCelebrationAtTime)
            {
                pendingLaunchCelebration = false;
                Trigger2026LaunchCelebration(forceReplay: false);
            }

            if (celebrationWaveTimes.Count > 0)
            {
                float now = Time.unscaledTime;
                for (int i = celebrationWaveTimes.Count - 1; i >= 0; i--)
                {
                    if (now >= celebrationWaveTimes[i])
                    {
                        celebrationWaveTimes.RemoveAt(i);
                        EmitCelebrationWave();
                    }
                }
            }

            if (!IsActive) return;

            AnimateTwinkleLights();
            AnimateSantaHats();
        }

        public static bool IsChristmas2026Day()
        {
            DateTime now = DateTime.Now;
            return now.Year == 2026 && now.Month == 12 && now.Day == 25;
        }

        public static bool IsChristmasSeasonNow()
        {
            DateTime now = DateTime.Now;
            return now.Month == 12 && now.Day >= 24 && now.Day <= 26;
        }

        public void Trigger2026LaunchCelebration(bool forceReplay = false)
        {
            if (launchCelebrationTriggered && !forceReplay) return;
            launchCelebrationTriggered = true;

            if (!IsActive)
            {
                IsActive = true;
                EnsureVisualsBuilt();
                SetVisualsVisible(true);
                OnChristmasModeChanged?.Invoke(true);
            }
            else
            {
                EnsureVisualsBuilt();
            }

            EnsureCelebrationBurstsBuilt();
            EmitCelebrationWave();
            celebrationWaveTimes.Clear();
            celebrationWaveTimes.Add(Time.unscaledTime + 0.75f);
            celebrationWaveTimes.Add(Time.unscaledTime + 1.55f);

            PlayChime(launchFanfareClip, 0.62f, 1.0f);
            OnChristmas2026LaunchCelebration?.Invoke();
        }

        private void EnsureCelebrationBurstsBuilt()
        {
            if (celebrationBursts.Count > 0 || decorRoot == null) return;

            // 5 festive burst origins: 4 Christmas tree tops + arena center sky
            Vector3[] origins =
            {
                new Vector3( 0.00f, 2.35f,  0.00f),
                new Vector3(-2.48f, 1.65f, -2.48f),
                new Vector3(-2.48f, 1.65f,  2.48f),
                new Vector3( 2.48f, 1.65f, -2.48f),
                new Vector3( 2.48f, 1.65f,  2.48f)
            };

            Color[] burstColors =
            {
                new Color(1.0f, 0.85f, 0.22f, 1f), // Christmas Gold
                new Color(1.0f, 0.22f, 0.24f, 1f), // Festive Red
                new Color(0.22f, 0.94f, 0.44f, 1f), // Pine Emerald
                new Color(0.35f, 0.85f, 1.0f, 1f), // Winter Frost
                new Color(1.0f, 0.96f, 0.84f, 1f)  // Starlight White
            };

            for (int i = 0; i < origins.Length; i++)
            {
                var go = new GameObject($"ChristmasCelebrationBurst_{i}");
                go.transform.SetParent(decorRoot.transform, false);
                go.transform.position = origins[i];

                var ps = go.AddComponent<ParticleSystem>();
                var main = ps.main;
                main.playOnAwake = false;
                main.loop = false;
                main.duration = 2.5f;
                main.startLifetime = new ParticleSystem.MinMaxCurve(1.6f, 2.6f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(1.6f, 3.4f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.042f, 0.082f);
                main.startRotation3D = true;
                main.startRotationX = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.startRotationY = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.startRotationZ = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.gravityModifier = 0.42f;
                main.maxParticles = 120;
                main.simulationSpace = ParticleSystemSimulationSpace.World;

                var emission = ps.emission;
                emission.enabled = false;

                var shape = ps.shape;
                shape.enabled = true;
                shape.shapeType = i == 0 ? ParticleSystemShapeType.Sphere : ParticleSystemShapeType.Cone;
                shape.radius = 0.12f;
                if (i != 0)
                {
                    shape.angle = 36f;
                    go.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
                }

                var rot = ps.rotationOverLifetime;
                rot.enabled = true;
                rot.separateAxes = true;
                rot.x = new ParticleSystem.MinMaxCurve(-5f, 5f);
                rot.y = new ParticleSystem.MinMaxCurve(-6f, 6f);
                rot.z = new ParticleSystem.MinMaxCurve(-5f, 5f);

                var sizeOverLife = ps.sizeOverLifetime;
                sizeOverLife.enabled = true;
                sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0.05f));

                var psr = go.GetComponent<ParticleSystemRenderer>();
                if (psr != null)
                {
                    psr.renderMode = ParticleSystemRenderMode.Mesh;
                    psr.mesh = (i % 2 == 0) ? cubeMesh : sphereMesh;
                    Color c = burstColors[i % burstColors.Length];
                    psr.sharedMaterial = MakeMat(c, 0.70f, c * 1.45f);
                    psr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    psr.receiveShadows = false;
                }

                celebrationBursts.Add(ps);
            }
        }

        private void EmitCelebrationWave()
        {
            for (int i = 0; i < celebrationBursts.Count; i++)
            {
                if (celebrationBursts[i] != null)
                {
                    celebrationBursts[i].Emit(i == 0 ? 34 : 20);
                }
            }
        }

        private static bool ResolveInitialActiveState()
        {
            // During Dec 24-26, always enable automatically on launch unless user toggled it off in-session.
            if (IsChristmasSeasonNow()) return true;
            return PlayerPrefs.GetInt(ManualTogglePrefsKey, 0) == 1;
        }

        public void ToggleChristmasMode()
        {
            IsActive = !IsActive;
            if (!IsChristmasSeasonNow())
            {
                PlayerPrefs.SetInt(ManualTogglePrefsKey, IsActive ? 1 : 0);
                PlayerPrefs.Save();
            }

            if (IsActive)
            {
                EnsureVisualsBuilt();
                SetVisualsVisible(true);
            }
            else
            {
                SetVisualsVisible(false);
            }

            PlayChime(toggleBellClip, IsActive ? 0.55f : 0.35f, IsActive ? 1.0f : 0.82f);
            OnChristmasModeChanged?.Invoke(IsActive);
        }

        private void HandleSoloHiveTip(int _)
        {
            PlayHiveJingleIfActive();
        }

        private void HandleAllianceHiveTip(bool _, int __)
        {
            PlayHiveJingleIfActive();
        }

        private void PlayHiveJingleIfActive()
        {
            if (!IsActive) return;
            if (Time.unscaledTime - lastHiveChimeTime < 0.35f) return;
            lastHiveChimeTime = Time.unscaledTime;

            AudioClip clip = (jingleIndex++ % 2 == 0) ? jinglePhraseA : jinglePhraseB;
            PlayChime(clip, 0.52f, 1.0f);
        }

        private void PlayChime(AudioClip clip, float relVol, float pitch)
        {
            if (chimeSource == null || clip == null) return;
            float master = matchManager != null ? matchManager.MasterVolume : 0.8f;
            if (master <= 0.001f) return;
            chimeSource.pitch = pitch;
            chimeSource.PlayOneShot(clip, Mathf.Clamp01(relVol * master));
        }

        private void EnsureVisualsBuilt()
        {
            if (builtVisuals) return;
            builtVisuals = true;

            CaptureBuiltinPrimitivesAndTemplateMaterial();
            BuildPaletteMaterials();

            decorRoot = new GameObject("BioBuzz_ChristmasDecor");
            BuildCornerTreesAndGifts();
            BuildPerimeterFairyLights();
            BuildStadiumSnowfall();
            BuildMonitorSantaHats();
        }

        private void SetVisualsVisible(bool visible)
        {
            if (decorRoot != null) decorRoot.SetActive(visible);
            if (snowParticles != null)
            {
                if (visible) snowParticles.Play();
                else snowParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
        }

        private void CaptureBuiltinPrimitivesAndTemplateMaterial()
        {
            var tmpCube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cubeMesh = tmpCube.GetComponent<MeshFilter>()?.sharedMesh;
            Destroy(tmpCube);

            var tmpSphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sphereMesh = tmpSphere.GetComponent<MeshFilter>()?.sharedMesh;
            Destroy(tmpSphere);

            urpLitShader = FindLiveUrpLitShader();
            coneMesh = CreateConeMesh(16, 0.5f, 1.0f);
        }

        private static Shader FindLiveUrpLitShader()
        {
            // 1. Grab the live, guaranteed-compiled URP/Lit shader directly from an active scene renderer.
            //    (CreatePrimitive uses legacy Built-in Standard in standalone builds, which renders magenta in URP!)
            var renderers = FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude);
            for (int i = 0; i < renderers.Length; i++)
            {
                var mat = renderers[i] != null ? renderers[i].sharedMaterial : null;
                var sh = mat != null ? mat.shader : null;
                if (sh != null && sh.name == "Universal Render Pipeline/Lit")
                {
                    return sh;
                }
            }

            // 2. Fallback to URP RenderPipelineAsset's default material shader
            var rp = UnityEngine.Rendering.GraphicsSettings.defaultRenderPipeline;
            if (rp != null && rp.defaultMaterial != null && rp.defaultMaterial.shader != null)
            {
                return rp.defaultMaterial.shader;
            }

            // 3. Final fallback by shader name
            return Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Universal Render Pipeline/Simple Lit");
        }

        private Material MakeMat(Color baseColor, float smoothness = 0.35f, Color? emission = null)
        {
            if (urpLitShader == null) urpLitShader = FindLiveUrpLitShader();
            if (urpLitShader == null) return null;

            Material m = new Material(urpLitShader);

            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", baseColor);
            if (m.HasProperty("_Color")) m.SetColor("_Color", baseColor);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0.05f);

            if (emission.HasValue && m.HasProperty("_EmissionColor"))
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emission.Value);
            }

            createdMaterials.Add(m);
            return m;
        }

        private void BuildPaletteMaterials()
        {
            matHatRed = MakeMat(new Color(0.84f, 0.09f, 0.12f, 1f), 0.28f, new Color(0.18f, 0.01f, 0.01f, 1f));
            matHatWhite = MakeMat(new Color(0.96f, 0.96f, 0.98f, 1f), 0.15f, new Color(0.16f, 0.16f, 0.18f, 1f));
            matPineGreen = MakeMat(new Color(0.08f, 0.34f, 0.16f, 1f), 0.20f);
            matTrunkBrown = MakeMat(new Color(0.32f, 0.19f, 0.10f, 1f), 0.10f);
            matGoldStar = MakeMat(new Color(1.0f, 0.85f, 0.22f, 1f), 0.70f, new Color(1.25f, 0.95f, 0.18f, 1f));
            matGiftRed = MakeMat(new Color(0.82f, 0.12f, 0.16f, 1f), 0.45f);
            matGiftGreen = MakeMat(new Color(0.10f, 0.55f, 0.28f, 1f), 0.45f);
            matSnowFlake = MakeMat(new Color(0.95f, 0.98f, 1.0f, 1f), 0.10f, new Color(0.85f, 0.92f, 1.0f, 1f));
        }

        private GameObject AddDecorPart(string name, Transform parent, Mesh mesh, Material mat, Vector3 localPos, Vector3 localScale, Quaternion localRot, bool castShadows = false)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.transform.localScale = localScale;

            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            if (mat != null) mr.sharedMaterial = mat;
            mr.shadowCastingMode = castShadows
                ? UnityEngine.Rendering.ShadowCastingMode.On
                : UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return go;
        }

        // ---------------------------------------------------------------------
        // 1. FOUR CORNER CHRISTMAS TREES + WRAPPED GIFTS (OUTSIDE 12x12 FT WALLS)
        // ---------------------------------------------------------------------

        private void BuildCornerTreesAndGifts()
        {
            // Field inner walls end at +-1.83m; corners at (+-2.48, 0, +-2.48) are cleanly outside walls & driver desks
            Vector3[] corners =
            {
                new Vector3(-2.48f, 0f, -2.48f),
                new Vector3(-2.48f, 0f,  2.48f),
                new Vector3( 2.48f, 0f, -2.48f),
                new Vector3( 2.48f, 0f,  2.48f)
            };

            Color[] ornamentColors =
            {
                new Color(1.0f, 0.20f, 0.22f, 1f),
                new Color(1.0f, 0.84f, 0.18f, 1f),
                new Color(0.24f, 0.82f, 1.0f, 1f),
                new Color(0.32f, 0.95f, 0.45f, 1f)
            };

            for (int c = 0; c < corners.Length; c++)
            {
                var treeRoot = new GameObject($"ChristmasTree_{c}");
                treeRoot.transform.SetParent(decorRoot.transform, false);
                treeRoot.transform.position = corners[c];

                // Base trunk
                AddDecorPart("Trunk", treeRoot.transform, cubeMesh, matTrunkBrown,
                    new Vector3(0f, 0.13f, 0f), new Vector3(0.14f, 0.26f, 0.14f), Quaternion.identity, castShadows: true);

                // Three layered pine tiers
                AddDecorPart("TierBottom", treeRoot.transform, coneMesh, matPineGreen,
                    new Vector3(0f, 0.24f, 0f), new Vector3(0.86f, 0.62f, 0.86f), Quaternion.identity, castShadows: true);
                AddDecorPart("TierMid", treeRoot.transform, coneMesh, matPineGreen,
                    new Vector3(0f, 0.62f, 0f), new Vector3(0.66f, 0.56f, 0.66f), Quaternion.Euler(0f, 22f, 0f), castShadows: true);
                AddDecorPart("TierTop", treeRoot.transform, coneMesh, matPineGreen,
                    new Vector3(0f, 0.98f, 0f), new Vector3(0.44f, 0.48f, 0.44f), Quaternion.Euler(0f, 45f, 0f), castShadows: true);

                // Glowing dual-diamond star topper
                AddDecorPart("StarA", treeRoot.transform, cubeMesh, matGoldStar,
                    new Vector3(0f, 1.50f, 0f), new Vector3(0.11f, 0.11f, 0.11f), Quaternion.Euler(45f, 0f, 45f));
                AddDecorPart("StarB", treeRoot.transform, cubeMesh, matGoldStar,
                    new Vector3(0f, 1.50f, 0f), new Vector3(0.11f, 0.11f, 0.11f), Quaternion.Euler(0f, 45f, 45f));

                // 8 twinkling ornaments spiraling up the tree
                for (int o = 0; o < 8; o++)
                {
                    float frac = o / 8f;
                    float y = 0.36f + frac * 0.88f;
                    float radius = Mathf.Lerp(0.36f, 0.13f, frac);
                    float ang = (o * 1.85f) + c * 1.1f;
                    Vector3 pos = new Vector3(Mathf.Cos(ang) * radius, y, Mathf.Sin(ang) * radius);

                    Color col = ornamentColors[(o + c) % ornamentColors.Length];
                    Material bulbMat = MakeMat(col, 0.65f, col * 0.95f);
                    var orb = AddDecorPart($"Ornament_{o}", treeRoot.transform, sphereMesh, bulbMat,
                        pos, new Vector3(0.058f, 0.058f, 0.058f), Quaternion.identity);
                    RegisterTwinkleBulb(orb.GetComponent<Renderer>(), col, (c * 1.3f) + (o * 0.7f));
                }

                // Two little wrapped gift boxes nestled on the arena-facing side of the tree
                Vector3 inward = (-corners[c]).normalized;
                Vector3 side = new Vector3(-inward.z, 0f, inward.x);
                BuildGiftBox(treeRoot.transform, inward * 0.34f + side * 0.14f, 0.19f, matGiftRed, matGoldStar, 18f + c * 15f);
                BuildGiftBox(treeRoot.transform, inward * 0.28f - side * 0.20f, 0.15f, matGiftGreen, matGiftRed, -24f + c * 12f);
            }
        }

        private void BuildGiftBox(Transform parent, Vector3 localPos, float size, Material boxMat, Material ribbonMat, float yawDeg)
        {
            var gift = new GameObject("GiftBox");
            gift.transform.SetParent(parent, false);
            gift.transform.localPosition = new Vector3(localPos.x, size * 0.5f, localPos.z);
            gift.transform.localRotation = Quaternion.Euler(0f, yawDeg, 0f);

            AddDecorPart("Box", gift.transform, cubeMesh, boxMat, Vector3.zero, new Vector3(size, size, size), Quaternion.identity);
            AddDecorPart("RibbonX", gift.transform, cubeMesh, ribbonMat, Vector3.zero, new Vector3(size * 1.04f, size * 1.03f, size * 0.20f), Quaternion.identity);
            AddDecorPart("RibbonZ", gift.transform, cubeMesh, ribbonMat, Vector3.zero, new Vector3(size * 0.20f, size * 1.03f, size * 1.04f), Quaternion.identity);
        }

        // ---------------------------------------------------------------------
        // 2. TWINKLING PERIMETER FAIRY LIGHTS (OUTER TOP RIM OF 12x12 FT WALLS)
        // ---------------------------------------------------------------------

        private void BuildPerimeterFairyLights()
        {
            var lightsRoot = new GameObject("PerimeterFairyLights");
            lightsRoot.transform.SetParent(decorRoot.transform, false);

            // Outer lip of FTC perimeter wall: half-size = 1.86m, top rail height = 0.32m
            const float outer = 1.875f;
            const float y = 0.322f;
            const int perSide = 9;

            Color[] palette =
            {
                new Color(1.0f, 0.22f, 0.20f, 1f), // Festive red
                new Color(1.0f, 0.84f, 0.24f, 1f), // Warm gold
                new Color(0.24f, 0.92f, 0.42f, 1f), // Pine emerald
                new Color(0.32f, 0.82f, 1.0f, 1f)   // Winter ice blue
            };

            int idx = 0;
            for (int side = 0; side < 4; side++)
            {
                for (int i = 0; i < perSide; i++)
                {
                    float t = (i + 0.5f) / perSide;
                    float span = Mathf.Lerp(-outer + 0.12f, outer - 0.12f, t);
                    Vector3 pos;
                    switch (side)
                    {
                        case 0: pos = new Vector3(span, y, outer); break;
                        case 1: pos = new Vector3(outer, y, -span); break;
                        case 2: pos = new Vector3(-span, y, -outer); break;
                        default: pos = new Vector3(-outer, y, span); break;
                    }

                    Color col = palette[idx % palette.Length];
                    Material m = MakeMat(col, 0.70f, col * 1.1f);
                    var bulb = AddDecorPart($"Bulb_{idx}", lightsRoot.transform, sphereMesh, m,
                        pos, new Vector3(0.032f, 0.032f, 0.032f), Quaternion.identity);
                    RegisterTwinkleBulb(bulb.GetComponent<Renderer>(), col, idx * 0.45f);
                    idx++;
                }
            }
        }

        private void RegisterTwinkleBulb(Renderer rend, Color baseColor, float phase)
        {
            if (rend == null) return;
            twinkleBulbs.Add(rend);
            twinkleBaseColors.Add(baseColor);
            twinklePhases.Add(phase);
        }

        private void AnimateTwinkleLights()
        {
            float t = Time.unscaledTime;
            for (int i = 0; i < twinkleBulbs.Count; i++)
            {
                Renderer r = twinkleBulbs[i];
                if (r == null) continue;
                Material m = r.sharedMaterial;
                if (m == null || !m.HasProperty("_EmissionColor")) continue;

                float wave = 0.55f + 0.45f * Mathf.Sin(t * 2.6f + twinklePhases[i]);
                float intensity = 0.35f + wave * 1.15f;
                m.SetColor("_EmissionColor", twinkleBaseColors[i] * intensity);
            }
        }

        // ---------------------------------------------------------------------
        // 3. SANTA HATS PERCHED SNUGLY ON SCORING TABLE MONITOR CORNERS
        // ---------------------------------------------------------------------

        private void BuildMonitorSantaHats()
        {
            var renderers = FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude);
            int hatIdx = 0;

            for (int i = 0; i < renderers.Length; i++)
            {
                MeshRenderer mr = renderers[i];
                if (mr == null || !mr.gameObject.name.StartsWith("MonitorBezel", StringComparison.Ordinal)) continue;

                // Drape each Santa hat snugly onto the outer top corner of the monitor bezel (zero floating gap)
                Bounds b = mr.bounds;
                Transform mt = mr.transform;
                bool isLeftMonitor = mr.gameObject.name.EndsWith("-1", StringComparison.Ordinal);
                float cornerSign = isLeftMonitor ? -1f : 1f;

                Vector3 cornerOffset = mt.right * (cornerSign * 0.20f);
                Vector3 hatPos = new Vector3(
                    b.center.x + cornerOffset.x,
                    b.max.y - 0.018f,
                    b.center.z + cornerOffset.z);

                Quaternion baseYaw = Quaternion.LookRotation(mt.forward, Vector3.up);
                Quaternion tilt = Quaternion.Euler(-8f, 0f, -cornerSign * 22f);

                var hatRoot = new GameObject($"MonitorSantaHat_{hatIdx}");
                hatRoot.transform.SetParent(decorRoot.transform, false);
                hatRoot.transform.position = hatPos;
                hatRoot.transform.rotation = baseYaw * tilt;

                // White fluffy brim hugging the monitor corner
                AddDecorPart("HatBrim", hatRoot.transform, sphereMesh, matHatWhite,
                    new Vector3(0f, 0.018f, 0f), new Vector3(0.175f, 0.052f, 0.145f), Quaternion.identity);

                // Red tapered cone body
                AddDecorPart("HatCone", hatRoot.transform, coneMesh, matHatRed,
                    new Vector3(0f, 0.026f, 0f), new Vector3(0.148f, 0.205f, 0.132f), Quaternion.Euler(-12f, 0f, -cornerSign * 8f));

                // Drooping tip + gently swaying white pom-pom
                var pomPivot = new GameObject("HatPomPivot");
                pomPivot.transform.SetParent(hatRoot.transform, false);
                pomPivot.transform.localPosition = new Vector3(cornerSign * 0.028f, 0.220f, -0.044f);
                AddDecorPart("HatPom", pomPivot.transform, sphereMesh, matHatWhite,
                    new Vector3(cornerSign * 0.008f, 0.012f, -0.012f), new Vector3(0.052f, 0.052f, 0.052f), Quaternion.identity);

                placedHats.Add(new SantaHatHandle
                {
                    PomPivot = pomPivot.transform,
                    PhaseOffset = hatIdx * 1.6f
                });
                hatIdx++;
            }
        }

        private void AnimateSantaHats()
        {
            float t = Time.unscaledTime;
            for (int i = 0; i < placedHats.Count; i++)
            {
                SantaHatHandle h = placedHats[i];
                if (h.PomPivot == null) continue;
                float sway = Mathf.Sin(t * 2.4f + h.PhaseOffset) * 5.5f;
                h.PomPivot.localRotation = Quaternion.Euler(sway * 0.6f, 0f, sway);
            }
        }

        // ---------------------------------------------------------------------
        // 4. GENTLE STADIUM SNOWFALL (STANDALONE-SAFE MESH PARTICLES)
        // ---------------------------------------------------------------------

        private void BuildStadiumSnowfall()
        {
            var snowGo = new GameObject("ChristmasSnowfall");
            snowGo.transform.SetParent(decorRoot.transform, false);
            snowGo.transform.position = new Vector3(0f, 4.4f, 0f);

            snowParticles = snowGo.AddComponent<ParticleSystem>();
            var main = snowParticles.main;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(5.2f, 7.4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.45f, 0.85f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.016f, 0.032f);
            main.maxParticles = 140;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = 0.02f;

            var emission = snowParticles.emission;
            emission.enabled = true;
            emission.rateOverTime = 20f;

            var shape = snowParticles.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(9.5f, 0.4f, 9.5f);
            shape.rotation = new Vector3(90f, 0f, 0f);

            var vel = snowParticles.velocityOverLifetime;
            vel.enabled = true;
            vel.x = new ParticleSystem.MinMaxCurve(-0.18f, 0.18f);
            vel.y = new ParticleSystem.MinMaxCurve(-0.72f, -0.45f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.18f, 0.18f);

            var noise = snowParticles.noise;
            noise.enabled = true;
            noise.strength = 0.22f;
            noise.frequency = 0.38f;
            noise.scrollSpeed = 0.25f;

            var psr = snowGo.GetComponent<ParticleSystemRenderer>();
            if (psr != null)
            {
                psr.renderMode = ParticleSystemRenderMode.Mesh;
                psr.mesh = sphereMesh != null ? sphereMesh : cubeMesh;
                if (matSnowFlake != null) psr.sharedMaterial = matSnowFlake;
                psr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                psr.receiveShadows = false;
            }
        }

        // ---------------------------------------------------------------------
        // 5. PROCEDURAL 44.1 KHZ JINGLE BELLS + SLEIGH-BELL SHIMMER AUDIO
        // ---------------------------------------------------------------------

        private void CreateChimeAudio()
        {
            chimeSource = gameObject.AddComponent<AudioSource>();
            chimeSource.playOnAwake = false;
            chimeSource.spatialBlend = 0f;

            // Phrase A: "Jin-gle bells!" (E5, E5, E5)
            jinglePhraseA = SynthesizeJingleClip("XmasJingleA",
                new[] { 659.25f, 659.25f, 659.25f },
                new[] { 0.00f, 0.15f, 0.30f },
                new[] { 0.18f, 0.18f, 0.42f },
                0.78f);

            // Phrase B: "Jin-gle all the way!" (E5, G5, C5, D5, E5)
            jinglePhraseB = SynthesizeJingleClip("XmasJingleB",
                new[] { 659.25f, 783.99f, 523.25f, 587.33f, 659.25f },
                new[] { 0.00f, 0.14f, 0.28f, 0.42f, 0.56f },
                new[] { 0.18f, 0.18f, 0.18f, 0.18f, 0.45f },
                1.08f);

            // Quick toggle sparkle (C6 -> E6 -> G6)
            toggleBellClip = SynthesizeJingleClip("XmasToggle",
                new[] { 1046.50f, 1318.51f, 1567.98f },
                new[] { 0.00f, 0.07f, 0.14f },
                new[] { 0.20f, 0.22f, 0.34f },
                0.55f);

            // 2026-12-25 Launch-Day Fanfare: "We Wish You a Merry Christmas" opening motif
            // D5(587.33), G5(783.99), G5, A5(880.00), G5, F#5(739.99), E5(659.25), E5, A5, B5(987.77), C6(1046.50)
            launchFanfareClip = SynthesizeJingleClip("Xmas2026LaunchFanfare",
                new[] { 587.33f, 783.99f, 783.99f, 880.00f, 783.99f, 739.99f, 659.25f, 659.25f, 1046.50f },
                new[] { 0.00f,   0.22f,   0.46f,   0.60f,   0.74f,   0.88f,   1.02f,   1.26f,   1.52f },
                new[] { 0.22f,   0.24f,   0.15f,   0.15f,   0.15f,   0.15f,   0.24f,   0.26f,   0.68f },
                2.28f);
        }

        private static AudioClip SynthesizeJingleClip(string name, float[] freqs, float[] starts, float[] durs, float totalSec)
        {
            int totalSamples = Mathf.Max(1, Mathf.RoundToInt(totalSec * SampleRate));
            float[] data = new float[totalSamples];
            System.Random rng = new System.Random(20261225);

            for (int n = 0; n < freqs.Length; n++)
            {
                int s0 = Mathf.RoundToInt(starts[n] * SampleRate);
                int len = Mathf.RoundToInt(durs[n] * SampleRate);
                float f = freqs[n];

                for (int i = 0; i < len && (s0 + i) < totalSamples; i++)
                {
                    float t = i / (float)SampleRate;
                    float env = Mathf.Min(1f, t / 0.006f) * Mathf.Exp(-t * 7.5f);
                    // Glockenspiel fundamental + bright 2nd & 3rd bell overtones
                    float bell = Mathf.Sin(2f * Mathf.PI * f * t) * 0.62f
                               + Mathf.Sin(2f * Mathf.PI * (f * 2.0f) * t) * 0.24f * Mathf.Exp(-t * 5f)
                               + Mathf.Sin(2f * Mathf.PI * (f * 3.01f) * t) * 0.12f * Mathf.Exp(-t * 11f);
                    // Subtle metallic sleigh-bell shimmer on note attack
                    float shimmer = ((float)rng.NextDouble() * 2f - 1f) * 0.08f * Mathf.Exp(-t * 32f);
                    data[s0 + i] += (bell + shimmer) * env * 0.55f;
                }
            }

            for (int i = 0; i < totalSamples; i++)
            {
                data[i] = Mathf.Clamp(data[i], -0.95f, 0.95f);
            }

            AudioClip clip = AudioClip.Create(name, totalSamples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        // ---------------------------------------------------------------------
        // PROCEDURAL CONE MESH (BASE AT Y=0, APEX AT Y=HEIGHT)
        // ---------------------------------------------------------------------

        private static Mesh CreateConeMesh(int segments, float radius, float height)
        {
            var mesh = new Mesh { name = "ProceduralChristmasCone" };
            int vertCount = segments + 2; // ring + apex + base center
            var verts = new Vector3[vertCount];
            var tris = new int[segments * 6];

            int apexIdx = segments;
            int baseCenterIdx = segments + 1;
            verts[apexIdx] = new Vector3(0f, height, 0f);
            verts[baseCenterIdx] = Vector3.zero;

            for (int i = 0; i < segments; i++)
            {
                float ang = (i / (float)segments) * Mathf.PI * 2f;
                verts[i] = new Vector3(Mathf.Cos(ang) * radius, 0f, Mathf.Sin(ang) * radius);

                int next = (i + 1) % segments;
                // Side face (CCW outward)
                tris[i * 3 + 0] = i;
                tris[i * 3 + 1] = apexIdx;
                tris[i * 3 + 2] = next;

                // Bottom cap
                int bOff = segments * 3 + i * 3;
                tris[bOff + 0] = baseCenterIdx;
                tris[bOff + 1] = i;
                tris[bOff + 2] = next;
            }

            mesh.vertices = verts;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
