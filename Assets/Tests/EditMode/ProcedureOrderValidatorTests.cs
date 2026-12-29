using NUnit.Framework;
using SafeGestures.Evaluation;

namespace SafeGestures.Tests
{
    public sealed class ProcedureOrderValidatorTests
    {
        private static StepOccurrence At(StepId step, float time) => new StepOccurrence(step, time);

        [Test]
        public void ExpectedOrder_IsPerfect()
        {
            var r = ProcedureOrderValidator.Validate(ProcedureOrderValidator.ChokingSequenceTotalOnly, new[]
            {
                At(StepId.Reconnaitre, 2), At(StepId.Claques, 5), At(StepId.Heimlich, 12), At(StepId.Alerter, 25), At(StepId.Surveiller, 40)
            });
            Assert.AreEqual(1f, r.Ratio, 0.0001f);
            Assert.IsTrue(r.IsPerfect);
        }

        [Test]
        public void HeimlichBeforeBackBlows_IsFlaggedOutOfOrder()
        {
            var r = ProcedureOrderValidator.Validate(ProcedureOrderValidator.ChokingSequenceTotalOnly, new[]
            {
                At(StepId.Reconnaitre, 2), At(StepId.Heimlich, 4), At(StepId.Claques, 8), At(StepId.Alerter, 25), At(StepId.Surveiller, 40)
            });
            Assert.AreEqual(0.8f, r.Ratio, 0.0001f);
            Assert.AreEqual(1, r.OutOfOrder.Count);
            Assert.IsEmpty(r.Missing);
        }

        [Test]
        public void MissingStep_ReducesRatioAndIsReported()
        {
            var r = ProcedureOrderValidator.Validate(ProcedureOrderValidator.ChokingSequenceTotalOnly, new[]
            {
                At(StepId.Reconnaitre, 2), At(StepId.Claques, 5), At(StepId.Heimlich, 12), At(StepId.Alerter, 25)
            });
            Assert.AreEqual(0.8f, r.Ratio, 0.0001f);
            CollectionAssert.AreEqual(new[] { StepId.Surveiller }, r.Missing);
        }

        [Test]
        public void OnlyFirstOccurrenceOfEachStepCounts()
        {
            var r = ProcedureOrderValidator.Validate(ProcedureOrderValidator.ChokingSequenceTotalOnly, new[]
            {
                At(StepId.Reconnaitre, 2), At(StepId.Claques, 5), At(StepId.Heimlich, 12), At(StepId.Claques, 20),
                At(StepId.Alerter, 25), At(StepId.Surveiller, 40)
            });
            Assert.IsTrue(r.IsPerfect);
        }

        [Test]
        public void AlertBeforeDesobstruction_CostsTwoSteps()
        {
            var r = ProcedureOrderValidator.Validate(ProcedureOrderValidator.ChokingSequenceTotalOnly, new[]
            {
                At(StepId.Alerter, 1), At(StepId.Reconnaitre, 2), At(StepId.Claques, 5), At(StepId.Heimlich, 12), At(StepId.Surveiller, 40)
            });
            Assert.AreEqual(0.8f, r.Ratio, 0.0001f);
            CollectionAssert.Contains(r.OutOfOrder, StepId.Alerter);
        }

        [Test]
        public void FullSequence_StartsWithPartialAssessment()
        {
            var r = ProcedureOrderValidator.Validate(ProcedureOrderValidator.ChokingSequence, new[]
            {
                At(StepId.Evaluer, 4), At(StepId.Reconnaitre, 21), At(StepId.Claques, 23), At(StepId.Heimlich, 30), At(StepId.Alerter, 43), At(StepId.Surveiller, 60)
            });
            Assert.IsTrue(r.IsPerfect);
            CollectionAssert.AreEqual(ProcedureOrderValidator.ChokingSequence, ProcedureOrderValidator.SequenceFor(true));
        }

        [Test]
        public void NoOccurrence_GivesZero()
        {
            var r = ProcedureOrderValidator.Validate(ProcedureOrderValidator.ChokingSequenceTotalOnly, new StepOccurrence[0]);
            Assert.AreEqual(0f, r.Ratio);
            Assert.AreEqual(5, r.Missing.Count);
        }
    }
}
