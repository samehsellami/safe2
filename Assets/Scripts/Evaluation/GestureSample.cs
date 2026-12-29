namespace SafeGestures.Evaluation
{
    /// <summary>Zones interactives portées par les prefabs (colliders dos/abdomen, épaule, tête, témoin, téléphone).</summary>
    public enum ZoneType
    {
        None = 0,
        Shoulder = 1,
        Back = 2,
        Abdomen = 3,
        Head = 4,
        Witness = 5,
        Phone = 6
    }

    /// <summary>Un geste élémentaire mesuré par le GestureRouter : zone visée à l'appui, durée d'appui, précision du placement.</summary>
    public readonly struct GestureSample
    {
        public readonly ZoneType Zone;
        /// <summary>Durée de l'appui en secondes : simule la force (claque) ou la profondeur (compression).</summary>
        public readonly float HoldDuration;
        /// <summary>0 = bord de la zone, 1 = centre idéal de la zone.</summary>
        public readonly float Placement01;
        /// <summary>Instant du relâchement, en secondes depuis le début du scénario.</summary>
        public readonly float Time;

        public GestureSample(ZoneType zone, float holdDuration, float placement01, float time)
        {
            Zone = zone;
            HoldDuration = holdDuration < 0f ? 0f : holdDuration;
            Placement01 = placement01 < 0f ? 0f : (placement01 > 1f ? 1f : placement01);
            Time = time;
        }

        /// <summary>Instant où l'appui a commencé.</summary>
        public float PressStartTime => Time - HoldDuration;
    }

    /// <summary>Verdict d'un validateur (BackBlowValidator / HeimlichValidator) sur un geste.</summary>
    public struct GestureVerdict
    {
        public bool Valid;
        public bool PlacementOk;
        public bool ForceOk;
        public bool RhythmOk;
        public bool ReleaseOk;
        public bool CountExceeded;
        public bool TooFast;
        public bool TooSlow;
        /// <summary>Force (ou profondeur) normalisée 0–1.</summary>
        public float Force01;
        /// <summary>Qualité du rythme 0–1 (1 = intervalle idéal).</summary>
        public float Rhythm01;
        /// <summary>Intervalle depuis le geste précédent de la série (0 pour le premier).</summary>
        public float Interval;
        /// <summary>Rang du geste dans la série courante (1..n).</summary>
        public int SeriesCount;
    }
}
