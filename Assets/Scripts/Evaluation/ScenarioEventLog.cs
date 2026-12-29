using System;
using System.Collections.Generic;

namespace SafeGestures.Evaluation
{
    public enum ScenarioEventType
    {
        ScenarioStarted,
        /// <summary>Analyse de l'obstruction (texte = "partial" ou "total", valid = analyse juste).</summary>
        ObstructionAssessed,
        /// <summary>L'apprenant encourage la victime à tousser (obstruction partielle).</summary>
        CoughEncouraged,
        /// <summary>L'obstruction devient totale (début du chrono de reconnaissance).</summary>
        TotalObstructionOnset,
        LockedBehind,
        ShoulderTapped,
        BackBlow,
        AbdominalThrust,
        ObstructionRelieved,
        EmergencyNumberDialed,
        MessageItemGiven,
        AlertCompleted,
        BreathingChecked,
        TalkedToVictim,
        WitnessInstructed,
        RecoveryPosition,
        RescueArrived,
        HungUp,
        ScenarioEnded,
        Error,
        /// <summary>Tâche complémentaire du guide (DAE, heure, accueil des secours, hygiène) ; texte = libellé. Non notée.</summary>
        ExtraTaskDone
    }

    /// <summary>Événement horodaté du journal de scénario (source unique de l'évaluation et du débriefing).</summary>
    [Serializable]
    public sealed class ScenarioEvent
    {
        public ScenarioEventType type;
        public float time;
        public bool valid = true;
        public bool placementOk = true;
        public bool forceOk = true;
        public bool releaseOk = true;
        public bool rhythmOk = true;
        public bool viaVoice;
        /// <summary>Durée d'appui (gestes) ou valeur numérique associée.</summary>
        public float value;
        public float placement;
        /// <summary>Code d'erreur, numéro composé, identifiant d'élément de message…</summary>
        public string text;
        public int phaseIndex;

        public ScenarioEvent(ScenarioEventType type, float time)
        {
            this.type = type;
            this.time = time;
        }
    }

    /// <summary>Journal des événements d'une session de scénario.</summary>
    [Serializable]
    public sealed class ScenarioEventLog
    {
        public List<ScenarioEvent> events = new List<ScenarioEvent>();

        public IReadOnlyList<ScenarioEvent> Events => events;

        public ScenarioEvent Add(ScenarioEventType type, float time, int phaseIndex)
        {
            var e = new ScenarioEvent(type, time) { phaseIndex = phaseIndex };
            events.Add(e);
            return e;
        }

        public ScenarioEvent AddError(string code, float time, int phaseIndex)
        {
            var e = Add(ScenarioEventType.Error, time, phaseIndex);
            e.valid = false;
            e.text = code;
            return e;
        }

        /// <summary>Instant de la première occurrence (éventuellement filtrée), ou -1.</summary>
        public float FirstTime(ScenarioEventType type, Func<ScenarioEvent, bool> filter = null)
        {
            foreach (var e in events)
                if (e.type == type && (filter == null || filter(e))) return e.time;
            return -1f;
        }

        public int Count(ScenarioEventType type, Func<ScenarioEvent, bool> filter = null)
        {
            int n = 0;
            foreach (var e in events)
                if (e.type == type && (filter == null || filter(e))) n++;
            return n;
        }

        public bool Any(ScenarioEventType type, Func<ScenarioEvent, bool> filter = null) => Count(type, filter) > 0;

        public int CountErrors(string code) => Count(ScenarioEventType.Error, e => e.text == code);

        /// <summary>Première occurrence (éventuellement filtrée), ou null.</summary>
        public ScenarioEvent First(ScenarioEventType type, Func<ScenarioEvent, bool> filter = null)
        {
            foreach (var e in events)
                if (e.type == type && (filter == null || filter(e))) return e;
            return null;
        }
    }
}
