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
using UnityEngine;

namespace nadena.dev.modular_avatar.test.ReactiveComponentIL
{
    public class BackendOptimizationTransformTests : TestBase
    {
        private UnityBlendTreeBackend _backend;
    
        [SetUp]
        public override void Setup()
        {
            base.Setup();
            var context = CreateContext(CreateRoot("root"));
            var animatorServices = context.ActivateExtensionContextRecursive<AnimatorServicesContext>();
            var controller = VirtualAnimatorController.Create(animatorServices.ControllerContext.CloneContext);
            _backend = new UnityBlendTreeBackend(context, controller);
        }
    
        [Test]
        public void MergeEffectNodes_EquivalentConditions_EmitsAllMergedActions()
        {
            var condition = new InternalParameterCondition("enabled");
            var graph = new ReactionGraph();
            graph.AddNode(new ReactionNode(condition, new DriveParameter("first", 1f)));
            graph.AddNode(new ReactionNode(condition, new DriveParameter("second", 2f)));
    
            var effectGroups = AlignNodesTransform.CreateEffectGroups(_backend._effectProcessors, graph);
            var merged = MergeEffectNodesTransform.MergeNodes(_backend, effectGroups.Values.ToList());
    
            Assert.That(merged, Has.Count.EqualTo(1));
            Assert.That(merged[0].Nodes, Has.Count.EqualTo(1));
            Assert.That(merged[0].Nodes[0].Effects, Has.Count.EqualTo(2));
    
            merged[0].DefaultNode = 0;
            merged[0].Emit(_backend);
            var layer = _backend.VirtualController.Layers.Last();
            var clip = layer.StateMachine.AllStates().Single(state => state.Name == "Branch 0").Motion as VirtualClip;
            Assert.That(clip, Is.Not.Null);
            var firstCurve = clip.GetFloatCurve("", typeof(Animator), "first");
            var secondCurve = clip.GetFloatCurve("", typeof(Animator), "second");
            Assert.That(firstCurve, Is.Not.Null);
            Assert.That(secondCurve, Is.Not.Null);
            Assert.That(firstCurve.Evaluate(0), Is.EqualTo(1f));
            Assert.That(secondCurve.Evaluate(0), Is.EqualTo(2f));
        }
    
    
        [Test]
        public void MergeEffectNodes_DifferentConditions_RemainsSeparate()
        {
            var graph = new ReactionGraph();
            graph.AddNode(new ReactionNode(new InternalParameterCondition("first"), new DriveParameter("first", 1f)));
            graph.AddNode(new ReactionNode(new InternalParameterCondition("second"), new DriveParameter("second", 2f)));
    
            var effectGroups = AlignNodesTransform.CreateEffectGroups(_backend._effectProcessors, graph);
            var merged = MergeEffectNodesTransform.MergeNodes(_backend, effectGroups.Values.ToList());
    
            Assert.That(merged, Has.Count.EqualTo(2));
        }
    
        [Test]
        public void EffectGroupMerge_DifferentConditions_Throws()
        {
            var processor = new SimplePropProcessor();
            var first = new EffectGroup(processor, "target", new List<ReactionNode>
            {
                new(new InternalParameterCondition("first"))
            }, 1);
            var second = new EffectGroup(processor, "target", new List<ReactionNode>
            {
                new(new InternalParameterCondition("second"))
            }, 1);
    
            Assert.Throws<InvalidOperationException>(() =>
                EffectGroup.Merge(new List<EffectGroup> { first, second }));
        }
    
        [Test]
        public void MergeEffectNodes_InitiallyActive_AppliesEveryTargetBaseState()
        {
            var graph = new ReactionGraph();
            graph.AddNode(new ReactionNode(new Constant(true), new DriveParameter("first", 1f)));
            graph.AddNode(new ReactionNode(new Constant(true), new DriveParameter("second", 2f)));
            _backend.PreprocessGraph(graph);
    
            var effectGroups = AlignNodesTransform.CreateEffectGroups(_backend._effectProcessors, graph);
            var merged = MergeEffectNodesTransform.MergeNodes(_backend, effectGroups.Values.ToList());
            AssignInitialGroupStatesTransform.Apply(_backend, merged);
    
            Assert.That(merged[0].DefaultNode, Is.EqualTo(0));
            Assert.That(_backend.GetParameterInitialValue("first"), Is.EqualTo(1f));
            Assert.That(_backend.GetParameterInitialValue("second"), Is.EqualTo(2f));
        }
    
    }
}
