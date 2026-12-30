using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace BioBuzzSim.Editor
{
    /// <summary>
    /// Integrates high-detail Blender-authored GLB arena & field fixture assemblies into BioBuzzArena.unity
    /// without altering any existing PhysX colliders, HivePivotBalancer physics, or AprilTag quads.
    /// Also rebuilds BioBuzzVolumeProfile (ACES + Bloom + ColorAdjustments + Vignette) and indoor ReflectionProbe.
    /// </summary>
    public static class BioBuzzBlenderAssetIntegrator
    {
        private const string ScenePath = "Assets/Scenes/BioBuzzArena.unity";
        private const string VenueGlbPath = "Assets/Models/Arena/Arena_Venue_Pro.glb";
        private const string FieldGlbPath = "Assets/Models/Arena/Arena_FieldFixtures_Pro.glb";
        private const string FlowerGlbPath = "Assets/Models/Arena/Flower_Hardware_Pro.glb";
        private const string HiveCoreGlbPath = "Assets/Models/Arena/Hive_Core_Pro.glb";
        private const string VolumeProfilePath = "Assets/Settings/BioBuzzVolumeProfile.asset";
        private const string MonitorTexPath = "Assets/Textures/Arena/ScoringMonitorUI.png";
        private const string MonitorMatPath = "Assets/Materials/Arena/ScoringMonitorUI.mat";
        private const string BakedMatDir = "Assets/Materials/Arena/BlenderPro";
        private static readonly Dictionary<string, Material> BakedMatCache = new Dictionary<string, Material>();

        [MenuItem("BioBuzzSim/Integrate Blender Pro Arena Assets")]
        public static void Run()
        {
            BakedMatCache.Clear();
            Directory.CreateDirectory(BakedMatDir);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            if (!scene.IsValid())
            {
                Debug.LogError("[BLENDER_INT] Failed to open BioBuzzArena.unity");
                return;
            }

            // 1. Ensure ScoringMonitorUI material exists
            Material monitorMat = CreateOrUpdateMonitorMaterial();
            Material bannerMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Arena/BioBuzzBanner.mat");
            Material scoreboardMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Arena/ArenaScoreboard.mat");

            // 2. Integrate Venue_Gymnasium -> Blender_Venue_Pro
            IntegrateVenue(bannerMat, scoreboardMat, monitorMat);

            // 3. Integrate Field Static Fixtures -> CenterFrame, PerimeterWalls, ScoringElementTrays
            IntegrateFieldFixtures();

            // 4. Integrate Flower Hardware onto all 4 Flowers (keeping EVERY FlowerPipe_* / CageGuide_* collider intact!)
            IntegrateFlowers();

            // 5. Integrate Hive Core Hardware onto RedHive & BlueHive (moves live with HivePivotBalancer!)
            IntegrateHiveCores();

            // 6. Rebuild broken BioBuzzVolumeProfile.asset + add Indoor ReflectionProbe + enable Camera PostProcessing
            RebuildPostProcessingAndLighting();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("[BLENDER_INT] INTEGRATION_COMPLETE_OK");
        }

        public static void BuildWin64Standalone()
        {
            Run();
            string ver = PlayerSettings.bundleVersion;
            string outDir = Path.Combine(@"E:\FTC BIOBUZZ\Builds", $"BioBuzzSim_v{ver}");
            if (Directory.Exists(outDir)) Directory.Delete(outDir, true);
            Directory.CreateDirectory(outDir);
            string exePath = Path.Combine(outDir, "BioBuzzSim.exe");

            var opts = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = exePath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            };
            var report = BuildPipeline.BuildPlayer(opts);
            Debug.Log($"[BUILD_WIN64] result={report.summary.result} errors={report.summary.totalErrors} warnings={report.summary.totalWarnings} bytes={report.summary.totalSize} path={exePath}");
            if (report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
            {
                EditorApplication.Exit(1);
            }
        }

        private static Material CreateOrUpdateMonitorMaterial()
        {
            var texImporter = AssetImporter.GetAtPath(MonitorTexPath) as TextureImporter;
            if (texImporter != null)
            {
                texImporter.textureType = TextureImporterType.Default;
                texImporter.sRGBTexture = true;
                texImporter.anisoLevel = 8;
                texImporter.SaveAndReimport();
            }

            Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(MonitorTexPath);
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(MonitorMatPath);
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            if (mat == null)
            {
                mat = new Material(lit);
                AssetDatabase.CreateAsset(mat, MonitorMatPath);
            }
            else if (lit != null)
            {
                mat.shader = lit;
            }

            if (tex != null)
            {
                mat.SetTexture("_BaseMap", tex);
                mat.SetTexture("_EmissionMap", tex);
            }
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Metallic", 0.05f);
            mat.SetFloat("_Smoothness", 0.85f);
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", new Color(0.75f, 0.82f, 0.90f, 1f));
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void IntegrateVenue(Material bannerMat, Material scoreboardMat, Material monitorMat)
        {
            GameObject venueRoot = GameObject.Find("Venue_Gymnasium");
            if (venueRoot == null)
            {
                Debug.LogError("[BLENDER_INT] Venue_Gymnasium not found!");
                return;
            }

            // Disable old boxy primitive visual children (KEEP GymMapleFloor & CompetitionApron!)
            var keepNames = new HashSet<string> { "GymMapleFloor", "CompetitionApron", "Blender_Venue_Pro" };
            for (int i = 0; i < venueRoot.transform.childCount; i++)
            {
                Transform ch = venueRoot.transform.GetChild(i);
                if (!keepNames.Contains(ch.name))
                {
                    ch.gameObject.SetActive(false);
                }
            }

            GameObject inst = ReplaceOrSpawnGlb(venueRoot.transform, "Blender_Venue_Pro", VenueGlbPath);
            if (inst == null) return;

            // Assign crisp Unity textured materials onto the UV-mapped display quads
            foreach (var mr in inst.GetComponentsInChildren<MeshRenderer>(true))
            {
                string n = mr.gameObject.name;
                if (n == "Scoreboard_ScreenFace" && scoreboardMat != null)
                {
                    mr.sharedMaterial = scoreboardMat;
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                }
                else if ((n == "ScoringTable_BannerFace" || n == "WallBanner_NorthLeft_Face" ||
                          n == "WallBanner_NorthRight_Face" || n == "WallBanner_EastCenter_Face") && bannerMat != null)
                {
                    mr.sharedMaterial = bannerMat;
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                }
                else if ((n == "ScoringMonitor_Screen_L" || n == "ScoringMonitor_Screen_R") && monitorMat != null)
                {
                    mr.sharedMaterial = monitorMat;
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                }
            }

            Debug.Log("[BLENDER_INT] Integrated Venue_Gymnasium -> Blender_Venue_Pro");
        }

        private static void IntegrateFieldFixtures()
        {
            GameObject fieldRoot = GameObject.Find("BIOBUZZ_Field");
            if (fieldRoot == null)
            {
                Debug.LogError("[BLENDER_INT] BIOBUZZ_Field not found!");
                return;
            }

            // 1. CenterFrame_Assembly: hide old boxy cube renderers ONLY (keep colliders & BioBuzzBanner_* graphics!)
            Transform centerFrame = fieldRoot.transform.Find("CenterFrame_Assembly");
            if (centerFrame != null)
            {
                DisableMeshRenderersOnly(centerFrame.Find("FrameTopBar"));
                DisableMeshRenderersOnly(centerFrame.Find("AFrame_RedSide"));
                DisableMeshRenderersOnly(centerFrame.Find("AFrame_BlueSide"));
            }

            // 2. PerimeterWalls: hide old metal frame renderers ONLY (KEEP PolycarbonatePanel visuals & WallCollider active!)
            Transform perim = fieldRoot.transform.Find("PerimeterWalls");
            if (perim != null)
            {
                for (int i = 0; i < perim.childCount; i++)
                {
                    Transform ch = perim.GetChild(i);
                    if (ch.name.StartsWith("CornerPost_") || ch.name.StartsWith("CornerCap_"))
                    {
                        DisableMeshRenderersOnly(ch);
                    }
                    else
                    {
                        for (int j = 0; j < ch.childCount; j++)
                        {
                            Transform sub = ch.GetChild(j);
                            if (sub.name != "PolycarbonatePanel" && sub.name != "WallCollider")
                            {
                                DisableMeshRenderersOnly(sub);
                            }
                        }
                    }
                }
            }

            // 3. ScoringElementTrays: hide old flat cube walls ONLY (KEEP all BoxColliders active!)
            Transform trays = fieldRoot.transform.Find("ScoringElementTrays");
            if (trays != null)
            {
                DisableMeshRenderersOnly(trays.Find("RedScoringTray"));
                DisableMeshRenderersOnly(trays.Find("BlueScoringTray"));
            }

            ReplaceOrSpawnGlb(fieldRoot.transform, "Blender_FieldFixtures_Pro", FieldGlbPath);
            Debug.Log("[BLENDER_INT] Integrated BIOBUZZ_Field -> Blender_FieldFixtures_Pro");
        }

        private static void IntegrateFlowers()
        {
            GameObject flowersRoot = GameObject.Find("Flowers_Assembly");
            if (flowersRoot == null)
            {
                Debug.LogError("[BLENDER_INT] Flowers_Assembly not found!");
                return;
            }

            int count = 0;
            for (int i = 0; i < flowersRoot.transform.childCount; i++)
            {
                Transform flower = flowersRoot.transform.GetChild(i);
                for (int j = 0; j < flower.childCount; j++)
                {
                    Transform part = flower.GetChild(j);
                    if (part.name == "Blender_Flower_Pro") continue;
                    // Disable MeshRenderer ONLY — keep EVERY Collider (FlowerPipe_*, CageGuide_*, BottomRimCol_*, etc.) 100% active!
                    var mr = part.GetComponent<MeshRenderer>();
                    if (mr != null) mr.enabled = false;
                }
                ReplaceOrSpawnGlb(flower, "Blender_Flower_Pro", FlowerGlbPath);
                count++;
            }
            Debug.Log($"[BLENDER_INT] Integrated {count} Flowers -> Blender_Flower_Pro");
        }

        private static void IntegrateHiveCores()
        {
            GameObject hivesRoot = GameObject.Find("Hives_Assembly");
            if (hivesRoot == null)
            {
                Debug.LogError("[BLENDER_INT] Hives_Assembly not found!");
                return;
            }

            var hideNames = new HashSet<string>
            {
                "SteppedAxle",
                "PivotPlate_Audience", "PivotPlate_Scoring",
                "LinearDamper_Audience", "LinearDamper_Scoring"
            };

            foreach (string hiveName in new[] { "RedHive", "BlueHive" })
            {
                Transform hive = hivesRoot.transform.Find(hiveName);
                if (hive == null) continue;
                for (int j = 0; j < hive.childCount; j++)
                {
                    Transform ch = hive.GetChild(j);
                    if (hideNames.Contains(ch.name))
                    {
                        DisableMeshRenderersOnly(ch);
                    }
                }
                ReplaceOrSpawnGlb(hive, "Blender_HiveCore_Pro", HiveCoreGlbPath);
            }
            Debug.Log("[BLENDER_INT] Integrated RedHive & BlueHive -> Blender_HiveCore_Pro");
        }

        private static GameObject ReplaceOrSpawnGlb(Transform parent, string instanceName, string assetPath)
        {
            Transform existing = parent.Find(instanceName);
            if (existing != null)
            {
                UnityEngine.Object.DestroyImmediate(existing.gameObject);
            }

            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            if (prefab == null)
            {
                Debug.LogError($"[BLENDER_INT] Could not load GLB prefab at {assetPath}");
                return null;
            }

            GameObject inst = PrefabUtility.InstantiatePrefab(prefab, parent) as GameObject;
            if (inst == null)
            {
                inst = UnityEngine.Object.Instantiate(prefab, parent);
            }
            inst.name = instanceName;
            inst.transform.localPosition = Vector3.zero;
            // Exact Blender (+X East, +Y North, +Z Up) -> glTFast -> Unity (+X East, +Y Up, +Z North) alignment!
            inst.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            inst.transform.localScale = Vector3.one;

            // Strip any imported colliders so visual upgrades NEVER alter calibrated PhysX colliders
            foreach (var col in inst.GetComponentsInChildren<Collider>(true))
            {
                UnityEngine.Object.DestroyImmediate(col);
            }

            // Convert every glTFast ShaderGraph material into a standalone native URP/Lit .mat asset
            // (eliminates frame-1 async shader compile magenta flashes and guarantees standalone Player build safety!)
            BakeMaterialsToNativeUrpLit(inst);

            return inst;
        }

        private static void BakeMaterialsToNativeUrpLit(GameObject root)
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (urpLit == null) return;

            foreach (var mr in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                var srcMats = mr.sharedMaterials;
                if (srcMats == null || srcMats.Length == 0) continue;
                var dstMats = new Material[srcMats.Length];
                bool changed = false;

                for (int i = 0; i < srcMats.Length; i++)
                {
                    Material sm = srcMats[i];
                    if (sm == null) continue;
                    string safeName = SanitizeFileName(sm.name);
                    if (!BakedMatCache.TryGetValue(safeName, out Material baked) || baked == null)
                    {
                        string matPath = $"{BakedMatDir}/{safeName}.mat";
                        baked = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                        if (baked == null)
                        {
                            baked = new Material(urpLit);
                            AssetDatabase.CreateAsset(baked, matPath);
                        }
                        else
                        {
                            baked.shader = urpLit;
                        }

                        // Extract PBR properties from glTFast ShaderGraph material (supports both glTFast & URP property names)
                        Color baseCol = sm.HasProperty("baseColorFactor") ? sm.GetColor("baseColorFactor")
                                      : sm.HasProperty("_BaseColor") ? sm.GetColor("_BaseColor")
                                      : Color.white;
                        float metallic = sm.HasProperty("metallicFactor") ? sm.GetFloat("metallicFactor")
                                       : sm.HasProperty("_Metallic") ? sm.GetFloat("_Metallic")
                                       : 0f;
                        float roughness = sm.HasProperty("roughnessFactor") ? sm.GetFloat("roughnessFactor")
                                        : sm.HasProperty("_Smoothness") ? (1f - sm.GetFloat("_Smoothness"))
                                        : 0.5f;
                        Color emiss = sm.HasProperty("emissiveFactor") ? sm.GetColor("emissiveFactor")
                                    : sm.HasProperty("_EmissionColor") ? sm.GetColor("_EmissionColor")
                                    : Color.black;

                        baked.SetColor("_BaseColor", baseCol);
                        baked.SetFloat("_Metallic", Mathf.Clamp01(metallic));
                        baked.SetFloat("_Smoothness", Mathf.Clamp01(1f - roughness));

                        if (emiss.maxColorComponent > 0.01f)
                        {
                            baked.EnableKeyword("_EMISSION");
                            baked.SetColor("_EmissionColor", emiss);
                        }
                        else
                        {
                            baked.DisableKeyword("_EMISSION");
                            baked.SetColor("_EmissionColor", Color.black);
                        }

                        EditorUtility.SetDirty(baked);
                        BakedMatCache[safeName] = baked;
                    }
                    dstMats[i] = baked;
                    changed = true;
                }

                if (changed)
                {
                    mr.sharedMaterials = dstMats;
                }
            }
        }

        private static string SanitizeFileName(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "BlenderMat";
            foreach (char c in Path.GetInvalidFileNameChars()) raw = raw.Replace(c, '_');
            return raw.Replace(' ', '_').Replace('.', '_');
        }

        private static void DisableMeshRenderersOnly(Transform root)
        {
            if (root == null) return;
            foreach (var mr in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                mr.enabled = false;
            }
        }

        private static void RebuildPostProcessingAndLighting()
        {
            // Rebuild BioBuzzVolumeProfile cleanly with real sub-asset components (fixes broken {fileID: 0} entries!)
            if (File.Exists(VolumeProfilePath))
            {
                AssetDatabase.DeleteAsset(VolumeProfilePath);
            }
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, VolumeProfilePath);

            var tm = profile.Add<Tonemapping>(true);
            tm.mode.Override(TonemappingMode.ACES);
            AssetDatabase.AddObjectToAsset(tm, profile);

            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(1.10f);
            bloom.intensity.Override(0.24f);
            bloom.scatter.Override(0.62f);
            AssetDatabase.AddObjectToAsset(bloom, profile);

            var ca = profile.Add<ColorAdjustments>(true);
            ca.postExposure.Override(0.10f);
            ca.contrast.Override(7f);
            ca.saturation.Override(6f);
            AssetDatabase.AddObjectToAsset(ca, profile);

            var vig = profile.Add<Vignette>(true);
            vig.intensity.Override(0.13f);
            vig.smoothness.Override(0.45f);
            AssetDatabase.AddObjectToAsset(vig, profile);

            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();

            // Bind repaired profile to Global Volume
            GameObject gvGo = GameObject.Find("Global Volume");
            if (gvGo != null)
            {
                var vol = gvGo.GetComponent<Volume>();
                if (vol != null)
                {
                    vol.sharedProfile = profile;
                    vol.isGlobal = true;
                    vol.weight = 1f;
                    EditorUtility.SetDirty(vol);
                }
            }

            // Ensure Main Camera has Post-Processing & Anti-Aliasing enabled
            Camera mainCam = Camera.main;
            if (mainCam != null)
            {
                var ucd = mainCam.GetComponent<UniversalAdditionalCameraData>();
                if (ucd != null)
                {
                    ucd.renderPostProcessing = true;
                    EditorUtility.SetDirty(ucd);
                }
            }

            // Add Indoor Gymnasium ReflectionProbe so aluminum, chrome, brass & robot carbon reflect the real arena!
            GameObject lightRoot = GameObject.Find("Arena_Lighting");
            if (lightRoot != null)
            {
                Transform existingProbe = lightRoot.transform.Find("Arena_ReflectionProbe");
                if (existingProbe != null) UnityEngine.Object.DestroyImmediate(existingProbe.gameObject);

                var probeGo = new GameObject("Arena_ReflectionProbe");
                probeGo.transform.SetParent(lightRoot.transform, false);
                probeGo.transform.position = new Vector3(0f, 2.35f, 0f);
                var rp = probeGo.AddComponent<ReflectionProbe>();
                rp.mode = ReflectionProbeMode.Realtime;
                rp.refreshMode = ReflectionProbeRefreshMode.OnAwake;
                rp.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
                rp.resolution = 256;
                rp.boxProjection = true;
                rp.size = new Vector3(17.2f, 6.2f, 15.2f);
                rp.intensity = 0.90f;
                rp.nearClipPlane = 0.25f;
                rp.farClipPlane = 24f;
                EditorUtility.SetDirty(rp);
            }

            Debug.Log("[BLENDER_INT] Rebuilt BioBuzzVolumeProfile (ACES + Bloom + CA + Vignette) & Arena_ReflectionProbe");
        }
    }
}
