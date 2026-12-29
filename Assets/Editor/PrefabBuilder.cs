using System;
using System.Linq;
using SafeGestures.Animations;
using SafeGestures.Core;
using SafeGestures.Evaluation;
using SafeGestures.FirstPerson;
using SafeGestures.Haptics;
using SafeGestures.Input;
using SafeGestures.Scenario;
using SafeGestures.UI;
using SafeGestures.Voice;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace SafeGestures.Editor
{
    /// <summary>
    /// Génère les prefabs : VictimeEtouffement, Temoin, Formateur, MannequinEtouffement (personnages Mixamo + Animator +
    /// colliders dos/abdomen/épaule/visage attachés aux os), MainFPS (main CGTrader + téléphone), Apprenant (joueur FPS +
    /// caméra Cinemachine), WorldSpaceHUD, GamepadPromptUI et Resources/SafeGestures/GameManager.
    /// </summary>
    public static class PrefabBuilder
    {
        public sealed class Prefabs
        {
            public GameObject Victim, Witness, Trainer, Mannequin, MainFps, Player, WorldSpaceHud, WorldReport, GamepadPrompt, GameManager;
        }

        public static Prefabs BuildAll(SetupSettings settings, AnimatorControllerBuilder.Controllers controllers,
            DataAssetFactory.DataAssets data, string handModelPath, SetupReport report)
        {
            report.Section("Prefabs");
            SgPaths.EnsureFolder(SgPaths.Prefabs);
            SgPaths.EnsureFolder(SgPaths.ResourcesFolder);
            FillMissingRoles(settings, report);
            var p = new Prefabs
            {
                Victim = Character(settings.victimModel, "VictimeEtouffement", controllers.Victim, (go, a) => ConfigureChokeTarget(go, a, report), report),
                Mannequin = Character(settings.mannequinModel, "MannequinEtouffement", controllers.Mannequin, (go, a) => ConfigureChokeTarget(go, a, report), report),
                Witness = Character(settings.witnessModel, "Temoin", controllers.Witness, (go, a) => ConfigureNpc(go, true), report),
                Trainer = Character(settings.trainerModel, "Formateur", controllers.Trainer, (go, a) => ConfigureNpc(go, false), report)
            };
            p.MainFps = BuildMainFps(controllers.Learner, data, handModelPath, report);
            p.Player = BuildPlayer(p.MainFps);
            p.WorldSpaceHud = BuildWorldSpaceHud(data);
            p.WorldReport = BuildWorldReport(data);
            p.GamepadPrompt = Save(new GameObject("GamepadPromptUI", typeof(GamepadPromptUI)), "GamepadPromptUI");
            p.GameManager = BuildGameManager(data, report);
            AssetDatabase.SaveAssets();
            report.Info("Prefabs générés dans Assets/Prefabs (+ Resources/SafeGestures/GameManager).");
            return p;
        }

        // --- Personnages ---

        /// <summary>
        /// Rôle sans personnage Mixamo (ex. mannequin du tutoriel) : on réutilise un autre personnage disponible plutôt que
        /// de bloquer la génération des scènes.
        /// </summary>
        private static void FillMissingRoles(SetupSettings settings, SetupReport report)
        {
            bool Valid(string path) => !string.IsNullOrEmpty(path) && AssetDatabase.LoadAssetAtPath<GameObject>(path) != null;
            string Pick(string own, string role, params string[] others)
            {
                if (Valid(own)) return own;
                foreach (var o in others)
                    if (Valid(o))
                    {
                        report.Warn($"{role} : aucun personnage attribué, le personnage {System.IO.Path.GetFileNameWithoutExtension(o)} est réutilisé.");
                        return o;
                    }
                return own;
            }
            string victim = settings.victimModel, mannequin = settings.mannequinModel, witness = settings.witnessModel, trainer = settings.trainerModel;
            settings.victimModel = Pick(victim, "Victime", mannequin, witness, trainer);
            settings.mannequinModel = Pick(mannequin, "Mannequin (tutoriel)", settings.victimModel, witness, trainer);
            settings.witnessModel = Pick(witness, "Témoin", trainer, settings.victimModel);
            settings.trainerModel = Pick(trainer, "Formateur", settings.witnessModel, settings.victimModel);
        }

        private static GameObject Character(string modelPath, string name, AnimatorController controller, Action<GameObject, Animator> configure, SetupReport report)
        {
            var model = string.IsNullOrEmpty(modelPath) ? null : AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            if (model == null)
            {
                report.Warn($"{name} : aucun personnage Mixamo importé — personnage de remplacement généré (silhouette animée). " +
                            "Ajoutez des personnages Mixamo puis relancez les étapes 2 et 3 pour des personnages réalistes.");
                return Placeholder(name, controller, configure);
            }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(model);
            go.name = name;
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var animator = go.GetComponent<Animator>();
            if (animator == null) animator = go.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            if (animator.avatar == null || !animator.avatar.isHuman) report.Error($"{name} : Avatar Humanoid absent sur {model.name}.");

            TintUntextured(go, name, report);

            // Taille réelle : tous les personnages sont ramenés à 1,75 m, quelle que soit l'échelle du FBX téléchargé.
            float scale = NormalizeHeight(go, 1.75f);
            if (Mathf.Abs(scale - 1f) > 0.05f) report.Info($"{name} : taille ajustée à 1,75 m (échelle ×{scale:0.###}).");

            var capsule = go.AddComponent<CapsuleCollider>();
            capsule.center = new Vector3(0f, 0.9f, 0f) / scale;
            capsule.height = 1.75f / scale;
            capsule.radius = 0.22f / scale;

            configure(go, animator);
            var prefab = Save(go, name);
            report.Info($"Prefab {name} ← {System.IO.Path.GetFileName(modelPath)} + {controller.name}.controller");
            return prefab;
        }

        private static readonly System.Collections.Generic.Dictionary<string, Color> PlaceholderColors = new System.Collections.Generic.Dictionary<string, Color>
        {
            { "VictimeEtouffement", new Color(0.86f, 0.42f, 0.18f) },
            { "MannequinEtouffement", new Color(0.82f, 0.74f, 0.6f) },
            { "Temoin", new Color(0.2f, 0.55f, 0.42f) },
            { "Formateur", new Color(0.12f, 0.25f, 0.55f) }
        };

        /// <summary>Silhouette humaine en primitives (face +Z, 1,8 m) avec os nommés Hips/Spine/Chest/Neck/Head.</summary>
        private static GameObject Placeholder(string name, AnimatorController controller, Action<GameObject, Animator> configure)
        {
            var go = new GameObject(name);
            Color clothes = PlaceholderColors.TryGetValue(name, out var c) ? c : new Color(0.5f, 0.5f, 0.6f);
            var clothesMat = UrpMaterialFactory.Solid(SgPaths.Prefabs + $"/M_{name}_Vetements.mat", clothes, 0.25f);
            var skinMat = UrpMaterialFactory.Solid(SgPaths.Prefabs + "/M_Peau.mat", new Color(0.87f, 0.69f, 0.56f), 0.35f);
            var pantsMat = UrpMaterialFactory.Solid(SgPaths.Prefabs + "/M_Pantalon.mat", new Color(0.18f, 0.2f, 0.26f), 0.3f);

            Transform Part(string partName, PrimitiveType type, Transform parent, Vector3 pos, Vector3 scale, Material mat)
            {
                var p = GameObject.CreatePrimitive(type);
                p.name = partName;
                UnityEngine.Object.DestroyImmediate(p.GetComponent<Collider>());
                p.transform.SetParent(parent, false);
                p.transform.position = pos;
                p.transform.localScale = scale;
                p.GetComponent<Renderer>().sharedMaterial = mat;
                return p.transform;
            }
            Transform Bone(string boneName, Transform parent, Vector3 pos)
            {
                var b = new GameObject(boneName).transform;
                b.SetParent(parent, false);
                b.position = pos;
                return b;
            }

            var hips = Bone("Hips", go.transform, new Vector3(0f, 0.95f, 0f));
            Part("Jambe_G", PrimitiveType.Capsule, go.transform, new Vector3(-0.1f, 0.47f, 0f), new Vector3(0.15f, 0.47f, 0.15f), pantsMat);
            Part("Jambe_D", PrimitiveType.Capsule, go.transform, new Vector3(0.1f, 0.47f, 0f), new Vector3(0.15f, 0.47f, 0.15f), pantsMat);
            Part("Bassin", PrimitiveType.Capsule, hips, new Vector3(0f, 0.98f, 0f), new Vector3(0.34f, 0.12f, 0.22f), pantsMat);
            var spine = Bone("Spine", hips, new Vector3(0f, 1.0f, 0f));
            Part("Buste", PrimitiveType.Capsule, spine, new Vector3(0f, 1.27f, 0f), new Vector3(0.4f, 0.3f, 0.24f), clothesMat);
            var chest = Bone("Chest", spine, new Vector3(0f, 1.38f, 0f));
            Part("Bras_G", PrimitiveType.Capsule, chest, new Vector3(-0.27f, 1.22f, 0.02f), new Vector3(0.11f, 0.3f, 0.11f), clothesMat);
            Part("Bras_D", PrimitiveType.Capsule, chest, new Vector3(0.27f, 1.22f, 0.02f), new Vector3(0.11f, 0.3f, 0.11f), clothesMat);
            Part("Main_G", PrimitiveType.Sphere, chest, new Vector3(-0.28f, 0.92f, 0.03f), Vector3.one * 0.09f, skinMat);
            Part("Main_D", PrimitiveType.Sphere, chest, new Vector3(0.28f, 0.92f, 0.03f), Vector3.one * 0.09f, skinMat);
            var neck = Bone("Neck", chest, new Vector3(0f, 1.58f, 0f));
            Part("Cou", PrimitiveType.Cylinder, neck, new Vector3(0f, 1.6f, 0f), new Vector3(0.1f, 0.05f, 0.1f), skinMat);
            var head = Bone("Head", neck, new Vector3(0f, 1.66f, 0f));
            Part("Tete", PrimitiveType.Sphere, head, new Vector3(0f, 1.75f, 0f), new Vector3(0.22f, 0.25f, 0.23f), skinMat);
            Part("Nez", PrimitiveType.Sphere, head, new Vector3(0f, 1.74f, 0.11f), Vector3.one * 0.045f, skinMat);
            Part("Cheveux", PrimitiveType.Sphere, head, new Vector3(0f, 1.81f, -0.02f), new Vector3(0.23f, 0.15f, 0.23f), pantsMat);

            var animator = go.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            var capsule = go.AddComponent<CapsuleCollider>();
            capsule.center = new Vector3(0f, 0.9f, 0f);
            capsule.height = 1.75f;
            capsule.radius = 0.22f;

            configure(go, animator);
            var motion = go.AddComponent<PlaceholderBodyMotion>();
            Set(motion, "spine", spine);
            Set(motion, "head", head);
            return Save(go, name);
        }

        /// <summary>Zones de geste pour la silhouette de remplacement (os nommés, pas d'Avatar Humanoid).</summary>
        private static void BuildPlaceholderZones(GameObject root)
        {
            Transform Find(string n) => root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == n);
            var chest = Find("Chest");
            var spine = Find("Spine");
            var head = Find("Head");
            if (chest == null || spine == null || head == null) return;
            int layer = LayerMask.NameToLayer(ProjectSettingsConfigurator.InteractableLayer);
            Zone(root, chest, ZoneType.Back, "Dos — entre les omoplates", new Vector3(0f, 1.36f, 0f), new Vector3(0.38f, 0.26f, 0.32f), layer);
            Zone(root, spine, ZoneType.Abdomen, "Abdomen — creux de l'estomac", new Vector3(0f, 1.1f, 0f), new Vector3(0.36f, 0.18f, 0.34f), layer);
            Zone(root, chest, ZoneType.Shoulder, "Épaules", new Vector3(0f, 1.54f, 0f), new Vector3(0.5f, 0.1f, 0.26f), layer);
            Zone(root, head, ZoneType.Head, "Visage", new Vector3(0f, 1.75f, 0.05f), new Vector3(0.24f, 0.28f, 0.28f), layer);
        }

        /// <summary>
        /// Personnage sans texture (Y Bot / X Bot de Mixamo, gris) : on lui donne la couleur de son rôle pour que la victime,
        /// le témoin et le formateur se distinguent. Les personnages texturés ne sont pas modifiés.
        /// </summary>
        private static void TintUntextured(GameObject go, string name, SetupReport report)
        {
            // Seuls les mannequins Mixamo (Y Bot / X Bot : matériaux « Alpha_ » / « Beta_ ») sont recolorés ;
            // un vrai personnage garde ses matériaux, même si une texture manque.
            var all = go.GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials).Where(m => m != null).ToList();
            bool isBot = all.Count > 0 && all.All(m => !HasTexture(m)) &&
                         all.All(m => m.name.StartsWith("Alpha_") || m.name.StartsWith("Beta_") || m.name.ToLowerInvariant().Contains("bot"));
            if (!isBot) return;
            Color role = PlaceholderColors.TryGetValue(name, out var c) ? c : new Color(0.5f, 0.55f, 0.65f);
            bool tinted = false;
            foreach (var renderer in go.GetComponentsInChildren<Renderer>(true))
            {
                var mats = renderer.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    var m = mats[i];
                    if (m == null || HasTexture(m)) continue;
                    string matName = m.name.ToLowerInvariant();
                    bool secondary = matName.Contains("joint") || matName.Contains("surface") == false && i > 0;
                    var color = secondary ? Color.Lerp(role, Color.black, 0.45f) : role;
                    mats[i] = UrpMaterialFactory.Solid($"{SgPaths.Prefabs}/M_{name}_{(secondary ? "Detail" : "Corps")}.mat", color, 0.35f);
                    tinted = true;
                }
                renderer.sharedMaterials = mats;
            }
            if (tinted) report.Info($"{name} : mannequin Y Bot / X Bot, couleur du rôle appliquée.");
        }

        private static bool HasTexture(Material m)
        {
            foreach (var prop in new[] { "_BaseMap", "_MainTex" })
                if (m.HasProperty(prop) && m.GetTexture(prop) != null) return true;
            return false;
        }

        /// <summary>Met le personnage à la taille voulue (hauteur des maillages) ; renvoie l'échelle appliquée à la racine.</summary>
        private static float NormalizeHeight(GameObject go, float targetHeight)
        {
            var renderers = go.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) return 1f;
            var bounds = renderers[0].bounds;
            foreach (var r in renderers) bounds.Encapsulate(r.bounds);
            if (bounds.size.y < 0.01f) return 1f;
            float scale = Mathf.Clamp(targetHeight / bounds.size.y, 0.001f, 1000f);
            go.transform.localScale *= scale;
            return go.transform.localScale.y;
        }

        private static void ConfigureChokeTarget(GameObject go, Animator animator, SetupReport report)
        {
            var driver = go.AddComponent<ChokeReactionDriver>();
            var anchor = new GameObject("LockAnchor").transform;
            anchor.SetParent(go.transform, false);
            anchor.position = go.transform.position + go.transform.rotation * new Vector3(0f, 0f, -0.5f); // 50 cm derrière (Mixamo regarde +Z)
            Set(driver, "lockAnchor", anchor);
            if (animator.isHuman) BuildChokeZones(go, animator, report);
            else BuildPlaceholderZones(go);
        }

        /// <summary>
        /// Colliders de zone placés en pose de référence puis attachés aux os (ils suivent l'animation, à genoux compris) :
        /// dos (entre les omoplates), abdomen (creux de l'estomac — atteint depuis l'arrière, bras autour de la taille),
        /// épaules (interpellation, PLS), visage (respiration, dialogue).
        /// </summary>
        public static void BuildChokeZones(GameObject root, Animator animator, SetupReport report)
        {
            Transform Bone(HumanBodyBones b) => animator.GetBoneTransform(b);
            var hips = Bone(HumanBodyBones.Hips);
            var spine = Bone(HumanBodyBones.Spine);
            var chest = Bone(HumanBodyBones.UpperChest) ?? Bone(HumanBodyBones.Chest);
            var midChest = Bone(HumanBodyBones.Chest) ?? spine;
            var neck = Bone(HumanBodyBones.Neck) ?? Bone(HumanBodyBones.Head);
            var head = Bone(HumanBodyBones.Head);
            if (hips == null || spine == null || chest == null || neck == null || head == null)
            {
                report.Error($"{root.name} : os Humanoid manquants (hanches, colonne, thorax, cou, tête) — colliders non créés.");
                return;
            }

            int layer = LayerMask.NameToLayer(ProjectSettingsConfigurator.InteractableLayer);
            Vector3 o = root.transform.position;
            float yHips = hips.position.y, yMid = (spine.position.y + midChest.position.y) * 0.5f, yNeck = neck.position.y;

            float backBottom = yMid + 0.02f, backTop = yNeck - 0.05f;
            Zone(root, chest, ZoneType.Back, "Dos — entre les omoplates", new Vector3(o.x, (backBottom + backTop) * 0.5f, chest.position.z),
                new Vector3(0.36f, Mathf.Max(0.1f, backTop - backBottom), 0.32f), layer);

            float abdomenBottom = yHips + 0.08f, abdomenTop = yMid;
            Zone(root, spine, ZoneType.Abdomen, "Abdomen — creux de l'estomac", new Vector3(o.x, (abdomenBottom + abdomenTop) * 0.5f, spine.position.z),
                new Vector3(0.34f, Mathf.Max(0.1f, abdomenTop - abdomenBottom), 0.34f), layer);

            Zone(root, chest, ZoneType.Shoulder, "Épaules", new Vector3(o.x, yNeck - 0.01f, neck.position.z), new Vector3(0.5f, 0.1f, 0.24f), layer);
            Zone(root, head, ZoneType.Head, "Visage", head.position + new Vector3(0f, 0.07f, 0.05f), new Vector3(0.22f, 0.26f, 0.26f), layer);
        }

        private static void Zone(GameObject root, Transform bone, ZoneType type, string label, Vector3 worldCenter, Vector3 worldSize, int layer)
        {
            var go = new GameObject("Zone_" + type) { layer = layer };
            go.transform.SetPositionAndRotation(worldCenter, root.transform.rotation);
            go.transform.SetParent(bone, true);
            var box = go.AddComponent<BoxCollider>();
            Vector3 s = go.transform.lossyScale;
            box.size = new Vector3(worldSize.x / Mathf.Max(0.0001f, s.x), worldSize.y / Mathf.Max(0.0001f, s.y), worldSize.z / Mathf.Max(0.0001f, s.z));
            go.AddComponent<InteractionZone>().Configure(type, label);
        }

        private static void ConfigureNpc(GameObject go, bool interactable)
        {
            go.AddComponent<MixamoAnimationDriver>();
            if (!interactable) return;
            var zone = new GameObject("Zone_Temoin") { layer = LayerMask.NameToLayer(ProjectSettingsConfigurator.InteractableLayer) };
            zone.transform.SetParent(go.transform, false);
            var box = zone.AddComponent<BoxCollider>();
            float s = Mathf.Max(0.0001f, go.transform.lossyScale.y);
            box.center = new Vector3(0f, 0.95f, 0f) / s;
            box.size = new Vector3(0.55f, 1.75f, 0.45f) / s;
            zone.AddComponent<InteractionZone>().Configure(ZoneType.Witness, "Témoin");
        }

        // --- Main FPS et joueur ---

        private static GameObject BuildMainFps(AnimatorController learner, DataAssetFactory.DataAssets data, string handModelPath, SetupReport report)
        {
            var root = new GameObject("MainFPS");
            var animator = root.AddComponent<Animator>();
            animator.runtimeAnimatorController = learner;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            var handRoot = new GameObject("HandRoot").transform;
            handRoot.SetParent(root.transform, false);
            handRoot.localPosition = HandClipFactory.Idle.Position;
            handRoot.localRotation = Quaternion.Euler(HandClipFactory.Idle.Euler);
            var tremble = new GameObject("HandTremble").transform;
            tremble.SetParent(handRoot, false);
            var offset = new GameObject("ModelOffset").transform;
            offset.SetParent(tremble, false);

            GameObject handInstance = null;
            var handAsset = string.IsNullOrEmpty(handModelPath) ? null : AssetDatabase.LoadAssetAtPath<GameObject>(handModelPath);
            if (handAsset != null)
            {
                handInstance = (GameObject)PrefabUtility.InstantiatePrefab(handAsset, offset);
                handInstance.transform.localPosition = Vector3.zero;
                handInstance.transform.localRotation = Quaternion.identity;
                foreach (var r in handInstance.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
            }
            else report.Error("MainFPS : modèle de main introuvable.");

            var phone = BuildPhone(root.transform, data.PhoneMaterial);
            var impulse = root.AddComponent<CinemachineImpulseSource>();
            var hand = root.AddComponent<HandController>();
            Set(hand, "animator", animator);
            Set(hand, "tremblePivot", tremble);
            Set(hand, "phoneProp", phone);
            Set(hand, "impulseSource", impulse);
            if (handInstance != null) Set(hand, "fingerSearchRoot", handInstance.transform);
            var blend = root.AddComponent<HandGestureBlendTree>();
            Set(blend, "animator", animator);
            Set(blend, "hand", hand);
            root.AddComponent<FirstPersonArmsRig>();

            FirstPersonArmsRig.SetLayerRecursively(root.transform, LayerMask.NameToLayer(ProjectSettingsConfigurator.ArmsLayer));
            return Save(root, "MainFPS");
        }

        private static GameObject BuildPhone(Transform parent, Material screenMaterial)
        {
            var phone = new GameObject("PhoneProp");
            phone.transform.SetParent(parent, false);
            phone.transform.localPosition = new Vector3(0.11f, -0.09f, 0.30f);
            phone.transform.localRotation = Quaternion.Euler(-8f, -12f, 0f);

            var body = GameObject.CreatePrimitive(PrimitiveType.Cube);
            body.name = "Body";
            Object.DestroyImmediate(body.GetComponent<Collider>());
            body.transform.SetParent(phone.transform, false);
            body.transform.localScale = new Vector3(0.07f, 0.14f, 0.009f);
            body.GetComponent<Renderer>().sharedMaterial = UrpMaterialFactory.Solid(SgPaths.Panels + "/M_PhoneBody.mat", new Color(0.08f, 0.08f, 0.09f), 0.7f);

            var screen = GameObject.CreatePrimitive(PrimitiveType.Quad); // conserve son MeshCollider : coordonnées UV pour la souris
            screen.name = "Screen";
            screen.transform.SetParent(phone.transform, false);
            screen.transform.localPosition = new Vector3(0f, 0f, -0.0051f);
            screen.transform.localScale = new Vector3(0.062f, 0.124f, 1f);
            screen.GetComponent<Renderer>().sharedMaterial = screenMaterial;
            phone.SetActive(false);
            return phone;
        }

        private static GameObject BuildPlayer(GameObject mainFpsPrefab)
        {
            var root = new GameObject("Apprenant");
            var cc = root.AddComponent<CharacterController>();
            cc.height = 1.75f;
            cc.radius = 0.28f;
            cc.center = new Vector3(0f, 0.875f, 0f);
            cc.stepOffset = 0.3f;

            var head = new GameObject("Head").transform;
            head.SetParent(root.transform, false);
            head.localPosition = new Vector3(0f, 1.62f, 0f);
            var motor = root.AddComponent<PlayerMotor>();
            Set(motor, "head", head);

            var router = root.AddComponent<GestureRouter>();
            SetValue(router, "interactableMask", p => p.intValue = 1 << LayerMask.NameToLayer(ProjectSettingsConfigurator.InteractableLayer));

            var vcamGo = new GameObject("CinemachineFPS");
            vcamGo.transform.SetParent(head, false);
            var vcam = vcamGo.AddComponent<CinemachineCamera>();
            var lens = vcam.Lens;
            lens.FieldOfView = 70f;
            lens.NearClipPlane = 0.05f;
            lens.FarClipPlane = 200f;
            vcam.Lens = lens;
            vcamGo.AddComponent<CinemachineImpulseListener>();

            if (mainFpsPrefab != null)
            {
                var fps = (GameObject)PrefabUtility.InstantiatePrefab(mainFpsPrefab, vcamGo.transform);
                fps.transform.localPosition = Vector3.zero;
                fps.transform.localRotation = Quaternion.identity;
                var blend = fps.GetComponent<HandGestureBlendTree>();
                Set(blend, "router", router);
                Set(blend, "player", motor);
            }
            return Save(root, "Apprenant");
        }

        private static GameObject BuildWorldSpaceHud(DataAssetFactory.DataAssets data)
        {
            var root = new GameObject("WorldSpaceHUD");
            var doc = root.AddComponent<UIDocument>();
            doc.panelSettings = data.WorldPanel;
            doc.visualTreeAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(SgPaths.UI + "/WorldInstructions.uxml");

            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "Panneau";
            Object.DestroyImmediate(quad.GetComponent<Collider>());
            quad.transform.SetParent(root.transform, false);
            quad.transform.localScale = new Vector3(1.2f, 0.75f, 1f);
            var renderer = quad.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = data.WorldMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            var controller = root.AddComponent<WorldSpaceCanvasController>();
            Set(controller, "document", doc);
            Set(controller, "quadRenderer", renderer);
            return Save(root, "WorldSpaceHUD");
        }

        /// <summary>Tableau mural (3,2 × 1,8 m) affichant le rapport World Space en fin de scénario.</summary>
        private static GameObject BuildWorldReport(DataAssetFactory.DataAssets data)
        {
            var root = new GameObject("WorldSpaceReport");
            var doc = root.AddComponent<UIDocument>();
            doc.panelSettings = data.ReportPanel;
            doc.visualTreeAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(SgPaths.UI + "/WorldReport.uxml");

            var frame = GameObject.CreatePrimitive(PrimitiveType.Cube);
            frame.name = "Cadre";
            Object.DestroyImmediate(frame.GetComponent<Collider>());
            frame.transform.SetParent(root.transform, false);
            frame.transform.localPosition = new Vector3(0f, 0f, 0.03f);
            frame.transform.localScale = new Vector3(3.3f, 1.9f, 0.04f);
            frame.GetComponent<Renderer>().sharedMaterial = UrpMaterialFactory.Solid(SgPaths.Panels + "/M_ReportFrame.mat", new Color(0.12f, 0.13f, 0.15f), 0.5f);

            var screen = GameObject.CreatePrimitive(PrimitiveType.Quad);
            screen.name = "Ecran";
            Object.DestroyImmediate(screen.GetComponent<Collider>());
            screen.transform.SetParent(root.transform, false);
            screen.transform.localScale = new Vector3(3.2f, 1.8f, 1f);
            var renderer = screen.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = data.ReportMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off;

            Set(root.AddComponent<WorldReportController>(), "document", doc);
            return Save(root, "WorldSpaceReport");
        }

        private static GameObject BuildGameManager(DataAssetFactory.DataAssets data, SetupReport report)
        {
            var root = new GameObject("GameManager");
            var haptics = root.AddComponent<HapticFeedbackManager>();
            Set(haptics, "backBlow", data.BackBlow);
            Set(haptics, "heimlich", data.Heimlich);
            Set(haptics, "success", data.Success);
            Set(haptics, "error", data.Error);
            var handshake = root.AddComponent<HandshakeSimulator>();
            var fallback = root.AddComponent<GamepadFallback>();
            var voice = root.AddComponent<VoiceCommandRecognizer>();
            var xapi = root.AddComponent<LmsBridgeXAPI>();

            var gm = root.AddComponent<GameManager>();
            var input = AssetDatabase.LoadAssetAtPath<InputActionAsset>(SgPaths.InputActions);
            if (input == null) report.Error("SafeGesturesInputActions.inputactions introuvable (package Input System installé ?).");
            Set(gm, "scoreConfig", data.ScoreConfig);
            Set(gm, "chokeScenario", data.Scenario);
            Set(gm, "postTest", data.PostTest);
            Set(gm, "inputActions", input);
            Set(gm, "haptics", haptics);
            Set(gm, "handshake", handshake);
            Set(gm, "fallback", fallback);
            Set(gm, "voice", voice);
            Set(gm, "xapi", xapi);
            SetValue(gm, "kpis", p =>
            {
                p.arraySize = data.Kpis.Count;
                for (int i = 0; i < data.Kpis.Count; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = data.Kpis[i];
            });
            var path = $"{SgPaths.ResourcesFolder}/GameManager.prefab";
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return prefab;
        }

        // --- Aides ---

        public static GameObject Save(GameObject go, string name)
        {
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, $"{SgPaths.Prefabs}/{name}.prefab");
            Object.DestroyImmediate(go);
            return prefab;
        }

        /// <summary>Affecte un champ [SerializeField] privé (échoue explicitement si le nom ne correspond pas).</summary>
        public static void Set(Object target, string field, Object value) =>
            SetValue(target, field, p => p.objectReferenceValue = value);

        public static void SetValue(Object target, string field, Action<SerializedProperty> assign)
        {
            var so = new SerializedObject(target);
            var property = so.FindProperty(field);
            if (property == null) throw new InvalidOperationException($"Champ sérialisé « {field} » introuvable sur {target.GetType().Name}.");
            assign(property);
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
