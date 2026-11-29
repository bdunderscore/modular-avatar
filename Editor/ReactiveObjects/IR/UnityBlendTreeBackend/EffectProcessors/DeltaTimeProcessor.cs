#nullable enable
#if MA_VRCSDK3_AVATARS

using System;
using System.Collections.Generic;
using System.Linq;
using nadena.dev.modular_avatar.core.editor.rc.Actions;
using nadena.dev.modular_avatar.core.editor.rc.Conditions;
using nadena.dev.modular_avatar.core.editor.rc.Graph;
using nadena.dev.ndmf.animator;
using UnityEditor;
using UnityEngine;

namespace nadena.dev.modular_avatar.core.editor.rc
{
    internal class DeltaTimeProcessor : IEffectProcessor
    {
        private readonly VRChatBlendTreeBackend Backend;

        public DeltaTimeProcessor(VRChatBlendTreeBackend backend)
        {
            Backend = backend;
        }

        public EffectGroup? Accept(object targetKey, IReadOnlyList<ReactionNode> nodes)
        {
            if (targetKey is not DeltaTimeControlAction.Target) return null;

            var nodesList = nodes.ToList();
            return new EffectGroup(this, targetKey, nodesList, UnityBlendTreeBackend.EffectSelectionLatency);
        }

        public bool CanMerge(EffectGroup a, EffectGroup b)
        {
            return false;
        }

