using System;
using System.Collections.Generic;
using SafeGestures.Evaluation;

namespace SafeGestures.Core
{
    /// <summary>Résultat du post-test (QCM sans retour immédiat).</summary>
    [Serializable]
    public sealed class PostTestResult
    {
        public string testId;
        public int correct;
        public int total;
        public float ratio;
        public bool passed;
        public List<int> answers = new List<int>();
    }

    /// <summary>
    /// État de la session apprenant : identité (ligne de commande / LMS / saisie), résultats officiels et de rejeu,
    /// post-test et demande de rejeu d'une sous-phase.
    /// </summary>
    public sealed class SessionManager
    {
        private int replayPhase = -1;

        public string LearnerId { get; private set; }
        public string LearnerName { get; private set; }
        public string SessionToken { get; }

        /// <summary>Dernier résultat (y compris rejeu) : affiché au débriefing.</summary>
        public SharedEvaluationModel LastEvaluation { get; private set; }
        public ScenarioEventLog LastLog { get; private set; }
        /// <summary>Premier passage complet (hors rejeu) : seul résultat transmis au LMS.</summary>
        public SharedEvaluationModel OfficialEvaluation { get; private set; }
        public PostTestResult PostTest { get; private set; }

        public SessionManager(string learnerId, string learnerName, string sessionToken)
        {
            LearnerId = string.IsNullOrWhiteSpace(learnerId) ? "anonyme" : learnerId.Trim();
            LearnerName = string.IsNullOrWhiteSpace(learnerName) ? LearnerId : learnerName.Trim();
            SessionToken = string.IsNullOrWhiteSpace(sessionToken) ? Guid.NewGuid().ToString() : sessionToken.Trim();
        }

        /// <summary>Lit -learnerId, -learnerName et -sessionToken (lancement par le LMS ou un script).</summary>
        public static SessionManager FromCommandLine(string[] args)
        {
            string id = null, name = null, token = null;
            if (args != null)
            {
                for (int i = 0; i < args.Length - 1; i++)
                {
                    switch (args[i])
                    {
                        case "-learnerId": id = args[i + 1]; break;
                        case "-learnerName": name = args[i + 1]; break;
                        case "-sessionToken": token = args[i + 1]; break;
                    }
                }
            }
            return new SessionManager(id, name, token);
        }

        public void SetLearner(string learnerId, string learnerName)
        {
            if (!string.IsNullOrWhiteSpace(learnerId)) LearnerId = learnerId.Trim();
            LearnerName = string.IsNullOrWhiteSpace(learnerName) ? LearnerId : learnerName.Trim();
        }

        public void StoreScenarioResult(SharedEvaluationModel model, ScenarioEventLog log)
        {
            LastEvaluation = model;
            LastLog = log;
            if (model != null && !model.isReplay && OfficialEvaluation == null) OfficialEvaluation = model;
        }

        public void StorePostTest(PostTestResult result) => PostTest = result;

        public void RequestReplay(int phaseIndex) => replayPhase = Math.Max(0, phaseIndex);

        /// <summary>Renvoie la phase à rejouer (et efface la demande), ou -1 pour un passage normal.</summary>
        public int ConsumeReplayRequest()
        {
            int p = replayPhase;
            replayPhase = -1;
            return p;
        }

        public bool IsCertified =>
            OfficialEvaluation != null && OfficialEvaluation.passed && PostTest != null && PostTest.passed;
    }
}
