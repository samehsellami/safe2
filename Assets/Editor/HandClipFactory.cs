using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace SafeGestures.Editor
{
    /// <summary>
    /// Génère les clips de la main FPS (Animator « Apprenant ») en animant le transform « HandRoot » du prefab MainFPS
    /// (repère caméra : X à droite, Y en haut, Z vers l'avant). Fonctionne avec ou sans rig : le modèle CGTrader
    /// est enfant de HandRoot/HandTremble/ModelOffset.
    /// </summary>
    public static class HandClipFactory
    {
        public const string AnimatedPath = "HandRoot";

        public readonly struct Pose
        {
            public readonly Vector3 Position;
            public readonly Vector3 Euler;
            public Pose(float x, float y, float z, float rx, float ry, float rz) { Position = new Vector3(x, y, z); Euler = new Vector3(rx, ry, rz); }
            public Pose Offset(float dx, float dy) => new Pose(Position.x + dx, Position.y + dy, Position.z, Euler.x, Euler.y, Euler.z);
        }

        // Poses par défaut (documentées dans README.md, section « Prefab MainFPS »).
        public static readonly Pose Idle = new Pose(0.17f, -0.25f, 0.38f, 8f, -10f, 4f);
        public static readonly Pose Reach = new Pose(0.08f, -0.12f, 0.58f, -15f, -5f, 0f);
        public static readonly Pose Behind = new Pose(0.10f, -0.16f, 0.50f, -20f, 0f, 0f);
        public static readonly Pose BackBlowContact = new Pose(0.10f, -0.18f, 0.56f, -5f, 0f, 0f);
        public static readonly Pose BackBlowRaised = new Pose(0.10f, 0.00f, 0.45f, -45f, 0f, 0f);
        public static readonly Pose HeimlichRest = new Pose(0.04f, -0.33f, 0.46f, 0f, -15f, -80f);
        public static readonly Pose HeimlichDeep = new Pose(0.04f, -0.28f, 0.62f, -25f, -15f, -60f);
        public static readonly Pose Checking = new Pose(0.02f, -0.10f, 0.45f, 0f, 80f, 0f);
        public static readonly Pose Calling = new Pose(0.12f, -0.10f, 0.32f, -10f, -25f, 0f);
        public static readonly Pose Pointing = new Pose(0.20f, -0.12f, 0.62f, -5f, -12f, 0f);

        public sealed class Clips
        {
            public AnimationClip Idle, Reach, CheckingBreathing, CallingHelp, Pointing;
            public AnimationClip BackBlowContact, BackBlowRaised, HeimlichRest, HeimlichDeep;
            public AnimationClip BehindC, BehindL, BehindR, BehindU, BehindD;
            public AnimationClip HeimlichC, HeimlichL, HeimlichR, HeimlichU, HeimlichD;
        }

        public static Clips CreateAll(SetupReport report)
        {
            SgPaths.EnsureFolder(SgPaths.HandClips);
            const float lateral = 0.12f, vertical = 0.10f;
            var c = new Clips
            {
                Idle = Save("Hand_Idle", true, (0f, Idle), (1f, Idle.Offset(0f, 0.005f)), (2f, Idle)),
                Reach = Save("Hand_Reach_Shoulder", false, (0f, Reach)),
                CheckingBreathing = Save("Hand_CheckingBreathing", true, (0f, Checking), (1.875f, new Pose(0.02f, -0.10f, 0.454f, 0f, 80f, 0f)), (3.75f, Checking)),
                CallingHelp = Save("Hand_CallingHelp", false, (0f, Calling)),
                Pointing = Save("Hand_Pointing", false, (0f, Pointing)),
                BackBlowContact = Save("Hand_BackBlow_Contact", false, (0f, BackBlowContact)),
                BackBlowRaised = Save("Hand_BackBlow_Raised", false, (0f, BackBlowRaised)),
                HeimlichRest = Save("Hand_Heimlich_Rest", false, (0f, HeimlichRest)),
                HeimlichDeep = Save("Hand_Heimlich_Deep", false, (0f, HeimlichDeep)),
                BehindC = Save("Hand_Behind_Center", false, (0f, Behind)),
                BehindL = Save("Hand_Behind_Left", false, (0f, Behind.Offset(-lateral, 0f))),
                BehindR = Save("Hand_Behind_Right", false, (0f, Behind.Offset(lateral, 0f))),
                BehindU = Save("Hand_Behind_Up", false, (0f, Behind.Offset(0f, vertical))),
                BehindD = Save("Hand_Behind_Down", false, (0f, Behind.Offset(0f, -vertical))),
                HeimlichC = Save("Hand_HeimlichPos_Center", false, (0f, HeimlichRest)),
                HeimlichL = Save("Hand_HeimlichPos_Left", false, (0f, HeimlichRest.Offset(-lateral * 0.7f, 0f))),
                HeimlichR = Save("Hand_HeimlichPos_Right", false, (0f, HeimlichRest.Offset(lateral * 0.7f, 0f))),
                HeimlichU = Save("Hand_HeimlichPos_Up", false, (0f, HeimlichRest.Offset(0f, vertical * 0.6f))),
                HeimlichD = Save("Hand_HeimlichPos_Down", false, (0f, HeimlichRest.Offset(0f, -vertical * 0.6f)))
            };
            report.Info("19 clips de main générés (Assets/Animations/Apprenant).");
            return c;
        }

        private static AnimationClip Save(string name, bool loop, params (float time, Pose pose)[] keys)
        {
            string path = $"{SgPaths.HandClips}/{name}.anim";
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            bool create = clip == null;
            if (create) clip = new AnimationClip { name = name };
            clip.ClearCurves();

            var px = new List<Keyframe>(); var py = new List<Keyframe>(); var pz = new List<Keyframe>();
            var qx = new List<Keyframe>(); var qy = new List<Keyframe>(); var qz = new List<Keyframe>(); var qw = new List<Keyframe>();
            // Un clip statique reçoit deux clés identiques (durée non nulle, nécessaire aux blend trees).
            var list = new List<(float, Pose)>(keys);
            if (list.Count == 1) list.Add((0.5f, keys[0].pose));
            foreach (var (t, pose) in list)
            {
                var q = Quaternion.Euler(pose.Euler);
                px.Add(new Keyframe(t, pose.Position.x)); py.Add(new Keyframe(t, pose.Position.y)); pz.Add(new Keyframe(t, pose.Position.z));
                qx.Add(new Keyframe(t, q.x)); qy.Add(new Keyframe(t, q.y)); qz.Add(new Keyframe(t, q.z)); qw.Add(new Keyframe(t, q.w));
            }
            clip.SetCurve(AnimatedPath, typeof(Transform), "m_LocalPosition.x", new AnimationCurve(px.ToArray()));
            clip.SetCurve(AnimatedPath, typeof(Transform), "m_LocalPosition.y", new AnimationCurve(py.ToArray()));
            clip.SetCurve(AnimatedPath, typeof(Transform), "m_LocalPosition.z", new AnimationCurve(pz.ToArray()));
            clip.SetCurve(AnimatedPath, typeof(Transform), "m_LocalRotation.x", new AnimationCurve(qx.ToArray()));
            clip.SetCurve(AnimatedPath, typeof(Transform), "m_LocalRotation.y", new AnimationCurve(qy.ToArray()));
            clip.SetCurve(AnimatedPath, typeof(Transform), "m_LocalRotation.z", new AnimationCurve(qz.ToArray()));
            clip.SetCurve(AnimatedPath, typeof(Transform), "m_LocalRotation.w", new AnimationCurve(qw.ToArray()));
            clip.EnsureQuaternionContinuity();

            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = loop;
            AnimationUtility.SetAnimationClipSettings(clip, settings);

            if (create) AssetDatabase.CreateAsset(clip, path);
            else EditorUtility.SetDirty(clip);
            return clip;
        }
    }
}
