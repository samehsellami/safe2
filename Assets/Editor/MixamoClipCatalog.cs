using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace SafeGestures.Editor
{
    public enum ClipSlot
    {
        Victim_Idle, Victim_HoldingThroat, Victim_Coughing, Victim_Panicking, Victim_HitReact, Victim_Pushed,
        Victim_Kneeling, Victim_Unconscious, Victim_RecoveryPosition,
        Witness_Idle, Witness_Talking, Witness_Panic, Witness_LookingAround, Witness_CallingEmergency,
        Trainer_Idle, Trainer_Talking, Trainer_Clapping,
        Mannequin_Neutral, Mannequin_ChokingIdle, Mannequin_BackBlowReact, Mannequin_HeimlichReact, Mannequin_Relief
    }

    /// <summary>
    /// Correspondance état d'Animator → clip Mixamo « Without Skin », par mots-clés du nom de fichier (ordre de priorité),
    /// avec le moment du scénario où l'état est joué (repris dans README_MIXAMO.md et le rapport d'installation).
    /// </summary>
    public static class MixamoClipCatalog
    {
        public sealed class SlotSpec
        {
            public ClipSlot Slot;
            public string[] Keywords;
            public string[] Exclude = new string[0];
            public bool Loop;
            public bool Required = true;
            public string Moment;
        }

        public static readonly SlotSpec[] All =
        {
            new SlotSpec { Slot = ClipSlot.Victim_Idle, Keywords = new[] { "idle", "standingidle", "breathingidle", "happyidle" }, Exclude = new[] { "kneel", "sleep", "sit", "lying", "talk" }, Loop = true, Moment = "Début de S03, avant l'étouffement" },
            new SlotSpec { Slot = ClipSlot.Victim_HoldingThroat, Keywords = new[] { "holdingthroat", "throat", "chestpain" }, Loop = true, Moment = "P1 : la victime porte la main à sa gorge (isHoldingThroat)" },
            new SlotSpec { Slot = ClipSlot.Victim_Coughing, Keywords = new[] { "coughing", "cough" }, Loop = true, Moment = "P1 : toux (trigger isCoughing, Timeline 2,5 s) ; P2 : toux après expulsion" },
            new SlotSpec { Slot = ClipSlot.Victim_Panicking, Keywords = new[] { "choking", "holdingthroat", "throat", "chestpain", "panic", "scared", "terrified" }, Loop = true, Moment = "P1–P2 : suffocation (isPanicking + isChoking, Timeline 5 s)" },
            new SlotSpec { Slot = ClipSlot.Victim_HitReact, Keywords = new[] { "hitreact", "hitreaction", "reacthit", "hit" }, Moment = "P2 : réaction à chaque claque dans le dos (backBlowActive)" },
            new SlotSpec { Slot = ClipSlot.Victim_Pushed, Keywords = new[] { "pushed", "beingpushed", "pushing" }, Moment = "P2 : réaction à chaque compression abdominale (heimlichActive)" },
            new SlotSpec { Slot = ClipSlot.Victim_Kneeling, Keywords = new[] { "fallingtoknees", "standingtokneeling", "kneel" }, Moment = "Fin P2 → P4 : victime affaiblie à genoux (isKneeling)" },
            new SlotSpec { Slot = ClipSlot.Victim_Unconscious, Keywords = new[] { "unconscious", "dying", "death", "fallingback", "knockedout", "faint" }, Moment = "Variante : perte de connaissance après expulsion (isUnconscious)" },
            new SlotSpec { Slot = ClipSlot.Victim_RecoveryPosition, Keywords = new[] { "recovery", "lyingside", "lying", "laying", "sleeping" }, Loop = true, Required = false, Moment = "Variante : PLS (isRecoveryPosition)" },

            new SlotSpec { Slot = ClipSlot.Witness_Idle, Keywords = new[] { "idle", "standingidle" }, Exclude = new[] { "kneel", "sleep", "sit", "lying", "talk" }, Loop = true, Moment = "Témoin au repos" },
            new SlotSpec { Slot = ClipSlot.Witness_Talking, Keywords = new[] { "talking", "talk" }, Exclude = new[] { "phone" }, Loop = true, Moment = "Témoin répondant à la consigne de l'apprenant" },
            new SlotSpec { Slot = ClipSlot.Witness_Panic, Keywords = new[] { "panic", "terrified", "scared", "nervous" }, Loop = true, Moment = "P1–P2 : témoin paniqué" },
            new SlotSpec { Slot = ClipSlot.Witness_LookingAround, Keywords = new[] { "lookingaround", "lookaround", "looking" }, Loop = true, Moment = "P4 : témoin attendant les secours" },
            new SlotSpec { Slot = ClipSlot.Witness_CallingEmergency, Keywords = new[] { "talkingonphone", "phone", "cellphone", "calling" }, Loop = true, Moment = "Après consigne : le témoin appelle l'accueil" },

            new SlotSpec { Slot = ClipSlot.Trainer_Idle, Keywords = new[] { "idle", "standingidle" }, Exclude = new[] { "kneel", "sleep", "sit", "lying", "talk" }, Loop = true, Moment = "Formateur au repos (S02, S04)" },
            new SlotSpec { Slot = ClipSlot.Trainer_Talking, Keywords = new[] { "talking", "talk" }, Exclude = new[] { "phone" }, Loop = true, Moment = "S02 consignes ; S03 P4 arrivée des secours ; S04 débriefing" },
            new SlotSpec { Slot = ClipSlot.Trainer_Clapping, Keywords = new[] { "clapping", "clap" }, Moment = "S04 : scénario réussi" },

            new SlotSpec { Slot = ClipSlot.Mannequin_Neutral, Keywords = new[] { "idle", "standingidle" }, Exclude = new[] { "kneel", "sleep", "sit", "lying", "talk" }, Loop = true, Moment = "S02 : mannequin neutre" },
            new SlotSpec { Slot = ClipSlot.Mannequin_ChokingIdle, Keywords = new[] { "choking", "holdingthroat", "throat", "chestpain", "coughing", "cough" }, Loop = true, Moment = "S02 : mannequin en état de suffocation" },
            new SlotSpec { Slot = ClipSlot.Mannequin_BackBlowReact, Keywords = new[] { "hitreact", "hitreaction", "hit" }, Moment = "S02 : réaction à la claque" },
            new SlotSpec { Slot = ClipSlot.Mannequin_HeimlichReact, Keywords = new[] { "pushed", "pushing" }, Moment = "S02 : réaction à la compression" },
            new SlotSpec { Slot = ClipSlot.Mannequin_Relief, Keywords = new[] { "relieved", "relief", "standingtokneeling", "fallingtoknees", "kneel" }, Moment = "S02 : expulsion réussie" }
        };

        public static SlotSpec Get(ClipSlot slot) => All.First(s => s.Slot == slot);

        public static IEnumerable<string> AllKeywords => All.SelectMany(s => s.Keywords).Distinct();

        /// <summary>Clip de remplacement quand une animation n'a pas été téléchargée (l'emplacement de secours est résolu avant).</summary>
        private static readonly Dictionary<ClipSlot, ClipSlot> Fallbacks = new Dictionary<ClipSlot, ClipSlot>
        {
            { ClipSlot.Victim_HoldingThroat, ClipSlot.Victim_Coughing },
            { ClipSlot.Victim_Pushed, ClipSlot.Victim_HitReact },
            { ClipSlot.Mannequin_ChokingIdle, ClipSlot.Victim_Coughing },
            { ClipSlot.Mannequin_HeimlichReact, ClipSlot.Mannequin_BackBlowReact },
            { ClipSlot.Mannequin_Relief, ClipSlot.Victim_Kneeling },
            { ClipSlot.Witness_LookingAround, ClipSlot.Witness_Idle },
            { ClipSlot.Witness_CallingEmergency, ClipSlot.Witness_Talking },
            { ClipSlot.Trainer_Clapping, ClipSlot.Trainer_Talking }
        };

        public static string Normalize(string path) => Regex.Replace(Path.GetFileNameWithoutExtension(path).ToLowerInvariant(), "[^a-z]", "");

        /// <summary>Résout chaque emplacement : nom identique au mot-clé d'abord, puis le plus court nom le contenant.</summary>
        public static Dictionary<ClipSlot, string> Resolve(IReadOnlyCollection<string> animationPaths, SetupReport report)
        {
            var result = new Dictionary<ClipSlot, string>();
            var deferred = new List<SlotSpec>();
            foreach (var spec in All)
            {
                string found = null;
                foreach (var keyword in spec.Keywords)
                {
                    var candidates = animationPaths
                        .Where(p => !spec.Exclude.Any(x => Normalize(p).Contains(x)))
                        .Where(p => Normalize(p).Contains(keyword))
                        .OrderBy(p => Normalize(p) == keyword ? 0 : 1)
                        .ThenBy(p => Normalize(p).Length)
                        .ToList();
                    if (candidates.Count == 0) continue;
                    found = candidates[0];
                    break;
                }

                if (found != null)
                {
                    result[spec.Slot] = found;
                    report.Info($"{spec.Slot} ← {Path.GetFileName(found)}");
                }
                else if (Fallbacks.ContainsKey(spec.Slot))
                {
                    deferred.Add(spec);
                }
                else if (spec.Required)
                {
                    report.Error($"{spec.Slot} : aucun clip ({string.Join(", ", spec.Keywords)}). Téléchargez-le sur Mixamo (FBX, Without Skin) dans le dossier FBX puis relancez.");
                }
                else
                {
                    report.Warn($"{spec.Slot} : clip optionnel absent (nécessaire seulement pour la variante « inconsciente »).");
                }
            }

            // Animations non téléchargées : on réutilise un clip proche plutôt que de laisser l'état vide.
            foreach (var spec in deferred)
            {
                var backup = Fallbacks[spec.Slot];
                if (result.TryGetValue(backup, out var reused))
                {
                    result[spec.Slot] = reused;
                    report.Warn($"{spec.Slot} : aucun clip ({string.Join(", ", spec.Keywords)}), {Path.GetFileName(reused)} est réutilisé.");
                }
                else if (spec.Required)
                    report.Error($"{spec.Slot} : aucun clip ({string.Join(", ", spec.Keywords)}). Téléchargez-le sur Mixamo (FBX, Without Skin) puis relancez.");
            }
            return result;
        }
    }
}
