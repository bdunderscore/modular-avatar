using System;
using System.Collections.Generic;
using System.Linq;
using nadena.dev.modular_avatar.test.Tests;
using nadena.dev.modular_avatar.core.editor.rc;
using nadena.dev.modular_avatar.core.editor.rc.Actions;
using nadena.dev.modular_avatar.core.editor.rc.Conditions;
using nadena.dev.modular_avatar.core.editor.rc.Graph;
using nadena.dev.modular_avatar.core.editor.rc.Transformations;
using nadena.dev.ndmf.animator;
using NUnit.Framework;
using UnityEditor.Animations;
using UnityEngine;

namespace nadena.dev.modular_avatar.test.ReactiveComponentIL
{
    public class EffectGroupEmitTests : TestBase
    {
        private UnityBlendTreeBackend _backend;

        [SetUp]
        public override void Setup()
        {
            base.Setup();
            var context = CreateContext(CreateRoot("root"));
            var animatorContext = context.ActivateExtensionContextRecursive<AnimatorServicesContext>();
            _backend = new UnityBlendTreeBackend(
                context,
                VirtualAnimatorController.Create(animatorContext.ControllerContext.CloneContext));
        }

        private EffectGroup MakeGroup(params (IExpression condition, IAction effect)[] nodes)
        {
            var graph = new ReactionGraph();
            foreach (var (condition, effect) in nodes)
                graph.AddNode(new ReactionNode(condition, effect));

            var groups = AlignNodesTransform.CreateEffectGroups(_backend._effectProcessors, graph);
            var group = groups[new ParameterTarget("effect")];
            group.DefaultNode = 0;
            return group;
        }

        private VirtualLayer Emit(EffectGroup group)
        {
            var layerCount = _backend.VirtualController.Layers.Count();
            group.Emit(_backend);
            Assert.AreEqual(layerCount + 1, _backend.VirtualController.Layers.Count());
            return _backend.VirtualController.Layers.Last();
        }

        private static VirtualState State(VirtualLayer layer, string name) =>
            layer.StateMachine.AllStates().Single(state => state.Name == name);

        private static bool Matches(IEnumerable<AnimatorCondition> conditions, IReadOnlyDictionary<string, float> values)
        {
            foreach (var condition in conditions)
            {
                var value = values.TryGetValue(condition.parameter, out var found) ? found : 0;
                var matches = condition.mode switch
                {
                    AnimatorConditionMode.Greater => value > condition.threshold,
                    AnimatorConditionMode.Less => value < condition.threshold,
                    _ => throw new AssertionException($"Unexpected condition mode {condition.mode}")
                };
                if (!matches) return false;
            }

            return true;
        }

        private static VirtualState EntryWinner(VirtualLayer layer, IReadOnlyDictionary<string, float> values)
        {
            var machine = layer.StateMachine;
            return machine.EntryTransitions.FirstOrDefault(transition => Matches(transition.Conditions, values))
                ?.DestinationState ?? machine.DefaultState;
        }

        private static void AssertStateLayout(IEnumerable<Vector3> positions)
        {
            var statePositions = positions.ToList();
            for (var first = 0; first < statePositions.Count; first++)
            for (var second = first + 1; second < statePositions.Count; second++)
            {
                var a = statePositions[first];
                var b = statePositions[second];
                Assert.That(Mathf.Abs(a.x - b.x) >= 200f || Mathf.Abs(a.y - b.y) >= 50f, Is.True,
                    $"Animator nodes at {a} and {b} need room for their labels");
            }
        }

