using System.Linq;
using SafeGestures.Animations;
using SafeGestures.Core;
using SafeGestures.FirstPerson;
using SafeGestures.Scenario;
using SafeGestures.UI;
using SafeGestures.Voice;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Playables;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.Timeline;
using UnityEngine.UIElements;

namespace SafeGestures.Editor
{
    /// <summary>
    /// Génère les 6 scènes (S00_Boot → S05_PostTest), les câble entièrement (aucune référence à compléter à la main)
    /// et les inscrit dans les Build Settings, S00_Boot en premier.
    /// </summary>
    public static class SceneBuilder
    {
        private static Vector3 layoutSize = new Vector3(10f, 9f, 4f);

        public static void BuildAll(SetupSettings settings, PrefabBuilder.Prefabs prefabs, DataAssetFactory.DataAssets data, TimelineFactory.Timelines timelines, SetupReport report)
        {
            layoutSize = new Vector3(settings.roomWidth, settings.roomDepth, settings.corridorDepth);
            report.Section("Scènes");
            SgPaths.EnsureFolder(SgPaths.Scenes);
            var missing = new System.Collections.Generic.List<string>();
            if (prefabs == null) missing.Add("tous les prefabs");
            else
                foreach (var (name, go) in new (string, GameObject)[]
                         {
                             ("Victime", prefabs.Victim), ("Témoin", prefabs.Witness), ("Formateur", prefabs.Trainer), ("Mannequin", prefabs.Mannequin),
                             ("Joueur FPS", prefabs.Player), ("HUD 3D", prefabs.WorldSpaceHud), ("Rapport mural", prefabs.WorldReport), ("Invite manette", prefabs.GamepadPrompt)
                         })
                    if (go == null) missing.Add(name);
            if (missing.Count > 0)
                report.Error("Prefabs non créés : " + string.Join(", ", missing) +
                             ". Cause habituelle : personnages Mixamo absents de Assets/ThirdParty/Mixamo (étape 2, choix des rôles). Les scènes qui en dépendent ne peuvent pas être générées.");

            Try("S00_Boot", report, () => BuildBoot(data));
            Try("S01_Accueil", report, () => BuildAccueil(data));
            Try("S02_Tutoriel", report, () => BuildTutorial(prefabs, data, report));
            Try("S03_Scenario_Etouffement", report, () => BuildScenario(prefabs, data, timelines, report));
            Try("S04_Debriefing", report, () => BuildDebriefing(prefabs, data, report));
            Try("S05_PostTest", report, () => BuildPostTest(data));
            EditorBuildSettings.scenes = SceneNames.All
                .Where(n => System.IO.File.Exists(SgPaths.Scene(n)))
                .Select(n => new EditorBuildSettingsScene(SgPaths.Scene(n), true)).ToArray();
            report.Info($"{EditorBuildSettings.scenes.Length} scène(s) sur 6 générées et ajoutées aux Build Settings (S00_Boot en scène de démarrage).");
        }

        /// <summary>Une scène en échec n'empêche plus de générer les suivantes ; la cause exacte est écrite dans le rapport.</summary>
        private static void Try(string sceneName, SetupReport report, System.Action build)
        {
            try
            {
                build();
            }
            catch (System.Exception ex)
            {
                var frame = ex.StackTrace?.Split('\n').FirstOrDefault(l => l.Contains("SafeGestures"))?.Trim();
                report.Error($"{sceneName} non générée : {ex.GetType().Name} — {ex.Message}" + (frame != null ? $" ({frame})" : string.Empty));
                Debug.LogException(ex);
            }
        }

        private static void BuildBoot(DataAssetFactory.DataAssets d)
        {
            var scene = NewScene();
            MenuCamera(Color.black);
            var doc = Doc("Boot", d.ScreenPanel, "Boot.uxml", 0);
            var boot = doc.gameObject.AddComponent<BootLoader>();
            PrefabBuilder.Set(boot, "document", doc);
            Save(scene, SceneNames.Boot);
        }

        private static void BuildAccueil(DataAssetFactory.DataAssets d)
        {
            var scene = NewScene();
            MenuCamera(new Color(0.06f, 0.09f, 0.12f));
            var doc = Doc("Accueil", d.ScreenPanel, "Accueil.uxml", 0);
            PrefabBuilder.Set(doc.gameObject.AddComponent<AccueilUI>(), "document", doc);
            EventSystemObject();
            Save(scene, SceneNames.Accueil);
        }

