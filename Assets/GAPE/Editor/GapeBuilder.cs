using System.Collections.Generic;
using System.IO;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Gape.EditorTools
{
    /// GAPE > Build Everything: makes the materials, prefabs and the whole scene from the imported models.
    /// Run it once after opening the project (and again whenever you want a clean rebuild; it overwrites Generated/ and GAPE.unity).
    public static class GapeBuilder
    {
        const string Root = "Assets/GAPE", Gen = Root + "/Generated", ScenePath = Root + "/GAPE.unity";
        const string MGape = Root + "/Models/Gape.glb", MSurv = Root + "/Models/Survivor.glb", MTorch = Root + "/Models/Flashlight.glb";
        const string MPines = Root + "/Models/Pines.glb", MOld = Root + "/Models/OldTree.glb";
        const string TAlb = Root + "/Textures/Ground_Albedo.png", TNrm = Root + "/Textures/Ground_Normal.png";
        static readonly Color FogCol = new Color(0.010f, 0.012f, 0.018f);

        [MenuItem("GAPE/Build Everything", priority = 0)]
        public static void BuildAll()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (GraphicsSettings.defaultRenderPipeline == null)
                EditorUtility.DisplayDialog("GAPE", "No render pipeline is set. GAPE needs URP: create the project from the Universal 3D template (see README). Building anyway; materials will be pink until URP is active.", "OK");
            if (!Directory.Exists(Gen)) AssetDatabase.CreateFolder(Root, "Generated");
            var gape = Load(MGape); var surv = Load(MSurv); var torchM = Load(MTorch); var pines = Load(MPines); var old = Load(MOld);
            if (!gape || !surv || !torchM || !pines) { EditorUtility.DisplayDialog("GAPE", "Models are not imported yet. Install glTFast (com.unity.cloud.gltfast) and let Unity import Assets/GAPE/Models, then run this again.", "OK"); return; }
            Textures();
            var mats = Materials();
            var beamMesh = ConeMesh();
            var world = WorldPrefab(gape);
            var player = PlayerPrefab(surv);
            var list = ScriptableObject.CreateInstance<NetworkPrefabsList>();
            list.Add(new NetworkPrefab { Prefab = world });
            Save(list, Gen + "/GapePrefabs.asset");

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Atmosphere(mats);
            Ground(mats);
            var forest = PlantForest(pines, old);
            var nm = Network(player, list);
            var rig = Rig(surv, torchM, mats, beamMesh);
            Systems(mats, world);
            Terminal(mats);
            EditorSceneManager.SaveScene(scene, ScenePath);
            var scenes = new List<EditorBuildSettingsScene> { new EditorBuildSettingsScene(ScenePath, true) };
            EditorBuildSettings.scenes = scenes.ToArray();
            AssetDatabase.SaveAssets();
            Debug.Log("[GAPE] Built: " + forest + " trees, scene " + ScenePath);
        }

        static GameObject Load(string p) { var g = AssetDatabase.LoadAssetAtPath<GameObject>(p); if (!g) Debug.LogError("[GAPE] Missing or not imported: " + p); return g; }
        static T Save<T>(T o, string path) where T : Object { AssetDatabase.DeleteAsset(path); AssetDatabase.CreateAsset(o, path); return o; }
        static Transform Find(Transform r, string n) { if (r.name == n) return r; foreach (Transform c in r) { var f = Find(c, n); if (f) return f; } return null; }

        // ---------- assets ----------
        static void Textures()
        {
            if (AssetImporter.GetAtPath(TNrm) is TextureImporter n && n.textureType != TextureImporterType.NormalMap) { n.textureType = TextureImporterType.NormalMap; n.wrapMode = TextureWrapMode.Repeat; n.SaveAndReimport(); }
            if (AssetImporter.GetAtPath(TAlb) is TextureImporter a && (a.wrapMode != TextureWrapMode.Repeat || !a.sRGBTexture)) { a.wrapMode = TextureWrapMode.Repeat; a.sRGBTexture = true; a.SaveAndReimport(); }
        }

        class Mats { public Material Ground, Overlay, Beam, Glow, Dust, Blood, Board, Key, Screen; }

        static Material Mat(string shader, string name)
        {
            var sh = Shader.Find(shader); if (!sh) { Debug.LogError("[GAPE] Shader not found: " + shader); sh = Shader.Find("Hidden/InternalErrorShader"); }
            return Save(new Material(sh) { name = name }, Gen + "/" + name + ".mat");
        }

        static Mats Materials()
        {
            var m = new Mats();
            m.Ground = Mat("Universal Render Pipeline/Lit", "Ground");
            m.Ground.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(TAlb));
            m.Ground.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(TNrm)); m.Ground.EnableKeyword("_NORMALMAP");
            m.Ground.SetFloat("_BumpScale", 1.2f); m.Ground.SetFloat("_Smoothness", 0.18f); m.Ground.SetFloat("_Metallic", 0);
            m.Ground.SetColor("_BaseColor", new Color(0.62f, 0.58f, 0.54f));
            float tiles = ForestCfg.GroundSize / ForestCfg.GroundTile; m.Ground.SetTextureScale("_BaseMap", new Vector2(tiles, tiles));
            m.Overlay = Mat("GAPE/Overlay", "Overlay");
            m.Beam = Mat("GAPE/Beam", "Beam"); m.Beam.SetFloat("_Base", Torch.BeamAlpha);
            m.Glow = Mat("GAPE/Glow", "LensGlow");
            m.Dust = Mat("GAPE/Dust", "Dust");
            m.Blood = Mat("GAPE/Blood", "Blood");
            m.Board = Mat("Universal Render Pipeline/Lit", "Board"); m.Board.SetColor("_BaseColor", new Color(0.13f, 0.09f, 0.06f)); m.Board.SetFloat("_Smoothness", 0.1f);
            m.Key = Mat("Universal Render Pipeline/Lit", "Key"); m.Key.SetColor("_BaseColor", new Color(0.08f, 0.05f, 0.04f)); m.Key.SetFloat("_Smoothness", 0.25f);
            m.Key.EnableKeyword("_EMISSION"); m.Key.SetColor("_EmissionColor", new Color(0.05f, 0.012f, 0.008f)); m.Key.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            m.Screen = Mat("Universal Render Pipeline/Unlit", "Screen"); m.Screen.SetColor("_BaseColor", new Color(0.02f, 0.006f, 0.004f));
            return m;
        }

        /// The beam: an open cone along +Z, apex at the lens, UV.y 0 there and 1 at the far end.
        static Mesh ConeMesh()
        {
            const int N = 40; float L = Torch.BeamLen, R = Mathf.Tan(Torch.InnerAngle * 0.5f * Mathf.Deg2Rad) * L * 1.2f;
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            for (int i = 0; i <= N; i++)
            {
                float a = i * Mathf.PI * 2 / N; var d = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0);
                var nn = (d - Vector3.forward * (R / L)).normalized;
                v.Add(new Vector3(0, 0, 0) + d * 0.012f); n.Add(nn); uv.Add(new Vector2(i / (float)N, 0));
                v.Add(d * R + Vector3.forward * L); n.Add(nn); uv.Add(new Vector2(i / (float)N, 1));
            }
            for (int i = 0; i < N; i++) { int a = i * 2; t.AddRange(new[] { a, a + 2, a + 1, a + 1, a + 2, a + 3 }); }
            var m = new Mesh { name = "BeamCone" }; m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(t, 0); m.RecalculateBounds();
            return Save(m, Gen + "/BeamCone.asset");
        }

        // ---------- prefabs ----------
        static GameObject WorldPrefab(GameObject gape)
        {
            var go = new GameObject("GapeWorld");
            go.AddComponent<NetworkObject>();
            var net = go.AddComponent<MonsterNet>();
            var rigGo = new GameObject("Gape"); rigGo.transform.SetParent(go.transform, false);
            var rig = rigGo.AddComponent<MonsterRig>();
            var model = (GameObject)PrefabUtility.InstantiatePrefab(gape); PrefabUtility.UnpackPrefabInstance(model, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            model.transform.SetParent(rigGo.transform, false); rig.Model = model.transform; rig.Scale = Mon.Scale;
            net.Rig = rig;
            var p = PrefabUtility.SaveAsPrefabAsset(go, Gen + "/GapeWorld.prefab"); Object.DestroyImmediate(go);
            return p;
        }

        static GameObject PlayerPrefab(GameObject surv)
        {
            var go = new GameObject("NetPlayer");
            go.AddComponent<NetworkObject>();
            var np = go.AddComponent<NetPlayer>();
            var av = new GameObject("Avatar"); av.transform.SetParent(go.transform, false);
            var rig = av.AddComponent<MonsterRig>(); rig.Scale = 1f;
            var model = (GameObject)PrefabUtility.InstantiatePrefab(surv); PrefabUtility.UnpackPrefabInstance(model, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            model.transform.SetParent(av.transform, false); rig.Model = model.transform;
            np.Avatar = rig;
            var lab = new GameObject("Name"); lab.transform.SetParent(go.transform, false);
            var tm = lab.AddComponent<TextMesh>(); tm.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            tm.GetComponent<MeshRenderer>().sharedMaterial = tm.font.material; tm.characterSize = 0.012f; tm.fontSize = 64; tm.anchor = TextAnchor.LowerCenter; tm.color = new Color(0.85f, 0.8f, 0.72f);
            np.Label = tm;
            var p = PrefabUtility.SaveAsPrefabAsset(go, Gen + "/NetPlayer.prefab"); Object.DestroyImmediate(go);
            return p;
        }

        // ---------- scene ----------
        static void Atmosphere(Mats m)
        {
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.ExponentialSquared; RenderSettings.fogDensity = 0.085f; RenderSettings.fogColor = FogCol;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.030f, 0.036f, 0.055f); RenderSettings.ambientEquatorColor = new Color(0.012f, 0.014f, 0.02f); RenderSettings.ambientGroundColor = new Color(0.004f, 0.004f, 0.004f);
            RenderSettings.skybox = null; RenderSettings.reflectionIntensity = 0.15f;
            var moon = new GameObject("Moon").AddComponent<Light>(); moon.type = LightType.Directional; moon.color = new Color(0.44f, 0.53f, 0.72f); moon.intensity = 0.07f; moon.shadows = LightShadows.None;
            moon.transform.rotation = Quaternion.LookRotation(new Vector3(8, -20, 6));
            var vol = new GameObject("PostFX").AddComponent<Volume>(); vol.isGlobal = true; vol.priority = 1;
            var prof = Save(ScriptableObject.CreateInstance<VolumeProfile>(), Gen + "/PostFX.asset");
            var tm = prof.Add<Tonemapping>(true); tm.mode.Override(TonemappingMode.ACES);
            var ca = prof.Add<ColorAdjustments>(true); ca.postExposure.Override(0.35f); ca.contrast.Override(18f); ca.saturation.Override(-35f); ca.colorFilter.Override(new Color(0.92f, 0.95f, 1f));
            var bl = prof.Add<Bloom>(true); bl.intensity.Override(0.35f); bl.threshold.Override(1.1f); bl.scatter.Override(0.6f);
            var vg = prof.Add<Vignette>(true); vg.intensity.Override(0.28f); vg.smoothness.Override(0.5f);
            var fg = prof.Add<FilmGrain>(true); fg.type.Override(FilmGrainLookup.Medium3); fg.intensity.Override(0.35f);
            foreach (var c in prof.components) AssetDatabase.AddObjectToAsset(c, prof);
            vol.sharedProfile = prof;
        }

        static void Ground(Mats m)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Plane); g.name = "Ground";
            g.transform.localScale = Vector3.one * (ForestCfg.GroundSize / 10f);
            var r = g.GetComponent<MeshRenderer>(); r.sharedMaterial = m.Ground; r.shadowCastingMode = ShadowCastingMode.Off;
            GameObjectUtility.SetStaticEditorFlags(g, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic);
        }

        static int PlantForest(GameObject pines, GameObject old)
        {
            var root = new GameObject("Forest"); var forest = root.AddComponent<Forest>();
            var kinds = new List<(Transform solid, Transform foliage)>();
            for (int k = 1; k <= 12; k++) { var s = Find(pines.transform, "Pine" + k + "_Solid"); if (s) kinds.Add((s, Find(pines.transform, "Pine" + k + "_Foliage"))); }
            Transform oS = old ? Find(old.transform, "OldTree_Solid") : null, oF = old ? Find(old.transform, "OldTree_Foliage") : null, oD = old ? Find(old.transform, "OldTree_Detail") : null;
            if (kinds.Count == 0) { Debug.LogError("[GAPE] Pines.glb has no PineN_Solid nodes"); return 0; }
            var rng = new Rng(ForestCfg.Seed); int n = 0;
            for (int i = 0; i < ForestCfg.Count; i++)
            {
                float a = rng.Next() * Mathf.PI * 2, r = ForestCfg.MinR + rng.Next() * (ForestCfg.MaxR - ForestCfg.MinR), yaw = rng.Next() * 360, u = rng.Next(), k = rng.Next();
                bool useOld = oS && u < ForestCfg.OldShare;
                var t = new GameObject("Tree_" + i); t.transform.SetParent(root.transform, false); t.AddComponent<TreeTag>();
                t.transform.SetPositionAndRotation(new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r), Quaternion.Euler(0, yaw, 0));
                Transform solid;
                if (useOld)
                {
                    t.transform.localScale = Vector3.one * Mathf.Lerp(ForestCfg.OldScale.x, ForestCfg.OldScale.y, k);
                    solid = Part(oS, t.transform); Part(oF, t.transform); Part(oD, t.transform);
                }
                else
                {
                    var kd = kinds[Mathf.FloorToInt(k * kinds.Count) % kinds.Count];
                    t.transform.localScale = Vector3.one * Mathf.Lerp(ForestCfg.PineH.x, ForestCfg.PineH.y, k);   // pines are unit height in the file
                    solid = Part(kd.solid, t.transform); Part(kd.foliage, t.transform);
                }
                var mf = solid.GetComponent<MeshFilter>();
                if (mf && mf.sharedMesh) { var mc = solid.gameObject.AddComponent<MeshCollider>(); mc.sharedMesh = mf.sharedMesh; forest.Solids.Add(mc); }
                GameObjectUtility.SetStaticEditorFlags(t, StaticEditorFlags.BatchingStatic);
                foreach (Transform c in t.transform) GameObjectUtility.SetStaticEditorFlags(c.gameObject, StaticEditorFlags.BatchingStatic);
                n++;
            }
            return n;
        }

        static Transform Part(Transform src, Transform parent)
        {
            if (!src) return null;
            var go = Object.Instantiate(src.gameObject, parent, false); go.name = src.name;
            go.transform.localPosition = Vector3.zero; go.transform.localRotation = Quaternion.identity; go.transform.localScale = Vector3.one;
            foreach (var r in go.GetComponentsInChildren<Renderer>()) { r.shadowCastingMode = src.name.EndsWith("_Solid") ? ShadowCastingMode.On : ShadowCastingMode.Off; r.receiveShadows = true; }
            return go.transform;
        }

        static NetworkManager Network(GameObject player, NetworkPrefabsList list)
        {
            var go = new GameObject("NetworkManager");
            var nm = go.AddComponent<NetworkManager>(); var ut = go.AddComponent<UnityTransport>();
            nm.NetworkConfig = new NetworkConfig { NetworkTransport = ut, PlayerPrefab = player, ConnectionApproval = false, TickRate = 30 };
            nm.NetworkConfig.Prefabs.NetworkPrefabsLists.Add(list);
            go.AddComponent<SessionService>();
            return nm;
        }

        static PlayerRig Rig(GameObject surv, GameObject torchM, Mats m, Mesh beam)
        {
            var root = new GameObject("PlayerRig"); var rig = root.AddComponent<PlayerRig>();
            var camGo = new GameObject("Head"); camGo.tag = "MainCamera"; camGo.transform.SetParent(root.transform, false);
            var cam = camGo.AddComponent<Camera>(); cam.nearClipPlane = 0.02f; cam.farClipPlane = 80; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = FogCol;
            camGo.AddComponent<AudioListener>();
            var ucd = camGo.AddComponent<UniversalAdditionalCameraData>(); ucd.renderPostProcessing = true; ucd.antialiasing = AntialiasingMode.None;
            rig.Cam = camGo.transform;

            for (int s = 0; s < 2; s++)
            {
                var h = new GameObject(s == 0 ? "HandL" : "HandR"); h.transform.SetParent(root.transform, false);
                var src = Find(surv.transform, (s == 0 ? "L" : "R") + "_Hand");
                if (src)
                {   // the glove mesh: wrist at the node origin, fingers along +Z; centred on the grip
                    var g = new GameObject("Glove"); g.transform.SetParent(h.transform, false);
                    g.transform.localPosition = new Vector3(0, -0.01f, -0.07f);
                    g.AddComponent<MeshFilter>().sharedMesh = src.GetComponent<MeshFilter>().sharedMesh;
                    var r = g.AddComponent<MeshRenderer>(); r.sharedMaterials = src.GetComponent<MeshRenderer>().sharedMaterials; r.shadowCastingMode = ShadowCastingMode.On;
                }
                rig.HandVis[s] = h.transform;
            }

            // the torch, held in the right hand
            var tGo = new GameObject("Flashlight"); tGo.transform.SetParent(rig.HandVis[1], false); tGo.transform.localPosition = new Vector3(0, -0.025f, 0.02f);
            var fl = tGo.AddComponent<Flashlight>(); fl.IsLocal = true;
            var tm = (GameObject)PrefabUtility.InstantiatePrefab(torchM); PrefabUtility.UnpackPrefabInstance(tm, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            tm.transform.SetParent(tGo.transform, false); tm.transform.localRotation = Quaternion.Euler(0, 90, 0); tm.transform.localScale = Vector3.one * 0.1f;   // file: 2 units long, lens at +X
            foreach (var r in tm.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
            var spot = new GameObject("Spot").AddComponent<Light>(); spot.transform.SetParent(tGo.transform, false); spot.transform.localPosition = new Vector3(0, 0, 0.102f);
            spot.type = LightType.Spot; fl.Spot = spot;
            var bGo = new GameObject("Beam"); bGo.transform.SetParent(tGo.transform, false); bGo.transform.localPosition = new Vector3(0, 0, 0.1f);
            bGo.AddComponent<MeshFilter>().sharedMesh = beam; var br = bGo.AddComponent<MeshRenderer>(); br.sharedMaterial = m.Beam; br.shadowCastingMode = ShadowCastingMode.Off; br.receiveShadows = false; fl.Beam = br;
            var lens = GameObject.CreatePrimitive(PrimitiveType.Quad); lens.name = "LensGlow"; Object.DestroyImmediate(lens.GetComponent<Collider>());
            lens.transform.SetParent(tGo.transform, false); lens.transform.localPosition = new Vector3(0, 0, 0.101f); lens.transform.localRotation = Quaternion.Euler(0, 180, 0); lens.transform.localScale = Vector3.one * 0.045f;
            var lr = lens.GetComponent<MeshRenderer>(); lr.sharedMaterial = m.Glow; lr.shadowCastingMode = ShadowCastingMode.Off; fl.Lens = lr;
            rig.Torch = fl;

            // screen effects and floating dust live on the head
            var ov = new GameObject("Overlay"); ov.transform.SetParent(camGo.transform, false); ov.SetActive(false);
            ov.AddComponent<Overlay>().OverlayMat = m.Overlay; ov.SetActive(true);
            Dust(camGo.transform, m.Dust);
            return rig;
        }

        static void Dust(Transform head, Material mat)
        {
            var go = new GameObject("Dust"); go.transform.SetParent(head, false);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main; main.loop = true; main.startLifetime = 12; main.startSpeed = 0.02f; main.startSize = new ParticleSystem.MinMaxCurve(0.004f, 0.012f);
            main.maxParticles = 600; main.simulationSpace = ParticleSystemSimulationSpace.World; main.startColor = new Color(1, 1, 1, 0.8f);
            var em = ps.emission; em.rateOverTime = 50;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(6, 3, 6); sh.position = new Vector3(0, 0, 2.5f);
            var no = ps.noise; no.enabled = true; no.strength = 0.03f; no.frequency = 0.2f;
            var r = go.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
        }

        static void Systems(Mats m, GameObject world)
        {
            var go = new GameObject("Game");
            go.AddComponent<GameBoot>().WorldPrefab = world;
            go.AddComponent<Sfx>();
            go.AddComponent<Fear>();
            go.SetActive(false); go.AddComponent<Gore>().BloodMat = m.Blood; go.SetActive(true);
        }

        // ---------- the board at the spawn ----------
        static void Terminal(Mats m)
        {
            var root = new GameObject("LobbyTerminal"); root.transform.position = new Vector3(0, 0, 1.15f);
            var post = GameObject.CreatePrimitive(PrimitiveType.Cube); post.name = "Post"; post.transform.SetParent(root.transform, false);
            post.transform.localPosition = new Vector3(0, 0.18f, 0.12f); post.transform.localScale = new Vector3(0.08f, 0.36f, 0.08f); post.GetComponent<Renderer>().sharedMaterial = m.Board;
            var board = new GameObject("Board"); board.transform.SetParent(root.transform, false);
            board.transform.localPosition = new Vector3(0, 0.42f, 0); board.transform.localRotation = Quaternion.Euler(40, 0, 0);   // low and tilted up: you crouch over it like everything else here
            var slab = GameObject.CreatePrimitive(PrimitiveType.Cube); slab.name = "Slab"; slab.transform.SetParent(board.transform, false);
            slab.transform.localPosition = new Vector3(0, 0, 0.015f); slab.transform.localScale = new Vector3(0.9f, 0.62f, 0.03f); slab.GetComponent<Renderer>().sharedMaterial = m.Board;
            var term = root.AddComponent<LobbyTerminal>(); term.KeyRoot = board.transform;
            term.Screen = Text(board.transform, "Screen", new Vector3(-0.42f, 0.29f, -0.002f), 0.0065f, TextAnchor.UpperLeft, new Color(0.9f, 0.25f, 0.15f));
            term.Players = Text(board.transform, "Players", new Vector3(0.12f, 0.29f, -0.002f), 0.0055f, TextAnchor.UpperLeft, new Color(0.8f, 0.75f, 0.65f));
            const float kw = 0.058f, gap = 0.008f; string rows = "1234567890|QWERTYUIOP|ASDFGHJKL|ZXCVBNM";
            float y = 0.02f;
            foreach (var row in rows.Split('|'))
            {
                float x0 = -(row.Length * (kw + gap) - gap) / 2 + kw / 2 - 0.0f;
                for (int i = 0; i < row.Length; i++) Key(board.transform, m, row[i].ToString(), row[i].ToString(), new Vector3(x0 + i * (kw + gap), y, 0), new Vector2(kw, kw));
                y -= kw + gap;
            }
            Key(board.transform, m, "DEL", "DEL", new Vector3(0.3f, y + kw + gap, 0), new Vector2(0.1f, kw));
            y -= 0.01f; float bw = 0.205f;
            string[] ids = { "JOIN", "QUICK", "PRIVATE", "LEAVE" }, labels = { "JOIN CODE", "QUICK JOIN", "CREATE PRIVATE", "LEAVE" };
            for (int i = 0; i < 4; i++) Key(board.transform, m, ids[i], labels[i], new Vector3(-0.33f + i * (bw + 0.015f), y, 0), new Vector2(bw, 0.06f));
            y -= 0.075f;
            Key(board.transform, m, "NIGHT", "START NIGHT", new Vector3(-0.18f, y, 0), new Vector2(0.4f, 0.07f));
            Key(board.transform, m, "EYEDN", "EYE -", new Vector3(0.16f, y, 0), new Vector2(0.12f, 0.07f));
            Key(board.transform, m, "EYEUP", "EYE +", new Vector3(0.31f, y, 0), new Vector2(0.12f, 0.07f));
        }

        static TextMesh Text(Transform parent, string name, Vector3 pos, float size, TextAnchor anchor, Color col)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false); go.transform.localPosition = pos;
            var tm = go.AddComponent<TextMesh>(); tm.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            go.GetComponent<MeshRenderer>().sharedMaterial = tm.font.material;
            tm.fontSize = 64; tm.characterSize = size; tm.anchor = anchor; tm.color = col; tm.text = name;
            return tm;
        }

        static void Key(Transform board, Mats m, string id, string label, Vector3 pos, Vector2 size)
        {
            var k = new GameObject("Key_" + id); k.layer = LobbyTerminal.KeyLayer; k.transform.SetParent(board, false); k.transform.localPosition = pos;
            var bc = k.AddComponent<BoxCollider>(); bc.isTrigger = true; bc.size = new Vector3(size.x, size.y, 0.03f); bc.center = new Vector3(0, 0, -0.012f);
            var cap = GameObject.CreatePrimitive(PrimitiveType.Cube); cap.name = "Cap"; Object.DestroyImmediate(cap.GetComponent<Collider>());
            cap.layer = LobbyTerminal.KeyLayer; cap.transform.SetParent(k.transform, false); cap.transform.localPosition = new Vector3(0, 0, -0.008f);
            cap.transform.localScale = new Vector3(size.x, size.y, 0.016f); cap.GetComponent<Renderer>().sharedMaterial = m.Key;
            var t = Text(k.transform, "Label", new Vector3(0, 0, -0.0175f), label.Length > 3 ? 0.0032f : 0.0045f, TextAnchor.MiddleCenter, new Color(0.9f, 0.85f, 0.75f));
            t.text = label;
        }
    }
}
