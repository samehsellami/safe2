using SafeGestures.Animations;
using SafeGestures.Scenario.Sequences;
using UnityEditor;
using UnityEngine;
using UnityEngine.Timeline;

namespace SafeGestures.Editor
{
    /// <summary>
    /// Séquences Timeline du scénario : P1 obstruction partielle, P2 passage en obstruction totale,
    /// P3 expulsion de l'objet, P5 arrivée des secours. Les pistes pilotent les paramètres des Animators et les sous-titres ;
    /// les liaisons (bindings) sont faites par SceneBuilder.
    /// </summary>
    public static class TimelineFactory
    {
        public const string VictimTrack = "Victime";
        public const string TrainerTrack = "Formateur";
        public const string TrainerActivationTrack = "Formateur_Activation";
        public const string SubtitlesTrack = "Sous-titres";

        public sealed class Timelines
        {
            public TimelineAsset Partial, Choking, Relief, RescueArrival;
        }

        public static Timelines CreateAll(SetupReport report)
        {
            SgPaths.EnsureFolder(SgPaths.Timelines);
            var t = new Timelines
            {
                Partial = Create("TL_P1_ObstructionPartielle"),
                Choking = Create("TL_P2_ObstructionTotale"),
                Relief = Create("TL_P3_Expulsion"),
                RescueArrival = Create("TL_P5_ArriveeSecours")
            };

            // P1 : obstruction partielle — la victime tousse fort (état Coughing posé par le code), le témoin réagit.
            var partialSubs = t.Partial.CreateTrack<SubtitleTrack>(null, SubtitlesTrack);
            Subtitle(partialSubs, 0.5, 3.5, "Elle tousse fort, le visage rouge, et se tient la gorge.", "tl_p0_toux");
            Subtitle(partialSubs, 4.5, 3.0, "Le témoin : « Elle a avalé de travers ! »", "tl_p0_temoin");

            // P2 : passage en obstruction totale — plus de toux, mains à la gorge, suffocation.
            var victim = t.Choking.CreateTrack<AnimatorParameterTrack>(null, VictimTrack);
            Param(victim, 0.5, AnimParams.IsPanicking, AnimatorParameterKind.Bool, true);
            var subs = t.Choking.CreateTrack<SubtitleTrack>(null, SubtitlesTrack);
            Subtitle(subs, 0.0, 3.0, "Elle cesse de tousser, porte les mains à sa gorge et ne respire plus.", "tl_p1_gorge");
            Subtitle(subs, 3.2, 3.0, "Le témoin : « Elle ne fait plus de bruit ! Faites quelque chose ! »", "tl_p1_temoin");

            // P3 : expulsion — toux de soulagement puis reprise du souffle.
            var relief = t.Relief.CreateTrack<AnimatorParameterTrack>(null, VictimTrack);
            Param(relief, 0.1, AnimParams.IsCoughing, AnimatorParameterKind.Trigger, true);
            var reliefSubs = t.Relief.CreateTrack<SubtitleTrack>(null, SubtitlesTrack);
            Subtitle(reliefSubs, 0.0, 3.5, "L'objet est expulsé : la victime tousse et reprend son souffle.", "tl_p2_expulse");

            // P5 : l'équipe (jouée par le formateur) entre, parle, prend le relais.
            var activation = t.RescueArrival.CreateTrack<ActivationTrack>(null, TrainerActivationTrack);
            var on = activation.CreateDefaultClip();
            on.start = 0;
            on.duration = 6;
            activation.postPlaybackState = ActivationTrack.PostPlaybackState.Active;
            var trainer = t.RescueArrival.CreateTrack<AnimatorParameterTrack>(null, TrainerTrack);
            Param(trainer, 0.5, AnimParams.IsTalking, AnimatorParameterKind.Bool, true);
            Param(trainer, 5.0, AnimParams.IsTalking, AnimatorParameterKind.Bool, false);
            var arrivalSubs = t.RescueArrival.CreateTrack<SubtitleTrack>(null, SubtitlesTrack);
            Subtitle(arrivalSubs, 0.5, 4.5, "Équipe de secours : « Bonjour, nous prenons le relais. Vous avez bien fait de rester auprès d'elle. »", "tl_p4_secours");

            foreach (var tl in new[] { t.Partial, t.Choking, t.Relief, t.RescueArrival }) EditorUtility.SetDirty(tl);
            AssetDatabase.SaveAssets();
            report.Info("Timelines : obstruction partielle (8 s), passage en obstruction totale (6 s), expulsion (3,5 s), arrivée des secours (6 s).");
            return t;
        }

        private static TimelineAsset Create(string name)
        {
            // L'asset existant est vidé et réutilisé (même GUID) : les scènes déjà générées gardent leurs références.
            string path = $"{SgPaths.Timelines}/{name}.playable";
            var timeline = AssetDatabase.LoadAssetAtPath<TimelineAsset>(path);
            if (timeline == null)
            {
                timeline = ScriptableObject.CreateInstance<TimelineAsset>();
                AssetDatabase.CreateAsset(timeline, path);
                return timeline;
            }
            foreach (var track in new System.Collections.Generic.List<TrackAsset>(timeline.GetRootTracks())) timeline.DeleteTrack(track);
            return timeline;
        }

        private static void Param(TrackAsset track, double start, string parameter, AnimatorParameterKind kind, bool value)
        {
            var clip = track.CreateClip<AnimatorParameterClip>();
            clip.start = start;
            clip.duration = 0.5;
            clip.displayName = $"{parameter} = {(kind == AnimatorParameterKind.Trigger ? "trigger" : value.ToString())}";
            var asset = (AnimatorParameterClip)clip.asset;
            asset.template.parameter = parameter;
            asset.template.kind = kind;
            asset.template.boolValue = value;
            EditorUtility.SetDirty(asset);
        }

        private static void Subtitle(TrackAsset track, double start, double duration, string text, string voiceId)
        {
            var clip = track.CreateClip<SubtitleClip>();
            clip.start = start;
            clip.duration = duration;
            clip.displayName = voiceId;
            var asset = (SubtitleClip)clip.asset;
            asset.template.text = text;
            asset.template.voiceId = voiceId;
            EditorUtility.SetDirty(asset);
        }
    }
}