        public void ProcessEffectGroup(UnityBlendTreeBackend backend, EffectGroup group)
        {
            // The animator structure in the custom layer we generate looks a bit like this:
            //    /----> Sync Pending ----------------------v
            //  Entry -> Moving -> Transition -> Locked -> Exit
            //               \--------\---------------------^
            //
            // This is copied for each reachable branch.
            var (branches, active) = EffectBranchRouting.Build(group);
            var syncInitLatencyTarget = group.AlignedGraphLatency + 1;
            var deltaTime = Backend.DeltaTimeParam;
            var syncInit = Backend.SyncInitParam;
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
                ComputeClips(group.Nodes[i], out var movingClip, out var lockedClip, out var movingTime,
                    out var transitionTime);

                var moving = stateMachine.AddState($"S{i}: Moving",
                    position: groupPos + new Vector3(xNodeSize, 0, 0));
                moving.Motion = movingClip;
                moving.TimeParameter = deltaTime;

                var transition = stateMachine.AddState($"S{i}: Transition",
                    position: groupPos + new Vector3(xNodeSize * 2, 0, 0));
                transition.Motion = movingClip;
                transition.TimeParameter = deltaTime;

                var locked = stateMachine.AddState($"S{i}: Locked",
                    position: groupPos + new Vector3(xNodeSize * 3, 0, 0));
                locked.Motion = lockedClip;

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
                EffectBranchRouting.AddExitTransitions(transition, ownership.Exit);
                EffectBranchRouting.AddExitTransitions(locked, ownership.Exit);
                // Keep the startup pose until the inputs have settled and another branch owns the group.
                EffectBranchRouting.AddExitTransitions(syncPending, ownership.Exit.And(movingGuard));
                CreateTimedTransition(moving, transition, movingTime);
                CreateTimedTransition(transition, locked, transitionTime);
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

            if (defaultState == null)
            {
                throw new InvalidOperationException(
                    "The effect group's default node does not identify a reachable DeltaTime state");
            }

            stateMachine.DefaultState = defaultState;
            backend.AddEffectLayer(new LayerPriority(int.MaxValue), customLayer);
            backend.RecordEffectGroup(group, customLayer);

            VirtualStateTransition CreateTimedTransition(VirtualState source, VirtualState destination, float exitTime)
            {
                var transition = VirtualStateTransition.Create();
                transition.SetDestination(destination);
                transition.Duration = 0;
                transition.ExitTime = exitTime;
                transition.HasFixedDuration = true;
                source.Transitions = source.Transitions.Add(transition);
                return transition;
            }

            void ComputeClips(
                ReactionNode node,
                out VirtualClip movingClip,
                out VirtualClip lockedClip,
                out float movingTime,
                out float transitionTime
            )
            {
                // For now, we do frametime-independent lerp smoothing. Transition time is defined as six
                // time constants (τ); after five, we begin slewing over to a fully locked configuration.
                // At this time (5/6 of the transition time), we are 1-e^(-5) = ~99.3% of the way to
                // the target. We then spend one more time constant slewing over to be fully locked in place.

                // The actual motion we need to generate is therefore a piecewise approximation of the
                // function
                //
                //   exp(-ΔT / τ) (or 1- the same)
                //
                // Sample the curve at several frame rates, plus the limiting cases.
                var action = node.Effects.OfType<DeltaTimeControlAction>().LastOrDefault();
                if (action == null || action.TargetObject is not Component targetComponent)
                {
                    lockedClip = movingClip = VirtualClip.Create("Empty");
                    movingTime = transitionTime = 1;
                    return;
                }

                var targetPath = backend.ObjectPathRemapper.GetVirtualPathForObject(targetComponent.gameObject);
                var targetType = targetComponent.GetType();

                lockedClip = VirtualClip.Create("Locked");
                foreach (var (prop, value) in action.ConstProps)
                {
                    lockedClip.SetFloatCurve(
                        TargetProp(prop),
                        AnimationCurve.Constant(0, 1, value)
                    );
                }

                if (action.SelectedProp != null)
                {
                    lockedClip.SetFloatCurve(
                        TargetProp(action.SelectedProp),
                        AnimationCurve.Constant(0, 1, 1f)
                    );
                }

                lockedClip.SetFloatCurve(
                    TargetProp(action.AntiSelectedProp),
                    AnimationCurve.Constant(0, 1, 0f)
                );
                
                if (action.TransitionDuration <= 0 || action.SelectedProp == null)
                {
                    movingClip = lockedClip;
                    movingTime = transitionTime = 1;
                    return;
                }
                
                var tau = action.TransitionDuration / 6f;
                movingTime = tau * 5f;
                transitionTime = tau;

                movingClip = VirtualClip.Create("Transition");
                foreach (var (prop, value) in action.ConstProps)
                {
                    movingClip.SetFloatCurve(
                        TargetProp(prop),
                        AnimationCurve.Constant(0, 1, value)
                    );
                }

                movingClip.SetFloatCurve(
                    TargetProp(action.SelectedProp),
                    InterpolationCurve(tau, false)
                );
                movingClip.SetFloatCurve(
                    TargetProp(action.AntiSelectedProp),
                    InterpolationCurve(tau, true)
                );
                
                
                EditorCurveBinding TargetProp(string prop)
                {
                    return EditorCurveBinding.FloatCurve(targetPath, targetType, prop);
                }
            }

            AnimationCurve InterpolationCurve(float tau, bool invert)
            {
                var deltaTimes = new[] { 1, 1f / 15, 1f / 30, 1f / 45, 1f / 90, 1f / 120, 1f / 200, 0 };

                var frames = deltaTimes.OrderBy(a => a).Select(dt =>
                {
                    var value = (float)Math.Exp(-dt / tau);
                    var derivative = value * -(1 / tau);

                    Keyframe kf = new()
                    {
                        value = value,
                        inTangent = derivative,
                        outTangent = derivative,
                        // TODO - find a better approximation here
                        inWeight = 1,
                        outWeight = 1,
                        time = dt,
                        weightedMode = WeightedMode.Both
                    };

                    if (!invert)
                    {
                        kf.value = 1 - kf.value;
                        kf.inTangent = -kf.inTangent;
                        kf.outTangent = -kf.outTangent;
                    }

                    return kf;
                }).ToArray();

                var ac = new AnimationCurve();
                ac.keys = frames;
                ac.preWrapMode = WrapMode.ClampForever;
                ac.postWrapMode = WrapMode.ClampForever;

                return ac;
            }
        }

        public void ApplyStaticState(EffectGroup group)
        {
            throw new NotImplementedException();
        }
    }
}
#endif