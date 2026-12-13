using System;
using System.Linq;
using nadena.dev.modular_avatar.core.editor;
using nadena.dev.modular_avatar.core.editor.rc;
using nadena.dev.modular_avatar.core.editor.rc.Actions;
using nadena.dev.modular_avatar.core.editor.rc.Conditions;
using nadena.dev.modular_avatar.core.editor.rc.Graph;
using nadena.dev.modular_avatar.test.Tests;
using nadena.dev.ndmf.animator;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace nadena.dev.modular_avatar.test.ReactiveComponentIL
{
    public class PropertyActionTests : TestBase
    {
        private UnityBlendTreeBackend _blendTreeBackend;
        private GameObject _root;
    
        private sealed class UnknownAction : IAction
        {
            public object TargetKey => this;
            public bool ApproximatelyEqual(IAction other) => ReferenceEquals(this, other);
            public StaticApplyResult ApplyStatic(StaticApplyContext context) => StaticApplyResult.Retain;
        }
    
        private sealed class TrackedResource : IDisposable
        {
            public bool IsDisposed { get; private set; }
    
            public void Dispose()
            {
                IsDisposed = true;
            }
        }
    
    
        [SetUp]
        public override void Setup()
        {
            base.Setup();
    
            _root = CreateRoot("root");
            var buildContext = CreateContext(_root);
            var animatorServices = buildContext.ActivateExtensionContextRecursive<AnimatorServicesContext>();
            var controller = VirtualAnimatorController.Create(animatorServices.ControllerContext.CloneContext);
            _blendTreeBackend = new UnityBlendTreeBackend(buildContext, controller);
        }
    
        [Test]
        public void StaticApplyContext_CachesResourcesAndDisposesEachResource()
        {
            var context = new StaticApplyContext();
            var first = context.Get("first", _ => new TrackedResource());
            var same = context.Get<string, TrackedResource>(
                "first",
                _ => throw new AssertionException("The cached resource must be reused"));
            var second = context.Get("second", _ => new TrackedResource());
    
            Assert.AreSame(first, same);
            Assert.IsFalse(first.IsDisposed);
            Assert.IsFalse(second.IsDisposed);
    
            context.Dispose();
    
            Assert.IsTrue(first.IsDisposed);
            Assert.IsTrue(second.IsDisposed);
            Assert.DoesNotThrow(context.Dispose);
            Assert.Throws<ObjectDisposedException>(() =>
                context.Get("third", _ => new TrackedResource()));
        }
    
        [Test]
        public void UnknownAction_Build_LogsWarningWithoutThrowing()
        {
            var action = new UnknownAction();
            LogAssert.Expect(LogType.Warning, $"Unsupported action type: {action.GetType().FullName}");
    
            Assert.DoesNotThrow(() => _blendTreeBackend.ApplyBaseState(action, true));
        }
    
        [Test]
        public void UnknownAction_ApplyBaseState_LogsWarningWithoutThrowing()
        {
            var action = new UnknownAction();
            LogAssert.Expect(LogType.Warning, $"Unsupported action type: {action.GetType().FullName}");
    
            Assert.DoesNotThrow(() => _blendTreeBackend.ApplyBaseState(action, actionStartsActive: false));
        }
    
        [Test]
        public void NullObjectReference_ToMotion_EmitsPPtrCurveWithNullKey()
        {
            var meshFilter = CreateChild(_root, "mesh-filter").AddComponent<MeshFilter>();
            var action = new ObjectPropAction(new PropertyTarget(meshFilter, "m_Mesh"));
            var motion = EmitSimplePropertyAction(action);
            Assert.IsNotNull(motion);
            var binding = ObjectBindingFor(meshFilter);
    
            var keys = motion.GetObjectCurve(binding);
            Assert.IsNotNull(keys, "A null object reference must still produce an object-reference curve.");
            Assert.AreEqual(1, keys.Length);
            Assert.AreEqual(0f, keys[0].time);
            Assert.IsNull(keys[0].value);
        }
    
        [Test]
        public void NullObjectReference_SetBaseState_EmitsPPtrCurveWithNullKey()
        {
            var meshFilter = CreateChild(_root, "mesh-filter").AddComponent<MeshFilter>();
            var action = new ObjectPropAction(new PropertyTarget(meshFilter, "m_Mesh"));
            var binding = ObjectBindingFor(meshFilter);
    
            _blendTreeBackend.ApplyBaseState(action, actionStartsActive: false);
    
            var keys = _blendTreeBackend.BaseLayerClip.GetObjectCurve(binding);
            Assert.IsNotNull(keys, "The base layer must preserve a null object-reference default as a curve.");
            Assert.AreEqual(1, keys.Length);
            Assert.AreEqual(0f, keys[0].time);
            Assert.IsNull(keys[0].value);
        }
    
        private VirtualClip EmitSimplePropertyAction(IAction action)
        {
            var processor = new SimplePropProcessor();
            var node = new ReactionNode(new Constant(true), action);
            var group = processor.Accept(action.TargetKey, new[] { node });
            Assert.IsNotNull(group);
            group!.DefaultNode = 0;
            group.Emit(_blendTreeBackend);
            return _blendTreeBackend.VirtualController.Layers.Last()
                .StateMachine.AllStates().Single(state => state.Name == "Branch 0").Motion as VirtualClip;
        }
    
        private EditorCurveBinding ObjectBindingFor(MeshFilter meshFilter)
        {
            return EditorCurveBinding.PPtrCurve(
                _blendTreeBackend.ObjectPathRemapper.GetVirtualPathForObject(meshFilter.gameObject),
                typeof(MeshFilter),
                "m_Mesh"
            );
        }
    }
}