        private static void BuildPostTest(DataAssetFactory.DataAssets d)
        {
            var scene = NewScene();
            MenuCamera(new Color(0.06f, 0.09f, 0.12f));
            var doc = Doc("PostTest", d.ScreenPanel, "PostTest.uxml", 0);
            PrefabBuilder.Set(doc.gameObject.AddComponent<PostTestUI>(), "document", doc);
            EventSystemObject();
            Save(scene, SceneNames.PostTest);
        }

        private static void BuildTutorial(PrefabBuilder.Prefabs p, DataAssetFactory.DataAssets d, SetupReport report)
        {
            var scene = NewScene();
            var env = new GameObject("Environnement").transform;
            var layout = HospitalLayoutBuilder.Build(env, false, layoutSize, report);
            if (layout == null) return;
            Lighting(layout, false);
            var (main, overlay) = FpsCameras();

            var player = Place(p.Player, layout.PlayerSpawnRoom, 0f);
            WirePlayer(player, main, overlay);
            var mannequin = Place(p.Mannequin, layout.VictimPosition, 180f);
            var trainer = Place(p.Trainer, layout.TrainerPosition, YawTowards(layout.TrainerPosition, layout.VictimPosition));
            var world = Place(p.WorldSpaceHud, layout.VictimPosition, 0f).GetComponent<WorldSpaceCanvasController>();
            PrefabBuilder.Set(world, "follow", mannequin.transform);
            var (hud, feedback) = Hud(p, d, world);

            var tutorial = new GameObject("TutorialController").AddComponent<TutorialController>();
            PrefabBuilder.Set(tutorial, "mannequin", mannequin.GetComponent<ChokeReactionDriver>());
            PrefabBuilder.Set(tutorial, "trainer", trainer.GetComponent<MixamoAnimationDriver>());
            PrefabBuilder.Set(tutorial, "player", player.GetComponent<PlayerMotor>());
            PrefabBuilder.Set(tutorial, "router", player.GetComponent<GestureRouter>());
            PrefabBuilder.Set(tutorial, "hand", player.GetComponentInChildren<HandController>(true));
            PrefabBuilder.Set(tutorial, "hud", hud);
            PrefabBuilder.Set(tutorial, "feedback", feedback);
            EventSystemObject();
            Save(scene, SceneNames.Tutoriel);
        }

        private static void BuildScenario(PrefabBuilder.Prefabs p, DataAssetFactory.DataAssets d, TimelineFactory.Timelines t, SetupReport report)
        {
            var scene = NewScene();
            var env = new GameObject("Environnement").transform;
            var layout = HospitalLayoutBuilder.Build(env, true, layoutSize, report);
            if (layout == null) return;
            Lighting(layout, true);
            var (main, overlay) = FpsCameras();

            var player = Place(p.Player, layout.PlayerSpawnCorridor, 0f);
            WirePlayer(player, main, overlay);
            var victim = Place(p.Victim, layout.VictimPosition, 180f);
            var witness = Place(p.Witness, layout.WitnessPosition, YawTowards(layout.WitnessPosition, layout.VictimPosition));
            var trainer = Place(p.Trainer, layout.DoorPosition, 0f);
            trainer.name = "Formateur_EquipeSecours";
            trainer.SetActive(false); // activé par la Timeline P4

            var world = Place(p.WorldSpaceHud, layout.VictimPosition, 0f).GetComponent<WorldSpaceCanvasController>();
            PrefabBuilder.Set(world, "follow", victim.transform);
            var (hud, feedback) = Hud(p, d, world);

            var phoneDoc = Doc("PhoneDialog", d.PhonePanel, "AlertDialog.uxml", 0);
            var alert = phoneDoc.gameObject.AddComponent<AlertDialogController>();
            PrefabBuilder.Set(alert, "document", phoneDoc);
            PrefabBuilder.Set(alert, "overlayCamera", overlay);
            var screen = player.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == "Screen");
            if (screen != null) PrefabBuilder.Set(alert, "screenCollider", screen.GetComponent<Collider>());
            else report.Error("Écran du téléphone introuvable dans MainFPS.");

            // Rapport World Space : tableau sur le mur gauche de la salle, face à l'intérieur.
            var reportBoard = Place(p.WorldReport, new Vector3(layout.Room.xMin + 0.08f, 1.75f, layout.Room.center.y), -90f);

            var rescue = new GameObject("RescueCall").AddComponent<RescueCallController>();
            PrefabBuilder.Set(rescue, "dialog", alert);
            PrefabBuilder.Set(rescue, "feedback", feedback);

