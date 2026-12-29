using System.Collections.Generic;
using System.Linq;

namespace SafeGestures.Evaluation
{
    /// <summary>Étapes de la procédure dont l'ordre est évalué.</summary>
    public enum StepId
    {
        Evaluer = 0,
        Reconnaitre = 1,
        Claques = 2,
        Heimlich = 3,
        Alerter = 4,
        Surveiller = 5
    }

    public readonly struct StepOccurrence
    {
        public readonly StepId Step;
        public readonly float Time;
        public StepOccurrence(StepId step, float time) { Step = step; Time = time; }
    }

    public sealed class OrderValidationResult
    {
        /// <summary>Longueur de la plus longue sous-suite respectant l'ordre / nombre d'étapes attendues (0–1).</summary>
        public float Ratio;
        public readonly List<StepId> ObservedOrder = new List<StepId>();
        public readonly List<StepId> Missing = new List<StepId>();
        public readonly List<StepId> OutOfOrder = new List<StepId>();
        public bool IsPerfect => Missing.Count == 0 && OutOfOrder.Count == 0;
    }

    /// <summary>
    /// Vérifie l'ordre des actions horodatées. On retient la première occurrence de chaque étape,
    /// on les trie par temps puis on calcule la plus longue sous-suite croissante (LIS) par rapport à l'ordre attendu.
    /// </summary>
    public static class ProcedureOrderValidator
    {
        /// <summary>Scénario complet : obstruction partielle évaluée, puis obstruction totale.</summary>
        public static readonly StepId[] ChokingSequence =
        {
            StepId.Evaluer, StepId.Reconnaitre, StepId.Claques, StepId.Heimlich, StepId.Alerter, StepId.Surveiller
        };

        /// <summary>Variante sans phase d'obstruction partielle.</summary>
        public static readonly StepId[] ChokingSequenceTotalOnly =
        {
            StepId.Reconnaitre, StepId.Claques, StepId.Heimlich, StepId.Alerter, StepId.Surveiller
        };

        public static StepId[] SequenceFor(bool withPartialPhase) => withPartialPhase ? ChokingSequence : ChokingSequenceTotalOnly;

        public static OrderValidationResult Validate(IReadOnlyList<StepId> expected, IEnumerable<StepOccurrence> occurrences)
        {
            var result = new OrderValidationResult();
            if (expected == null || expected.Count == 0)
            {
                result.Ratio = 0f;
                return result;
            }

            var expectedIndex = new Dictionary<StepId, int>();
            for (int i = 0; i < expected.Count; i++)
                if (!expectedIndex.ContainsKey(expected[i])) expectedIndex.Add(expected[i], i);

            // Première occurrence de chaque étape attendue.
            var first = new Dictionary<StepId, float>();
            if (occurrences != null)
            {
                foreach (var occ in occurrences)
                {
                    if (!expectedIndex.ContainsKey(occ.Step)) continue;
                    if (!first.TryGetValue(occ.Step, out float t) || occ.Time < t) first[occ.Step] = occ.Time;
                }
            }

            var observed = first.OrderBy(kv => kv.Value).ThenBy(kv => expectedIndex[kv.Key]).Select(kv => kv.Key).ToList();
            result.ObservedOrder.AddRange(observed);

            // LIS en O(n²) : n ≤ nombre d'étapes, négligeable.
            int n = observed.Count;
            var length = new int[n];
            var previous = new int[n];
            int bestEnd = -1, bestLength = 0;
            for (int i = 0; i < n; i++)
            {
                length[i] = 1;
                previous[i] = -1;
                for (int j = 0; j < i; j++)
                {
                    if (expectedIndex[observed[j]] < expectedIndex[observed[i]] && length[j] + 1 > length[i])
                    {
                        length[i] = length[j] + 1;
                        previous[i] = j;
                    }
                }
                if (length[i] > bestLength)
                {
                    bestLength = length[i];
                    bestEnd = i;
                }
            }

            var inSequence = new HashSet<StepId>();
            for (int k = bestEnd; k >= 0; k = previous[k]) inSequence.Add(observed[k]);

            foreach (var step in observed)
                if (!inSequence.Contains(step)) result.OutOfOrder.Add(step);
            foreach (var step in expected)
                if (!first.ContainsKey(step) && !result.Missing.Contains(step)) result.Missing.Add(step);

            result.Ratio = (float)bestLength / expected.Count;
            return result;
        }
    }
}
