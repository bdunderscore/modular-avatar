#nullable enable
#if MA_VRCSDK3_AVATARS && MA_VRCSDK3_AVATARS_3_10_6_OR_NEWER

using System;
using System.Collections.Generic;
using System.Linq;
using nadena.dev.modular_avatar.core.editor.rc.Actions;
using nadena.dev.modular_avatar.core.editor.rc.Conditions;
using nadena.dev.modular_avatar.core.editor.rc.Graph;
using nadena.dev.ndmf.animator;
using UnityEditor;
using UnityEngine;
using VRC.Dynamics;

namespace nadena.dev.modular_avatar.core.editor.rc
{
    internal sealed class ConstraintSmoothingProcessor : IEffectProcessor
    {
        private readonly VRChatBlendTreeBackend _backend;

        public ConstraintSmoothingProcessor(VRChatBlendTreeBackend backend)
        {
            _backend = backend;
        }

        public EffectGroup? Accept(object targetKey, IReadOnlyList<ReactionNode> nodes)
        {
            if (targetKey is not VRCConstraintAction.Target
                {
                    TargetObject: VRCConstraintBase,
                    ResetProp: nameof(VRCConstraintBase.SmoothingFactor)
                }) return null;

            return new EffectGroup(this, targetKey, nodes.ToList(), UnityBlendTreeBackend.EffectSelectionLatency);
        }

        public bool CanMerge(EffectGroup a, EffectGroup b) => false;

        public void ProcessEffectGroup(UnityBlendTreeBackend backend, EffectGroup group)
        {
            var (branches, active) = EffectBranchRouting.Build(group);
            var syncInitLatencyTarget = group.AlignedGraphLatency + 1;
            var syncInit = _backend.SyncInitParam;
            var customLayer = backend.CreateEffectLayer(group);

            const int xNodeSize = 300;
            const int yNodeSize = 80;
            var stateMachine = customLayer.StateMachine
                ?? throw new InvalidOperationException("Animator layer was created without a state machine");
            stateMachine.EntryPosition = Vector3.zero;
            stateMachine.AnyStatePosition = Vector3.up * yNodeSize;
            stateMachine.ParentStateMachinePosition = Vector3.up * (2 * yNodeSize);
            stateMachine.ExitPosition = Vector3.right * (xNodeSize * 4);

            var movingGuard = EffectConditionDnf.FromExpression(new ParameterExpression(
                syncInit,
                syncInitLatencyTarget,
                ParameterExpression.ConditionMode.GreaterThan
            ));
            var syncPendingGuard = EffectConditionDnf.FromExpression(new ParameterExpression(
                syncInit,
                ((float)syncInitLatencyTarget).NextLargest(),
                ParameterExpression.ConditionMode.LessThan
            ));

            VirtualState? defaultState = null;
            for (var i = group.Nodes.Count - 1; i >= 0; i--)
            {
                var route = branches[i];
                if (!route.HasValue) continue;

                var groupPos = Vector3.down * yNodeSize * 4 * i;
                var (movingClip, lockedClip) = ComputeClips(backend, group.Nodes[i]);

                var moving = stateMachine.AddState($"S{i}: Moving",
                    position: groupPos + new Vector3(xNodeSize, 0, 0));
                moving.Motion = movingClip;

                var syncPending = stateMachine.AddState($"S{i}: Sync Pending",
                    position: groupPos + new Vector3(xNodeSize * 2, yNodeSize, 0));
                syncPending.Motion = lockedClip;

                if (group.DefaultNode == i)
                    defaultState = syncPending;

                var ownership = route.Value;
                EffectBranchRouting.AddEntryTransitions(stateMachine, moving, ownership.Entry.And(movingGuard));
                EffectBranchRouting.AddEntryTransitions(stateMachine, syncPending,
                    ownership.Entry.And(syncPendingGuard));
                EffectBranchRouting.AddExitTransitions(moving, ownership.Exit);
                // Keep the startup pose until the inputs have settled and another branch owns the group.
                EffectBranchRouting.AddExitTransitions(syncPending, ownership.Exit.And(movingGuard));
            }

            if (!active.IsTrue)
            {
                var noEffect = stateMachine.AddState("No effect", position: new Vector3(xNodeSize, -yNodeSize, 0));
                noEffect.Motion = VirtualClip.Create("No effect");
                EffectBranchRouting.AddEntryTransitions(stateMachine, noEffect, EffectConditionDnf.True);
                EffectBranchRouting.AddExitTransitions(noEffect, active);

                if (group.DefaultNode == null)
                    defaultState = noEffect;
            }

            stateMachine.DefaultState = defaultState ?? throw new InvalidOperationException(
                "The effect group's default node does not identify a reachable constraint smoothing state");
            backend.AddEffectLayer(new LayerPriority(int.MaxValue), customLayer);
            backend.RecordEffectGroup(group, customLayer);
        }

        private static (VirtualClip Moving, VirtualClip Locked) ComputeClips(UnityBlendTreeBackend backend,
            ReactionNode node)
        {
            var action = node.Effects.OfType<VRCConstraintAction>().LastOrDefault();
            if (action == null || action.TargetObject is not Component target || target == null)
            {
                var empty = VirtualClip.Create("Empty");
                return (empty, empty);
            }

            var path = backend.ObjectPathRemapper.GetVirtualPathForObject(target.gameObject);
            var type = target.GetType();
            var locked = CreateClip("Locked", 1f, AnimationCurve.Constant(0, 1, 0));
            var duration = action.TransitionDuration;
            var tau = duration / 6f;
            var taperStart = 5f * tau;
            if (action.SelectedProp == null || float.IsNaN(duration) || float.IsInfinity(duration) ||
                tau <= 0 || taperStart >= duration)
            {
                return (locked, locked);
            }

            // Hold for five time constants (~99.3% of a step), then taper to immediate tracking.
            var slope = -tau / (duration - taperStart);
            var smoothing = new AnimationCurve(
                new Keyframe(0, tau, 0, 0),
                new Keyframe(taperStart, tau, 0, slope),
                new Keyframe(duration, 0, slope, 0))
            {
                preWrapMode = WrapMode.ClampForever,
                postWrapMode = WrapMode.ClampForever
            };
            var moving = CreateClip("Moving", duration, smoothing);
            var settings = moving.Settings;
            settings.loopTime = false;
            moving.Settings = settings;
            return (moving, locked);

            VirtualClip CreateClip(string name, float length, AnimationCurve smoothingCurve)
            {
                var clip = VirtualClip.Create(name);
                foreach (var (property, value) in action.ConstProps)
                {
                    clip.SetFloatCurve(Binding(property), AnimationCurve.Constant(0, length, value));
                }

                if (action.SelectedProp != null)
                {
                    clip.SetFloatCurve(Binding(action.SelectedProp), AnimationCurve.Constant(0, length, 1));
                }

                clip.SetFloatCurve(Binding(action.ResetProp), smoothingCurve);
                return clip;
            }

            EditorCurveBinding Binding(string property) => EditorCurveBinding.FloatCurve(path, type, property);
        }

        public void ApplyStaticState(EffectGroup group) => throw new NotImplementedException();
    }
}
#endif