            var victimAnimator = victim.GetComponent<Animator>();
            var partial = Director("Sequence_P1_ObstructionPartielle", t.Partial, victimAnimator, null, feedback);
            var choking = Director("Sequence_P2_ObstructionTotale", t.Choking, victimAnimator, null, feedback);
            var relief = Director("Sequence_P3_Expulsion", t.Relief, victimAnimator, null, feedback);
            var arrival = Director("Sequence_P5_ArriveeSecours", t.RescueArrival, null, trainer, feedback);

            var controller = new GameObject("ScenarioController").AddComponent<ScenarioController>();
            PrefabBuilder.Set(controller, "victim", victim.GetComponent<ChokeReactionDriver>());
            PrefabBuilder.Set(controller, "witness", witness.GetComponent<MixamoAnimationDriver>());
            PrefabBuilder.Set(controller, "player", player.GetComponent<PlayerMotor>());
            PrefabBuilder.Set(controller, "gestures", player.GetComponent<GestureRouter>());
            PrefabBuilder.Set(controller, "hand", player.GetComponentInChildren<HandController>(true));
            PrefabBuilder.Set(controller, "feedback", feedback);
            PrefabBuilder.Set(controller, "hud", hud);
            PrefabBuilder.Set(controller, "rescueCall", rescue);
            PrefabBuilder.Set(controller, "worldReport", reportBoard.GetComponent<WorldReportController>());
            PrefabBuilder.Set(controller, "partialSequence", partial);
            PrefabBuilder.Set(controller, "chokingSequence", choking);
            PrefabBuilder.Set(controller, "reliefSequence", relief);
            PrefabBuilder.Set(controller, "rescueArrivalSequence", arrival);
            EventSystemObject();
            Save(scene, SceneNames.Scenario);
        }

        private static void BuildDebriefing(PrefabBuilder.Prefabs p, DataAssetFactory.DataAssets d, SetupReport report)
        {
            var scene = NewScene();
            var env = new GameObject("Environnement").transform;
            var layout = HospitalLayoutBuilder.Build(env, false, layoutSize, report);
            if (layout == null) return;
            Lighting(layout, false);

            var camera = MenuCamera(Color.black);
            camera.clearFlags = CameraClearFlags.Skybox;
            var target = new Vector3(-1.2f, 0f, layout.Room.center.y);
            camera.transform.position = new Vector3(0.6f, 1.55f, layout.Room.yMin + 1.2f);
            camera.transform.LookAt(target + Vector3.up * 1.3f);
            camera.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            var trainer = Place(p.Trainer, target, YawTowards(target, camera.transform.position));

            var doc = Doc("Debriefing", d.ScreenPanel, "Debriefing.uxml", 0);
            var ui = doc.gameObject.AddComponent<DebriefingUI>();
            PrefabBuilder.Set(ui, "document", doc);
            PrefabBuilder.Set(ui, "trainer", trainer.GetComponent<MixamoAnimationDriver>());
            EventSystemObject();
            Save(scene, SceneNames.Debriefing);
        }

        // --- Aides ---

        private static Scene NewScene() => EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        private static void Save(Scene scene, string name) => EditorSceneManager.SaveScene(scene, SgPaths.Scene(name));

        private static UIDocument Doc(string name, PanelSettings panel, string uxml, int order)
        {
            var go = new GameObject(name);
            var doc = go.AddComponent<UIDocument>();
            doc.panelSettings = panel;
            doc.visualTreeAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>($"{SgPaths.UI}/{uxml}");
            doc.sortingOrder = order;
            return doc;
        }

        private static Camera MenuCamera(Color background)
        {
            var go = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = go.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = background;
            go.AddComponent<AudioListener>();
            return cam;
        }

        private static (Camera main, Camera overlay) FpsCameras()
        {
            var main = MenuCamera(Color.black);
            main.clearFlags = CameraClearFlags.Skybox;
            main.nearClipPlane = 0.05f;
            main.gameObject.AddComponent<CinemachineBrain>();
            var mainData = main.GetUniversalAdditionalCameraData();
            mainData.renderPostProcessing = true;

            var overlayGo = new GameObject("OverlayCamera_FirstPersonArms");
            overlayGo.transform.SetParent(main.transform, false);
            var overlay = overlayGo.AddComponent<Camera>();
            overlay.cullingMask = 1 << LayerMask.NameToLayer(ProjectSettingsConfigurator.ArmsLayer);
            overlay.nearClipPlane = 0.01f;
            overlay.farClipPlane = 5f;
            var overlayData = overlay.GetUniversalAdditionalCameraData();
            overlayData.renderType = CameraRenderType.Overlay;
            overlayData.renderShadows = false;
            main.cullingMask &= ~(1 << LayerMask.NameToLayer(ProjectSettingsConfigurator.ArmsLayer));
            mainData.cameraStack.Add(overlay);
            return (main, overlay);
        }