        [Test]
        public void Emit_RoutesLastActiveBranchAndDistinctEqualActions()
        {
            var group = MakeGroup(
                (new ParameterExpression("P", 0.5f), new DriveParameter("effect", 10)),
                (new ParameterExpression("Q", 0.5f), new DriveParameter("effect", 20)),
                (new ParameterExpression("R", 0.5f), new DriveParameter("effect", 10))
            );
            _backend.Parameters = new ReactionParameters();
            foreach (var parameter in new[] { "P", "Q", "R" })
                _backend.Parameters.EnsureParameter(parameter, 1);
            AssignInitialGroupStatesTransform.Apply(_backend, new List<EffectGroup> { group });

            var layer = Emit(group);
            var machine = layer.StateMachine;

            Assert.That(layer.Name, Is.EqualTo(UnityBlendTreeBackend.EffectLayerPrefix + "effect"));
            AssertStateLayout(machine.States.Select(state => state.Position)
                .Concat(new[] { machine.EntryPosition, machine.ExitPosition, machine.AnyStatePosition }));
            Assert.That(machine.AllStates().Count(), Is.EqualTo(4));
            Assert.That(machine.DefaultState, Is.SameAs(State(layer, "Branch 2")));
            Assert.That(State(layer, "Branch 0").Motion, Is.Not.SameAs(State(layer, "Branch 2").Motion));
            Assert.That(machine.AnyStateTransitions, Is.Empty);
            Assert.That(machine.EntryTransitions.Select(transition => transition.DestinationState.Name),
                Is.EqualTo(new[] { "Branch 2", "Branch 1", "Branch 0", "No effect" }));

            for (var mask = 0; mask < 8; mask++)
            {
                var values = new Dictionary<string, float>
                {
                    ["P"] = (mask & 1) == 0 ? 0 : 1,
                    ["Q"] = (mask & 2) == 0 ? 0 : 1,
                    ["R"] = (mask & 4) == 0 ? 0 : 1,
                };
                var winner = (mask & 4) != 0 ? "Branch 2" :
                    (mask & 2) != 0 ? "Branch 1" :
                    (mask & 1) != 0 ? "Branch 0" : "No effect";
                Assert.That(EntryWinner(layer, values), Is.SameAs(State(layer, winner)), $"mask={mask}");

                foreach (var state in machine.AllStates())
                {
                    Assert.That(state.Transitions.All(transition =>
                        transition.IsExit && transition.Duration == 0 && transition.ExitTime == null));
                    Assert.That(state.Transitions.Any(transition => Matches(transition.Conditions, values)),
                        Is.EqualTo(state.Name != winner), $"{state.Name}, mask={mask}");
                }
            }
        }

        [Test]
        public void Emit_PreservesNestedExpressionBoundaries()
        {
            var expression = new AndNode(
                new OrNode(
                    new ParameterExpression("A", 0.5f),
                    new ParameterExpression("B", 0.5f, ParameterExpression.ConditionMode.LessThan)),
                new NotNode(new ParameterExpression("C", 0.5f)));
            var layer = Emit(MakeGroup((expression, new DriveParameter("effect", 1))));

            Assert.That(EntryWinner(layer, new Dictionary<string, float> { ["A"] = 0.5f, ["B"] = 0.5f, ["C"] = 0 }),
                Is.SameAs(State(layer, "No effect")));
            Assert.That(EntryWinner(layer, new Dictionary<string, float> { ["A"] = 0.5f.NextLargest(), ["B"] = 0.5f, ["C"] = 0 }),
                Is.SameAs(State(layer, "Branch 0")));
            Assert.That(EntryWinner(layer, new Dictionary<string, float> { ["A"] = 0.5f, ["B"] = 0.5f.NextSmallest(), ["C"] = 0 }),
                Is.SameAs(State(layer, "Branch 0")));
            Assert.That(EntryWinner(layer, new Dictionary<string, float> { ["A"] = 0.5f.NextSmallest(), ["B"] = 0.5f, ["C"] = 0 }),
                Is.SameAs(State(layer, "No effect")));
            Assert.That(EntryWinner(layer, new Dictionary<string, float> { ["A"] = 0.5f, ["B"] = 0.5f.NextLargest(), ["C"] = 0 }),
                Is.SameAs(State(layer, "No effect")));
            Assert.That(EntryWinner(layer, new Dictionary<string, float> { ["A"] = 1, ["B"] = 0, ["C"] = 0.5f.NextSmallest() }),
                Is.SameAs(State(layer, "Branch 0")));
            Assert.That(EntryWinner(layer, new Dictionary<string, float> { ["A"] = 1, ["B"] = 0, ["C"] = 0.5f }),
                Is.SameAs(State(layer, "Branch 0")));
            Assert.That(EntryWinner(layer, new Dictionary<string, float> { ["A"] = 1, ["B"] = 0, ["C"] = 0.5f.NextLargest() }),
                Is.SameAs(State(layer, "No effect")));
        }

