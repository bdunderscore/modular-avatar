using System.Collections;
using nadena.dev.modular_avatar.core.editor.rc.Conditions;
using nadena.dev.modular_avatar.core.editor.rc.Graph;
using nadena.dev.modular_avatar.test.SharedInterfaces;
using nadena.dev.modular_avatar.test.SharedInterfacesImpl;
using NUnit.Framework;
using UnityEngine;

namespace nadena.dev.modular_avatar.test.ReactiveComponentIL
{
    public class EffectLayerRuntimeTests : ReactiveComponentILTestBase
    {
        [RCILTest]
        public IEnumerator SelectionChangesWithinOneAnimatorEvaluationWithWriteDefaultsOff()
        {
            return SelectionChangesWithinOneAnimatorEvaluation(false);
        }

        [RCILTest]
        public IEnumerator SelectionChangesWithinOneAnimatorEvaluationWithWriteDefaultsOn()
        {
            return SelectionChangesWithinOneAnimatorEvaluation(true);
        }

        private IEnumerator SelectionChangesWithinOneAnimatorEvaluation(bool writeDefaults)
        {
            var firstTarget = CreateAnimatedTarget("first", 3);
            var secondTarget = CreateAnimatedTarget("second", 2);

            var graph = new ReactionGraph();
            graph.Parameters.EnsureParameter("P", 0);
            graph.Parameters.EnsureParameter("Q", 1);
            graph.Parameters.EnsureParameter("R", 0);

            graph.AddNode(new ReactionNode(Condition("P"), SetPositionX(firstTarget, 10)));
            graph.AddNode(new ReactionNode(Condition("Q"), SetPositionX(firstTarget, 20)));
            graph.AddNode(new ReactionNode(Condition("R"), SetPositionX(firstTarget, 10)));
            graph.AddNode(new ReactionNode(Condition("R"), SetPositionX(secondTarget, 7)));

            CompileGraph(graph, writeDefaults);
            Assert.IsNotNull(animator.runtimeAnimatorController);

            var firstLayer = GetEffectLayerIndex(firstTarget);

            yield return null;
            AssertPositions(firstTarget, 20, secondTarget, 2);
            AssertState(firstLayer, "Branch 1");

            animator.SetFloat("R", 1);
            yield return null;
            AssertPositions(firstTarget, 10, secondTarget, 7);
            AssertState(firstLayer, "Branch 2");

            yield return null;
            AssertState(firstLayer, "Branch 2");
            yield return null;
            AssertState(firstLayer, "Branch 2");

            animator.SetFloat("R", 0.5f);
            yield return null;
            AssertPositions(firstTarget, 20, secondTarget, 2);
            AssertState(firstLayer, "Branch 1");

            animator.SetFloat("Q", 0);
            yield return null;
            AssertPositions(firstTarget, 3, secondTarget, 2);
            AssertState(firstLayer, "No effect");

            animator.SetFloat("P", 1);
            yield return null;
            AssertPositions(firstTarget, 10, secondTarget, 2);
            AssertState(firstLayer, "Branch 0");

            animator.SetFloat("P", 0);
            animator.SetFloat("R", 1);
            yield return null;
            AssertPositions(firstTarget, 10, secondTarget, 7);
            AssertState(firstLayer, "Branch 2");
        }

        private static ParameterExpression Condition(string parameter)
        {
            return new ParameterExpression(parameter, 0.5f, ParameterExpression.ConditionMode.GreaterThan);
        }

        private static void AssertPositions(GameObject first, float firstExpected, GameObject second, float secondExpected)
        {
            Assert.That(first.transform.localPosition.x, Is.EqualTo(firstExpected));
            Assert.That(second.transform.localPosition.x, Is.EqualTo(secondExpected));
        }
    }
}