        private static void WirePlayer(GameObject player, Camera main, Camera overlay)
        {
            var rig = player.GetComponentInChildren<FirstPersonArmsRig>(true);
            PrefabBuilder.Set(rig, "baseCamera", main);
            PrefabBuilder.Set(rig, "overlayCamera", overlay);
            PrefabBuilder.Set(player.GetComponent<GestureRouter>(), "aimCamera", main);
        }

        private static (HudController hud, FeedbackController feedback) Hud(PrefabBuilder.Prefabs p, DataAssetFactory.DataAssets d, WorldSpaceCanvasController world)
        {
            var doc = Doc("HUD", d.ScreenPanel, "HUD.uxml", 10);
            var hud = doc.gameObject.AddComponent<HudController>();
            var audio = doc.gameObject.AddComponent<AudioSource>();
            audio.playOnAwake = false;
            audio.spatialBlend = 0f;
            var feedback = doc.gameObject.AddComponent<FeedbackController>();
            PrefabBuilder.Set(feedback, "hud", hud);
            PrefabBuilder.Set(feedback, "worldInstructions", world);
            PrefabBuilder.Set(feedback, "voiceSource", audio);
            PrefabBuilder.Set(doc.gameObject.AddComponent<VoiceCommandHUD>(), "hud", hud);
            var prompt = (GameObject)PrefabUtility.InstantiatePrefab(p.GamepadPrompt);
            PrefabBuilder.Set(prompt.GetComponent<GamepadPromptUI>(), "hud", hud);
            return (hud, feedback);
        }

        private static PlayableDirector Director(string name, TimelineAsset timeline, Animator target, GameObject trainer, FeedbackController feedback)
        {
            var director = new GameObject(name).AddComponent<PlayableDirector>();
            director.playableAsset = timeline;
            director.playOnAwake = false;
            director.extrapolationMode = DirectorWrapMode.None;
            foreach (var track in timeline.GetOutputTracks())
            {
                switch (track.name)
                {
                    case TimelineFactory.VictimTrack: director.SetGenericBinding(track, target); break;
                    case TimelineFactory.TrainerTrack: director.SetGenericBinding(track, trainer ? trainer.GetComponent<Animator>() : null); break;
                    case TimelineFactory.TrainerActivationTrack: director.SetGenericBinding(track, trainer); break;
                    case TimelineFactory.SubtitlesTrack: director.SetGenericBinding(track, feedback); break;
                }
            }
            return director;
        }

        private static GameObject Place(GameObject prefab, Vector3 position, float yaw)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            go.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            return go;
        }

        private static float YawTowards(Vector3 from, Vector3 to)
        {
            Vector3 d = to - from;
            d.y = 0f;
            return d.sqrMagnitude < 0.0001f ? 0f : Quaternion.LookRotation(d).eulerAngles.y;
        }

        private static void Lighting(HospitalLayoutBuilder.Layout layout, bool corridor)
        {
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.42f, 0.44f, 0.47f);

            var sun = new GameObject("Lumière directionnelle").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 0.6f;
            sun.color = new Color(1f, 0.96f, 0.9f);
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(55f, -30f, 0f);

            void Ceiling(string name, Vector3 position)
            {
                var light = new GameObject(name).AddComponent<Light>();
                light.type = LightType.Point;
                light.intensity = 3f;
                light.range = 7f;
                light.color = new Color(0.96f, 0.98f, 1f);
                light.shadows = LightShadows.None;
                light.transform.position = position;
            }

            // Un plafonnier tous les 3 m environ, quelle que soit la taille de la salle.
            float y = layout.WallHeight - 0.3f;
            int index = 0;
            for (float x = layout.Room.xMin + 1.5f; x < layout.Room.xMax; x += 3f)
            for (float z = layout.Room.yMin + 1.5f; z < layout.Room.yMax; z += 3f)
                Ceiling($"Plafonnier_Salle_{++index}", new Vector3(x, y, z));
            if (corridor)
                for (float x = layout.Corridor.xMin + 1.5f; x < layout.Corridor.xMax; x += 3f)
                    Ceiling($"Plafonnier_Couloir_{++index}", new Vector3(x, y, layout.Corridor.center.y));

            var volume = new GameObject("Global Volume").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProjectSettingsConfigurator.VolumeProfilePath);
        }

        private static void EventSystemObject() =>
            new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
    }
}
