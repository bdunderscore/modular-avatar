using System;
using System.Linq;
using nadena.dev.modular_avatar.core.editor.rc;
using nadena.dev.modular_avatar.core.editor.rc.Actions;
using nadena.dev.modular_avatar.core.editor.rc.Graph;
using nadena.dev.modular_avatar.core.editor.rc.Transformations;
using nadena.dev.ndmf;
using nadena.dev.ndmf.animator;
using nadena.dev.ndmf.platform;
using nadena.dev.modular_avatar.test.SharedInterfaces;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace nadena.dev.modular_avatar.test.SharedInterfacesImpl
{
    public class ReactiveComponentILTestBase : ReactiveComponentILTestSharedBase
    {
        protected GameObject avatar;
        protected Animator animator;
        protected BuildContext buildContext;
        protected AnimatorServicesContext asc;
        protected CloneContext cc;
        protected VirtualAnimatorController vac;

        private VirtualClip _lowerPriorityClip;
        private VirtualState _lowerPriorityState;

        public override void SetUp()
        {
            avatar = CreateRoot("test");
            animator = avatar.AddComponent<Animator>();

            buildContext = new BuildContext(avatar, null, PlatformRegistry.PlatformProviders[WellKnownPlatforms.Generic], true);
            asc = buildContext.ActivateExtensionContextRecursive<AnimatorServicesContext>();
            cc = asc.ControllerContext.CloneContext;

            vac = VirtualAnimatorController.Create(cc, "test");
            asc.ControllerContext.Controllers[animator] = vac;

            _lowerPriorityClip = VirtualClip.Create("Test lower priority");
            var layer = vac.AddLayer(LayerPriority.Default, "Test lower priority");
            _lowerPriorityState = layer.StateMachine!.AddState("Test lower priority", motion: _lowerPriorityClip);
            layer.StateMachine.DefaultState = _lowerPriorityState;
        }

        public override void TearDown()
        {
            if (avatar != null)
            {
                UnityEngine.Object.DestroyImmediate(avatar);
            }
        }

        protected GameObject CreateRoot(string name)
        {
            return new GameObject(name);
        }

        protected GameObject CreateAnimatedTarget(string name, float lowerPriorityValue)
        {
            var target = new GameObject(name);
            target.transform.parent = avatar.transform;

            _lowerPriorityClip.SetFloatCurve(
                EditorCurveBinding.FloatCurve(
                    asc.ObjectPathRemapper.GetVirtualPathForObject(target),
                    typeof(Transform),
                    "localPosition.x"
                ),
                AnimationCurve.Constant(0, 1, lowerPriorityValue)
            );

            return target;
        }

        private protected FloatPropAction SetPositionX(GameObject target, float value)
        {
            return new FloatPropAction(new PropertyTarget(target.transform, "localPosition.x"), value);
        }

        private protected void CompileGraph(ReactionGraph graph, bool writeDefaults)
        {
            _lowerPriorityState.WriteDefaultValues = writeDefaults;

            var backend = new UnityBlendTreeBackend(buildContext, vac);
            backend.PreprocessGraph(graph);
            ILBuild.Simplify(graph);
            backend.Build(graph);
            buildContext.DeactivateAllExtensionContexts();
        }

        protected int GetEffectLayerIndex(GameObject target)
        {
            var controller = animator.runtimeAnimatorController as AnimatorController
                ?? throw new InvalidOperationException("The test animator has no AnimatorController");
            var path = AnimationUtility.CalculateTransformPath(target.transform, animator.transform);

            for (var i = 0; i < controller.layers.Length; i++)
            {
                var layer = controller.layers[i];
                if (!layer.name.StartsWith(UnityBlendTreeBackend.EffectLayerPrefix, StringComparison.Ordinal))
                    continue;

                if (layer.stateMachine.states.Any(state =>
                        state.state.motion is AnimationClip clip &&
                        AnimationUtility.GetCurveBindings(clip).Any(binding => binding.path == path)))
                    return i;
            }

            throw new InvalidOperationException($"Could not find an effect layer animating {path}");
        }

        protected void AssertState(int layer, string expectedState)
        {
            var state = animator.GetCurrentAnimatorStateInfo(layer);
            Assert.That(state.shortNameHash, Is.EqualTo(Animator.StringToHash(expectedState)));
        }
    }
}