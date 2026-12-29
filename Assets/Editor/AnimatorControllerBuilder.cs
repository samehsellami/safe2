using System.Collections.Generic;
using SafeGestures.Animations;
using SafeGestures.Scenario;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace SafeGestures.Editor
{
    /// <summary>
    /// Génère les 5 Animator Controllers (VictimeEtouffement, Apprenant, Temoin, Formateur, MannequinEtouffement)
    /// avec leurs paramètres, états, blend trees et transitions (voir README_MIXAMO.md pour le tableau complet).
    /// </summary>
    public static class AnimatorControllerBuilder
    {
        public sealed class Controllers
        {
            public AnimatorController Victim, Learner, Witness, Trainer, Mannequin;
        }

        private static readonly string[] ChokeBools =
        {
            AnimParams.IsChoking, AnimParams.IsPanicking, AnimParams.IsHoldingThroat, AnimParams.IsKneeling,
            AnimParams.IsUnconscious, AnimParams.BackBlowActive, AnimParams.HeimlichActive, AnimParams.IsRecoveryPosition
        };

        public static Controllers BuildAll(Dictionary<ClipSlot, AnimationClip> clips, HandClipFactory.Clips hand, SetupReport report)
        {
            report.Section("Animator Controllers");
            SgPaths.EnsureFolder(SgPaths.Controllers);
            var result = new Controllers
            {
                Victim = BuildVictim(clips, report),
                Learner = BuildLearner(hand),
                Witness = BuildWitness(clips, report),
                Trainer = BuildTrainer(clips, report),
                Mannequin = BuildMannequin(clips, report)
            };
            AssetDatabase.SaveAssets();
            report.Info("5 Animator Controllers générés dans Assets/Animations/Controllers.");
            return result;
        }

        private static AnimatorController Create(string name)
        {
            string path = $"{SgPaths.Controllers}/{name}.controller";
            if (AssetDatabase.LoadAssetAtPath<AnimatorController>(path) != null) AssetDatabase.DeleteAsset(path);
            return AnimatorController.CreateAnimatorControllerAtPath(path);
        }

        private static AnimatorController BuildVictim(Dictionary<ClipSlot, AnimationClip> clips, SetupReport report)
        {
            var c = Create("VictimeEtouffement");
            foreach (var b in ChokeBools) c.AddParameter(b, AnimatorControllerParameterType.Bool);
            c.AddParameter(AnimParams.IsCoughing, AnimatorControllerParameterType.Trigger);
            var sm = c.layers[0].stateMachine;

            var idle = State(sm, "Idle", clips, ClipSlot.Victim_Idle, new Vector3(0, 0), report);
            var holding = State(sm, "HoldingThroat", clips, ClipSlot.Victim_HoldingThroat, new Vector3(250, 0), report);
            var coughing = State(sm, "Coughing", clips, ClipSlot.Victim_Coughing, new Vector3(500, 0), report);
            var panicking = State(sm, "Panicking", clips, ClipSlot.Victim_Panicking, new Vector3(750, 0), report);
            var hit = State(sm, "HitReact", clips, ClipSlot.Victim_HitReact, new Vector3(650, 150), report);
            var pushed = State(sm, "Pushed", clips, ClipSlot.Victim_Pushed, new Vector3(850, 150), report);
            var kneeling = State(sm, "Kneeling", clips, ClipSlot.Victim_Kneeling, new Vector3(500, -150), report);
            var unconscious = State(sm, "Unconscious", clips, ClipSlot.Victim_Unconscious, new Vector3(750, -150), report);
            sm.defaultState = idle;

            Go(idle, holding, 0.25f, If(AnimParams.IsHoldingThroat));
            Go(holding, coughing, 0.2f, Trigger(AnimParams.IsCoughing));
            Go(coughing, panicking, 0.3f, If(AnimParams.IsPanicking), If(AnimParams.IsChoking));
            Go(coughing, kneeling, 0.4f, If(AnimParams.IsKneeling));
            Go(coughing, unconscious, 0.3f, If(AnimParams.IsUnconscious));
            Go(panicking, kneeling, 0.4f, If(AnimParams.IsKneeling));
            Go(kneeling, unconscious, 0.3f, If(AnimParams.IsUnconscious));

            // Réactions aux gestes, possibles dès que la victime s'étouffe.
            foreach (var from in new[] { holding, coughing, panicking })
            {
                Go(from, hit, 0.05f, If(AnimParams.BackBlowActive), If(AnimParams.IsChoking));
                Go(from, pushed, 0.05f, If(AnimParams.HeimlichActive), If(AnimParams.IsChoking));
            }
            foreach (var reaction in new[] { hit, pushed })
            {
                GoAfter(reaction, panicking, 0.85f, 0.15f, If(AnimParams.IsChoking));
                GoAfter(reaction, coughing, 0.85f, 0.15f, IfNot(AnimParams.IsChoking));
            }

            if (clips.ContainsKey(ClipSlot.Victim_RecoveryPosition))
            {
                var pls = State(sm, "RecoveryPosition", clips, ClipSlot.Victim_RecoveryPosition, new Vector3(1000, -150), report);
                Go(unconscious, pls, 0.5f, If(AnimParams.IsRecoveryPosition));
            }
            EditorUtility.SetDirty(c);
            return c;
        }

        private static AnimatorController BuildMannequin(Dictionary<ClipSlot, AnimationClip> clips, SetupReport report)
        {
            var c = Create("MannequinEtouffement");
            foreach (var b in ChokeBools) c.AddParameter(b, AnimatorControllerParameterType.Bool);
            c.AddParameter(AnimParams.IsCoughing, AnimatorControllerParameterType.Trigger);
            var sm = c.layers[0].stateMachine;

            var neutral = State(sm, "Neutral", clips, ClipSlot.Mannequin_Neutral, new Vector3(0, 0), report);
            var choking = State(sm, "ChokingIdle", clips, ClipSlot.Mannequin_ChokingIdle, new Vector3(250, 0), report);
            var backBlow = State(sm, "BackBlowReact", clips, ClipSlot.Mannequin_BackBlowReact, new Vector3(150, 150), report);
            var heimlich = State(sm, "HeimlichReact", clips, ClipSlot.Mannequin_HeimlichReact, new Vector3(350, 150), report);
            var relief = State(sm, "Relief", clips, ClipSlot.Mannequin_Relief, new Vector3(500, 0), report);
            sm.defaultState = neutral;

            Go(neutral, choking, 0.25f, If(AnimParams.IsChoking));
            Go(choking, backBlow, 0.05f, If(AnimParams.BackBlowActive));
            Go(choking, heimlich, 0.05f, If(AnimParams.HeimlichActive));
            Go(choking, relief, 0.3f, IfNot(AnimParams.IsChoking));
            foreach (var reaction in new[] { backBlow, heimlich })
            {
                GoAfter(reaction, choking, 0.85f, 0.15f, If(AnimParams.IsChoking));
                GoAfter(reaction, relief, 0.85f, 0.2f, IfNot(AnimParams.IsChoking));
            }
            Go(relief, choking, 0.3f, If(AnimParams.IsChoking));
            EditorUtility.SetDirty(c);
            return c;
        }

        private static AnimatorController BuildWitness(Dictionary<ClipSlot, AnimationClip> clips, SetupReport report)
        {
            var c = Create("Temoin");
            foreach (var p in new[] { AnimParams.IsTalking, AnimParams.IsPanicking, AnimParams.IsLookingAround, AnimParams.IsCallingEmergency })
                c.AddParameter(p, AnimatorControllerParameterType.Bool);
            var sm = c.layers[0].stateMachine;

            var idle = State(sm, "Idle", clips, ClipSlot.Witness_Idle, new Vector3(0, 0), report);
            var talking = State(sm, "Talking", clips, ClipSlot.Witness_Talking, new Vector3(250, 0), report);
            var panic = State(sm, "Panic", clips, ClipSlot.Witness_Panic, new Vector3(250, -150), report);
            var looking = State(sm, "LookingAround", clips, ClipSlot.Witness_LookingAround, new Vector3(250, 150), report);
            var calling = State(sm, "CallingEmergency", clips, ClipSlot.Witness_CallingEmergency, new Vector3(500, 0), report);
            sm.defaultState = idle;

            Go(idle, panic, 0.3f, If(AnimParams.IsPanicking));
            Go(idle, talking, 0.25f, If(AnimParams.IsTalking));
            Go(idle, looking, 0.3f, If(AnimParams.IsLookingAround));
            Go(panic, talking, 0.25f, If(AnimParams.IsTalking));
            Go(panic, looking, 0.3f, If(AnimParams.IsLookingAround), IfNot(AnimParams.IsPanicking));
            Go(panic, idle, 0.3f, IfNot(AnimParams.IsPanicking), IfNot(AnimParams.IsLookingAround), IfNot(AnimParams.IsTalking));
            Go(talking, calling, 0.25f, If(AnimParams.IsCallingEmergency));
            Go(talking, idle, 0.3f, IfNot(AnimParams.IsTalking), IfNot(AnimParams.IsCallingEmergency));
            Go(calling, looking, 0.3f, If(AnimParams.IsLookingAround), IfNot(AnimParams.IsCallingEmergency));
            Go(looking, talking, 0.25f, If(AnimParams.IsTalking));
            Go(looking, panic, 0.3f, If(AnimParams.IsPanicking));
            EditorUtility.SetDirty(c);
            return c;
        }

        private static AnimatorController BuildTrainer(Dictionary<ClipSlot, AnimationClip> clips, SetupReport report)
        {
            var c = Create("Formateur");
            c.AddParameter(AnimParams.IsTalking, AnimatorControllerParameterType.Bool);
            c.AddParameter(AnimParams.Clap, AnimatorControllerParameterType.Trigger);
            var sm = c.layers[0].stateMachine;

            var idle = State(sm, "Idle", clips, ClipSlot.Trainer_Idle, new Vector3(0, 0), report);
            var talking = State(sm, "Talking", clips, ClipSlot.Trainer_Talking, new Vector3(250, 0), report);
            var clapping = State(sm, "Clapping", clips, ClipSlot.Trainer_Clapping, new Vector3(250, 150), report);
            sm.defaultState = idle;

            Go(idle, talking, 0.25f, If(AnimParams.IsTalking));
            Go(talking, idle, 0.3f, IfNot(AnimParams.IsTalking));
            Go(idle, clapping, 0.2f, Trigger(AnimParams.Clap));
            Go(talking, clapping, 0.2f, Trigger(AnimParams.Clap));
            GoAfter(clapping, idle, 0.95f, 0.25f);
            EditorUtility.SetDirty(c);
            return c;
        }

        /// <summary>
        /// Main FPS : états pilotés par handState (AnyState), blend trees 1D backBlowForce / heimlichForce
        /// et 2D handPositionX/Y (précision du placement sur le dos ou l'abdomen).
        /// </summary>
        private static AnimatorController BuildLearner(HandClipFactory.Clips h)
        {
            var c = Create("Apprenant");
            c.AddParameter(AnimParams.HandState, AnimatorControllerParameterType.Int);
            foreach (var f in new[] { AnimParams.BackBlowForce, AnimParams.HeimlichForce, AnimParams.HandPositionX, AnimParams.HandPositionY })
                c.AddParameter(f, AnimatorControllerParameterType.Float);
            var sm = c.layers[0].stateMachine;

            var idle = Simple(sm, "Idle", h.Idle, new Vector3(0, 0));
            var approach = Simple(sm, "Approach", h.Reach, new Vector3(0, 80));
            var behind = Blend2D(c, "BehindVictim", h.BehindC, h.BehindL, h.BehindR, h.BehindU, h.BehindD);
            var backBlow = Blend1D(c, "BackBlow", AnimParams.BackBlowForce, h.BackBlowContact, h.BackBlowRaised);
            var heimlichPosition = Blend2D(c, "HeimlichPosition", h.HeimlichC, h.HeimlichL, h.HeimlichR, h.HeimlichU, h.HeimlichD);
            var heimlichThrust = Blend1D(c, "HeimlichThrust", AnimParams.HeimlichForce, h.HeimlichRest, h.HeimlichDeep);
            var checking = Simple(sm, "CheckingBreathing", h.CheckingBreathing, new Vector3(0, 480));
            var calling = Simple(sm, "CallingHelp", h.CallingHelp, new Vector3(0, 560));
            var pointing = Simple(sm, "Pointing", h.Pointing, new Vector3(0, 640));
            sm.defaultState = idle;

            var byPose = new Dictionary<HandPose, (AnimatorState state, float blend)>
            {
                { HandPose.Idle, (idle, 0.2f) }, { HandPose.Reach, (approach, 0.15f) }, { HandPose.BehindVictim, (behind, 0.15f) },
                { HandPose.BackBlow, (backBlow, 0.06f) }, { HandPose.HeimlichPosition, (heimlichPosition, 0.15f) },
                { HandPose.HeimlichThrust, (heimlichThrust, 0.08f) }, { HandPose.CheckingBreathing, (checking, 0.25f) },
                { HandPose.CallingHelp, (calling, 0.25f) }, { HandPose.Pointing, (pointing, 0.15f) }
            };
            foreach (var kv in byPose)
            {
                var t = sm.AddAnyStateTransition(kv.Value.state);
                t.AddCondition(AnimatorConditionMode.Equals, (int)kv.Key, AnimParams.HandState);
                t.hasExitTime = false;
                t.duration = kv.Value.blend;
                t.canTransitionToSelf = false;
            }
            EditorUtility.SetDirty(c);
            return c;
        }

        // --- Aides ---

        private readonly struct Condition
        {
            public readonly AnimatorConditionMode Mode;
            public readonly string Parameter;
            public Condition(AnimatorConditionMode mode, string parameter) { Mode = mode; Parameter = parameter; }
        }

        private static Condition If(string p) => new Condition(AnimatorConditionMode.If, p);
        private static Condition IfNot(string p) => new Condition(AnimatorConditionMode.IfNot, p);
        private static Condition Trigger(string p) => new Condition(AnimatorConditionMode.If, p);

        private static AnimatorState State(AnimatorStateMachine sm, string name, Dictionary<ClipSlot, AnimationClip> clips, ClipSlot slot, Vector3 position, SetupReport report)
        {
            var state = sm.AddState(name, position);
            if (clips.TryGetValue(slot, out var clip)) state.motion = clip;
            else report.Error($"État « {name} » sans clip ({slot}).");
            return state;
        }

        private static AnimatorState Simple(AnimatorStateMachine sm, string name, Motion motion, Vector3 position)
        {
            var state = sm.AddState(name, position);
            state.motion = motion;
            return state;
        }

        private static AnimatorState Blend1D(AnimatorController c, string name, string parameter, Motion zero, Motion one)
        {
            var state = c.CreateBlendTreeInController(name, out BlendTree tree, 0);
            tree.blendType = BlendTreeType.Simple1D;
            tree.blendParameter = parameter;
            tree.useAutomaticThresholds = false;
            tree.AddChild(zero, 0f);
            tree.AddChild(one, 1f);
            return state;
        }

        private static AnimatorState Blend2D(AnimatorController c, string name, Motion center, Motion left, Motion right, Motion up, Motion down)
        {
            var state = c.CreateBlendTreeInController(name, out BlendTree tree, 0);
            tree.blendType = BlendTreeType.SimpleDirectional2D;
            tree.blendParameter = AnimParams.HandPositionX;
            tree.blendParameterY = AnimParams.HandPositionY;
            tree.AddChild(center, Vector2.zero);
            tree.AddChild(left, new Vector2(-1f, 0f));
            tree.AddChild(right, new Vector2(1f, 0f));
            tree.AddChild(up, new Vector2(0f, 1f));
            tree.AddChild(down, new Vector2(0f, -1f));
            return state;
        }

        private static void Go(AnimatorState from, AnimatorState to, float duration, params Condition[] conditions)
        {
            var t = from.AddTransition(to);
            t.hasExitTime = false;
            t.duration = duration;
            foreach (var cond in conditions) t.AddCondition(cond.Mode, 0f, cond.Parameter);
        }

        private static void GoAfter(AnimatorState from, AnimatorState to, float exitTime, float duration, params Condition[] conditions)
        {
            var t = from.AddTransition(to);
            t.hasExitTime = true;
            t.exitTime = exitTime;
            t.duration = duration;
            foreach (var cond in conditions) t.AddCondition(cond.Mode, 0f, cond.Parameter);
        }
    }
}
