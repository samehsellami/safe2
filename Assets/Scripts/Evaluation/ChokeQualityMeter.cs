using System.Collections.Generic;
using UnityEngine;

namespace SafeGestures.Evaluation
{
    public enum GestureKind { BackBlow, AbdominalThrust }

    /// <summary>Retour principal à donner à l'apprenant après un geste, par ordre de priorité.</summary>
    public enum QualityFeedback { None, Good, BadPlacement, TooWeak, NoRelease, TooFast, TooSlow, CountExceeded }

    /// <summary>
    /// Barre de qualité de la désobstruction : combine placement, force et rythme sur une fenêtre glissante
    /// des derniers gestes et expose un score 0–1 ainsi que la fréquence des compressions.
    /// </summary>
    public sealed class ChokeQualityMeter
    {
        private readonly struct Entry
        {
            public readonly GestureKind Kind;
            public readonly float Time;
            public readonly float Placement;
            public readonly float Force;
            public readonly float Rhythm;

            public Entry(GestureKind kind, float time, float placement, float force, float rhythm)
            {
                Kind = kind; Time = time; Placement = placement; Force = force; Rhythm = rhythm;
            }
        }

        private readonly int window;
        private readonly float weightForce;
        private readonly float weightPlacement;
        private readonly float weightRhythm;
        private readonly List<Entry> entries = new List<Entry>();

        public QualityFeedback LastFeedback { get; private set; } = QualityFeedback.None;
        public int SampleCount => entries.Count;

        public ChokeQualityMeter(int window = 5, float weightForce = 0.35f, float weightPlacement = 0.35f, float weightRhythm = 0.30f)
        {
            this.window = Mathf.Max(1, window);
            float sum = Mathf.Max(0.0001f, weightForce + weightPlacement + weightRhythm);
            this.weightForce = weightForce / sum;
            this.weightPlacement = weightPlacement / sum;
            this.weightRhythm = weightRhythm / sum;
        }

        /// <summary>Ajoute un geste. Les scores partiels sont dans [0,1].</summary>
        public void Add(GestureKind kind, float time, float placementScore, float forceScore, float rhythmScore, QualityFeedback feedback)
        {
            entries.Add(new Entry(kind, time, Mathf.Clamp01(placementScore), Mathf.Clamp01(forceScore), Mathf.Clamp01(rhythmScore)));
            if (entries.Count > window) entries.RemoveAt(0);
            LastFeedback = feedback;
        }

        /// <summary>Ajoute un geste à partir du verdict d'un validateur.</summary>
        /// <param name="minHold">Durée minimale jugée suffisante : la force est notée 1 au-delà.</param>
        public void Add(GestureKind kind, in GestureSample sample, in GestureVerdict verdict, float minHold)
        {
            float placement = verdict.PlacementOk ? sample.Placement01 : 0f;
            float force = verdict.ForceOk ? 1f : Mathf.Clamp01(sample.HoldDuration / Mathf.Max(0.01f, minHold));
            float rhythm = kind == GestureKind.BackBlow ? 1f : (verdict.ReleaseOk ? verdict.Rhythm01 : verdict.Rhythm01 * 0.5f);
            Add(kind, sample.Time, placement, force, rhythm, Classify(verdict));
        }

        public float PlacementScore => Average(e => e.Placement);
        public float ForceScore => Average(e => e.Force);
        public float RhythmScore => Average(e => e.Rhythm);

        /// <summary>Score global 0–1 affiché par la barre de qualité.</summary>
        public float Quality => entries.Count == 0
            ? 0f
            : weightForce * ForceScore + weightPlacement * PlacementScore + weightRhythm * RhythmScore;

        /// <summary>Fréquence des compressions abdominales (par minute) dans la fenêtre ; 0 si moins de 2 compressions.</summary>
        public float ThrustFrequencyPerMinute
        {
            get
            {
                float first = -1f, last = -1f;
                int count = 0;
                foreach (var e in entries)
                {
                    if (e.Kind != GestureKind.AbdominalThrust) continue;
                    if (count == 0) first = e.Time;
                    last = e.Time;
                    count++;
                }
                if (count < 2 || last <= first) return 0f;
                return (count - 1) / (last - first) * 60f;
            }
        }

        /// <summary>Retour prioritaire : nombre &gt; placement &gt; force &gt; relâchement &gt; rythme.</summary>
        public static QualityFeedback Classify(in GestureVerdict verdict)
        {
            if (verdict.CountExceeded) return QualityFeedback.CountExceeded;
            if (!verdict.PlacementOk) return QualityFeedback.BadPlacement;
            if (!verdict.ForceOk) return QualityFeedback.TooWeak;
            if (!verdict.ReleaseOk) return QualityFeedback.NoRelease;
            if (verdict.TooFast) return QualityFeedback.TooFast;
            if (verdict.TooSlow) return QualityFeedback.TooSlow;
            return QualityFeedback.Good;
        }

        private float Average(System.Func<Entry, float> selector)
        {
            if (entries.Count == 0) return 0f;
            float sum = 0f;
            foreach (var e in entries) sum += selector(e);
            return sum / entries.Count;
        }
    }
}