        [TestCase(true, "Branch 0")]
        [TestCase(false, "No effect")]
        public void Emit_ConstantConditionRoutes(bool condition, string expectedState)
        {
            var group = MakeGroup((new Constant(condition), new DriveParameter("effect", 1)));
            if (!condition) group.DefaultNode = null;
            var layer = Emit(group);
            if (condition)
            {
                Assert.That(layer.StateMachine.DefaultState, Is.SameAs(State(layer, expectedState)));
                Assert.That(layer.StateMachine.EntryTransitions, Is.Empty);
            }
            else
            {
                Assert.That(EntryWinner(layer, new Dictionary<string, float>()), Is.SameAs(State(layer, expectedState)));
            }
        }

        [Test]
        public void Emit_InternalParameterConditionUsesStrictComplementaryRoutes()
        {
            var layer = Emit(MakeGroup(
                (new InternalParameterCondition("enabled"), new DriveParameter("effect", 1))));
            var branch = State(layer, "Branch 0");
            var entry = layer.StateMachine.EntryTransitions.Single(transition => transition.DestinationState == branch);

            Assert.That(entry.Conditions, Has.Count.EqualTo(1));
            Assert.That(entry.Conditions[0].parameter, Is.EqualTo("enabled"));
            Assert.That(entry.Conditions[0].mode, Is.EqualTo(AnimatorConditionMode.Greater));
            Assert.That(entry.Conditions[0].threshold, Is.EqualTo(0.5f));
            Assert.That(EntryWinner(layer, new Dictionary<string, float> { ["enabled"] = 0.5f }),
                Is.SameAs(State(layer, "No effect")));
            Assert.That(EntryWinner(layer, new Dictionary<string, float> { ["enabled"] = 0.5f.NextLargest() }),
                Is.SameAs(branch));
            Assert.That(branch.Transitions.Single().Conditions.Single().mode, Is.EqualTo(AnimatorConditionMode.Less));
            Assert.That(branch.Transitions.Single().Conditions.Single().threshold, Is.EqualTo(0.5f.NextLargest()));
        }

        [Test]
        public void Emit_DropsImpossibleStrictInterval()
        {
            var impossible = new AndNode(
                new ParameterExpression("A", 0.5f),
                new ParameterExpression("A", 0.5f.NextLargest(), ParameterExpression.ConditionMode.LessThan));
            var expression = new OrNode(impossible,
                new ParameterExpression("B", 0.5f, ParameterExpression.ConditionMode.LessThan));
            var layer = Emit(MakeGroup((expression, new DriveParameter("effect", 1))));

            var branchEntries = layer.StateMachine.EntryTransitions
                .Where(transition => transition.DestinationState == State(layer, "Branch 0"))
                .ToList();
            Assert.That(branchEntries, Has.Count.EqualTo(1));
            Assert.That(branchEntries[0].Conditions, Has.Count.EqualTo(1));
            Assert.That(branchEntries[0].Conditions[0].parameter, Is.EqualTo("B"));
            Assert.That(EntryWinner(layer, new Dictionary<string, float> { ["A"] = 1, ["B"] = 0.5f }),
                Is.SameAs(State(layer, "No effect")));
        }

        [Test]
        public void Emit_UsesUnconditionalFallbackAfterOverlappingRules()
        {
            var group = MakeGroup(
                (new ParameterExpression("P", 0), new DriveParameter("effect", 1)),
                (new ParameterExpression("P", 0.5f), new DriveParameter("effect", 2)),
                (new AndNode(new ParameterExpression("P", 0),
                     new ParameterExpression("P", 0.5f.NextLargest(), ParameterExpression.ConditionMode.LessThan)),
                 new DriveParameter("effect", 3)));
            group.DefaultNode = null;
            var layer = Emit(group);

            Assert.That(layer.StateMachine.EntryTransitions.Last().Conditions, Is.Empty);
            Assert.That(EntryWinner(layer, new Dictionary<string, float> { ["P"] = 0 }),
                Is.SameAs(State(layer, "No effect")));
            Assert.That(EntryWinner(layer, new Dictionary<string, float> { ["P"] = 0.5f }),
                Is.SameAs(State(layer, "Branch 2")));
            Assert.That(EntryWinner(layer, new Dictionary<string, float> { ["P"] = 0.5f.NextLargest() }),
                Is.SameAs(State(layer, "Branch 1")));
        }
    }
}
