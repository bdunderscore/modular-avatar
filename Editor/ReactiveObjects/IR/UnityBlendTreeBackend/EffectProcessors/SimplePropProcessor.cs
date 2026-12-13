#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using nadena.dev.modular_avatar.core.editor.rc.Actions;
using nadena.dev.modular_avatar.core.editor.rc.Graph;
using nadena.dev.ndmf.animator;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace nadena.dev.modular_avatar.core.editor.rc
{
    /// <summary>
    ///     Processes a number of simple action types that turn into single animation curves:
    ///     DriveActiveState, DriveInternalParameter, DriveParameter, FloatPropAction, ObjectPropAction,
    ///     SetMaterial, SetShapeKey, and NullAction
    /// </summary>
    internal class SimplePropProcessor : IEffectProcessor
    {
        private struct PropInfo
        {
            public Object? Target;
            public string Name;
            public Type TargetType;
            public bool IsPPtr;
            public object? Value;
        }

        private PropInfo? ActionToProp(IAction action)
        {
            switch (action)
            {
                case DriveActiveState das:
                    return new PropInfo
                    {
                        Target = das.Target,
                        Name = "m_IsActive",
                        TargetType = typeof(GameObject),
                        IsPPtr = false,
                        Value = das.Active ? 1f : 0f
                    };
                case DriveParameter dp:
                    return new PropInfo
                    {
                        Target = null,
                        Name = dp.ParameterName,
                        TargetType = typeof(Animator),
                        IsPPtr = false,
                        Value = dp.Value
                    };
                case DriveInternalParameter dip:
                    return new PropInfo
                    {
                        Target = null,
                        Name = dip.ParameterName,
                        TargetType = typeof(Animator),
                        IsPPtr = false,
                        Value = dip.State ? 1f : 0f
                    };
                case FloatPropAction fp:
                {
                    var target = fp.Prop.TargetObject;
                    if (target == null) return null;
                    return new PropInfo
                    {
                        Target = target,
                        Name = fp.Prop.PropertyName,
                        TargetType = target.GetType(),
                        IsPPtr = false,
                        Value = fp.Value
                    };
                }
                case ObjectPropAction op:
                {
                    var target = op.Prop.TargetObject;
                    if (target == null) return null;
                    return new PropInfo
                    {
                        Target = target,
                        Name = op.Prop.PropertyName,
                        TargetType = target.GetType(),
                        IsPPtr = true,
                        Value = op.Value
                    };
                }
                case NullAction: // fall through
                default:
                    return null;
            }
        }

        private IEnumerable<PropInfo> ActionToProps(IEnumerable<IAction> actions)
        {
            foreach (var action in actions)
            {
                if (action is TargetKeyOverride tko)
                {
                    foreach (var inner in ActionToProps(tko.Actions))
                    {
                        yield return inner;
                    }
                }
                else
                {
                    var prop = ActionToProp(action);
                    if (prop.HasValue)
                    {
                        yield return prop.Value;
                    }
                }
            }
        }

        public EffectGroup? Accept(object targetKey, IReadOnlyList<ReactionNode> nodes)
        {
            switch (targetKey)
            {
                case MaterialSlotTarget:
                case MeshSectionTarget:
                case InternalParameterTarget:
                case ObjectActiveTarget:
                case ParameterTarget:
                case PropertyTarget:
                case ShapeKeyTarget:
                    return BuildEffectGroup(targetKey, nodes);
                default:
                    // Special case - accept if all actions are NullActions
                    // (this helps making unit tests a bit easier)
                    if (nodes.All(n => n.Effects.All(a => a is NullAction)))
                    {
                        return BuildEffectGroup(targetKey, nodes);
                    }
                    
                    return null;
            }
        }

        public bool CanMerge(EffectGroup a, EffectGroup b)
        {
            return true;
        }

        private EffectGroup BuildEffectGroup(object targetKey, IEnumerable<ReactionNode> nodes)
        {
            var nodeList = nodes.ToList();
            return new EffectGroup(this, targetKey, nodeList, UnityBlendTreeBackend.EffectSelectionLatency);
        }

        public void ProcessEffectGroup(UnityBlendTreeBackend backend, EffectGroup group)
        {
            var layer = backend.CreateEffectLayer(group);
            var machine = layer.StateMachine ?? throw new InvalidOperationException("Effect layer has no state machine");
            const int columnSpacing = 300;
            const int rowSpacing = 80;
            machine.EntryPosition = Vector3.zero;
            machine.AnyStatePosition = Vector3.up * rowSpacing;
            machine.ParentStateMachinePosition = Vector3.up * (2 * rowSpacing);
            machine.ExitPosition = Vector3.right * (2 * columnSpacing);
            var (branches, active) = EffectBranchRouting.Build(group);
            var states = new VirtualState?[group.Nodes.Count];
            var row = 0;

            for (var index = 0; index < group.Nodes.Count; index++)
            {
                if (!branches[index].HasValue) continue;

                var state = machine.AddState($"Branch {index}", position: BranchPosition());
                state.Motion = GenerateMotion(backend, group.Nodes[index]);
                states[index] = state;
            }

            VirtualState? fallbackState = null;
            if (!active.IsTrue)
            {
                fallbackState = machine.AddState("No effect", position: BranchPosition());
                fallbackState.Motion = VirtualClip.Create("No effect");
            }

            var defaultState = group.DefaultNode is { } defaultNode && defaultNode >= 0 && defaultNode < states.Length
                ? states[defaultNode]
                : group.DefaultNode.HasValue ? null : fallbackState;
            if (defaultState == null) throw new InvalidOperationException("Effect group default does not identify a reachable state");
            machine.DefaultState = defaultState;

            for (var index = group.Nodes.Count - 1; index >= 0; index--)
            {
                if (branches[index] is { } route) AddRoute(states[index]!, route);
            }

            if (fallbackState != null)
                AddRoute(fallbackState, new EffectBranchRouting.Route(EffectConditionDnf.True, active));

            backend.AddEffectLayer(new LayerPriority(1), layer);
            backend.RecordEffectGroup(group, layer);

            Vector3 BranchPosition() => new Vector3(columnSpacing, rowSpacing * row++, 0);

            void AddRoute(VirtualState state, EffectBranchRouting.Route route)
            {
                if (!(route.Entry.IsTrue && machine.States.Count == 1 && state == defaultState))
                    EffectBranchRouting.AddEntryTransitions(machine, state, route.Entry);
                EffectBranchRouting.AddExitTransitions(state, route.Exit);
            }
        }

        private VirtualClip GenerateMotion(UnityBlendTreeBackend backend, ReactionNode node)
        {
            var clip = VirtualClip.Create("Effect");

            foreach (var prop in ActionToProps(node.Effects))
            {
                var targetObj = ResolveTarget(prop.Target);
                string targetPath;
                if (targetObj == null) targetPath = ""; // animator target
                else targetPath = backend.ObjectPathRemapper.GetVirtualPathForObject(targetObj);

                if (prop.IsPPtr)
                {
                    var ecb = EditorCurveBinding.PPtrCurve(
                        targetPath,
                        prop.TargetType,
                        prop.Name
                    );
                    clip.SetObjectCurve(ecb, new ObjectReferenceKeyframe[]
                    {
                        new()
                        {
                            time = 0,
                            value = (Object?)prop.Value
                        }
                    });
                }
                else
                {
                    var ecb = EditorCurveBinding.FloatCurve(
                        targetPath,
                        prop.TargetType,
                        prop.Name
                    );
                    clip.SetFloatCurve(ecb, ConstantCurve((float)prop.Value!));
                }
            }

            return clip;
        }

        private static AnimationCurve ConstantCurve(float value)
        {
            if (!float.IsNaN(value)) return AnimationCurve.Constant(0, 1, value);

            var curve = new AnimationCurve();
            curve.AddKey(new Keyframe(0, value));
            return curve;
        }

        private GameObject? ResolveTarget(Object? propTarget)
        {
            if (propTarget == null) return null;
            if (propTarget is Component c) return c.gameObject;
            if (propTarget is GameObject go) return go;
            throw new ArgumentException($"Invalid target type {propTarget.GetType().FullName} for prop target");
        }
    }
}
