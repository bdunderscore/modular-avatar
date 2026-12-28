#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using nadena.dev.modular_avatar.core.editor.rc.Actions;
using nadena.dev.modular_avatar.core.editor.rc.Conditions;
using nadena.dev.modular_avatar.core.editor.rc.Graph;
using nadena.dev.modular_avatar.core.editor.rc.Transformations;
using nadena.dev.ndmf.animator;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace nadena.dev.modular_avatar.core.editor.rc
{
    internal sealed partial class UnityBlendTreeBackend : IReactionBackend
    {
        public const string ALWAYS_ONE = "$$MA/RC/AlwaysOne";
        internal const string EffectLayerPrefix = "MA/RC Effect: ";
        internal const int EffectSelectionLatency = 1;
        public AnimationIndex AnimationIndex { get; private set; }
        public ObjectPathRemapper ObjectPathRemapper { get; private set; }
        public VirtualClip AlwaysOnClip { get; }
        public VirtualBlendTree RootTree { get; }
        public VirtualBlendTree BaseLayerTree { get; }
        public VirtualClip BaseLayerClip { get; }
        
        private readonly VirtualAnimatorController _vac;
        private readonly CloneContext _cloneContext;
        private bool? _effectWriteDefaults;

        internal VirtualAnimatorController VirtualController => _vac;

        private readonly ReactiveDebugProbe _debugProbe;

        private ReactionParameters? __parameters;
        private List<(string Name, float Value)>? _parameterBaseBindings;

        internal List<IEffectProcessor> _effectProcessors = new();

        internal ReactionParameters Parameters
        {
            get => __parameters ?? throw new InvalidOperationException("Parameters have not been initialized");
            set
            {
                if (__parameters != value && __parameters != null)
                {
                    throw new InvalidOperationException("Parameters have already been initialized");
                }

                __parameters = value;
            }
        }

        public UnityBlendTreeBackend(ndmf.BuildContext buildContext, VirtualAnimatorController vac,
            ReactiveDebugProbe? debugProbe = null)
        {
            _effectProcessors.Add(new SimplePropProcessor());
            
            var asc = buildContext.Extension<AnimatorServicesContext>();
            AnimationIndex = asc.AnimationIndex;
            ObjectPathRemapper = asc.ObjectPathRemapper;
            _cloneContext = asc.ControllerContext.CloneContext;
            
            _debugProbe = debugProbe ?? ReactiveDebugProbe.None;
            _vac = vac;

            AlwaysOnClip = VirtualClip.Create("Base");

            RootTree = VirtualBlendTree.Create("Root");
            RootTree.BlendType = BlendTreeType.Direct;
            RootTree.NormalizedBlendValues = false;
            RootTree.UseAutomaticThresholds = false;

            RootTree.Children = RootTree.Children.Add(new VirtualBlendTree.VirtualChildMotion
            {
                Motion = AlwaysOnClip,
                DirectBlendParameter = ALWAYS_ONE
            });

            // Base layer at lowest priority to hold initial active-state defaults
            var baseBlendTree = VirtualBlendTree.Create("BaseLayerTree");
            BaseLayerClip = VirtualClip.Create("BaseLayerClip");
            baseBlendTree.BlendType = BlendTreeType.Direct;
            baseBlendTree.NormalizedBlendValues = false;
            baseBlendTree.UseAutomaticThresholds = false;
            baseBlendTree.Children = baseBlendTree.Children.Add(new VirtualBlendTree.VirtualChildMotion
            {
                Motion = BaseLayerClip,
                DirectBlendParameter = ALWAYS_ONE
            });
            BaseLayerTree = baseBlendTree;
        }

        internal VirtualLayer CreateEffectLayer(EffectGroup group)
        {
            var layer = VirtualLayer.Create(_cloneContext, EffectLayerPrefix + group.TargetKey);
            // Unity disallows dots in state machine names, but the layer can keep its original name.
            layer.StateMachine!.Name = layer.Name.Replace('.', '_');
            return layer;
        }

        internal void AddEffectLayer(LayerPriority priority, VirtualLayer layer)
        {
            var writeDefaults = _effectWriteDefaults ??=
                MergeAnimatorProcessor.AnalyzeLayerWriteDefaults(_vac) ?? true;
            layer.BlendingMode = AnimatorLayerBlendingMode.Override;
            layer.DefaultWeight = 1;
            foreach (var state in layer.StateMachine!.AllStates())
            {
                state.WriteDefaultValues = state.Motion is VirtualBlendTree || writeDefaults;
            }

            _vac.AddLayer(priority, layer);
        }

        internal void RecordEffectGroup(EffectGroup group, VirtualLayer layer) =>
            _debugProbe.Offer("Effect group layer", group, layer);

        public string AddUniqueParameter(string prefix, float value)
        {
            var name = Parameters.AddParameter(prefix, value);
            // Keep the runtime fallback separate from the animator's evaluated startup value.
            (_parameterBaseBindings ??= new()).Add((name, value));
            return name;
        }

        public void SetParameterInitialValue(string name, float value)
        {
            Parameters.SetParameterInitialValue(name, value);
        }

        public float GetParameterInitialValue(string parameterName)
        {
            return Parameters.GetParameterInitialValue(parameterName);
        }

        internal void EnsureParameterPresent(string parameterName, float defaultValue = 0)
        {
            if (Parameters.ParameterDefaults.ContainsKey(parameterName)) return;

            var value = _vac.Parameters.TryGetValue(parameterName, out var parameter)
                ? AnimatorParameterValue(parameter)
                : defaultValue;
            Parameters.EnsureParameter(parameterName, value);
        }

        private static float AnimatorParameterValue(AnimatorControllerParameter parameter)
        {
            return parameter.type switch
            {
                AnimatorControllerParameterType.Bool => parameter.defaultBool ? 1 : 0,
                AnimatorControllerParameterType.Int => parameter.defaultInt,
                _ => parameter.defaultFloat
            };
        }

        public void PreprocessGraph(ReactionGraph graph)
        {
            if (graph == null) throw new ArgumentNullException(nameof(graph));

            PrepareParameterDefaults(graph);
            ProcessExternalObjectStateInputsTransform.Apply(graph, this);
        }

        private static void LowerSemanticActions(ReactionGraph graph)
        {
            foreach (var node in graph.Nodes)
            {
                for (var i = 0; i < node.Effects.Count; i++)
                {
                    node.Effects[i] = LowerSemanticAction(node.Effects[i]);
                }
            }
        }

        private static IAction LowerSemanticAction(IAction action)
        {
            if (action is AlreadyApplied applied)
                return new AlreadyApplied(LowerSemanticAction(applied.Inner));

            return action switch
            {
                SetShapeKey shape => new FloatPropAction(
                    new PropertyTarget(
                        shape.Renderer,
                        ReactiveObjectAnalyzer.BlendshapePrefix + shape.ShapeName),
                    shape.Value),
                SetMaterial material => new ObjectPropAction(
                    new PropertyTarget(
                        material.Renderer,
                        $"m_Materials.Array.data[{material.MaterialIndex}]"),
                    material.Material),
                _ => action
            };
        }

        internal void PrepareParameterDefaults(ReactionGraph graph)
        {
            Parameters = graph.Parameters;
            foreach (var node in graph.Nodes)
            {
                var expression = node.Expression;
                RegisterParameterDefaults(ref expression);
                node.Expression = expression;

                foreach (var action in node.Effects.OfType<DriveParameter>())
                    EnsureParameterPresent(action.ParameterName);
            }
        }

        private void RegisterParameterDefaults(ref IExpression expression)
        {
            if (expression is ParameterExpression parameter)
            {
                // Only read values from FX if we didn't find them in expression parameters
                if (_vac.Parameters.TryGetValue(parameter.ParameterName, out var existing))
                {
                    var existingValue = AnimatorParameterValue(existing);
                    Parameters.EnsureParameter(parameter.ParameterName, existingValue);
                }
                else
                {
                    Parameters.EnsureParameter(parameter.ParameterName, 0);
                }

                return;
            }

            expression.Walk(RegisterParameterDefaults);
        }

        public void Build(ReactionGraph graph)
        {
            if (graph == null) throw new ArgumentNullException(nameof(graph));

            Parameters = graph.Parameters;
            LowerSemanticActions(graph);
            RemoveRedundantAlreadyAppliedActions(graph);

            var graphs = OptimizeForBackend(graph);
            _debugProbe.Offer("After OptimizeForBackend", graphs);
            foreach (var subgraph in graphs)
            {
                var groups = AlignNodesTransform.CreateEffectGroups(_effectProcessors, subgraph);
                var aligned = AlignNodesTransform.Apply(this, groups);
                aligned = MergeEffectNodesTransform.MergeNodes(this, aligned);
                AssignInitialGroupStatesTransform.Apply(this, aligned);
                foreach (var group in aligned)
                    group.Emit(this);
            }

            WriteParameterBaseBindings();
            CommitParameters(HasApplyTreeWork || HasBaseTreeWork);
        }

        private IReadOnlyList<ReactionGraph> OptimizeForBackend(ReactionGraph graph)
        {
            ConvertToInternalParametersTransform.Apply(this, graph);
            BooleanSimplifyTransform.Apply(graph);
            RemoveConstantFalseNodesTransform.Apply(graph);

            // ConvertToInternalParameters introduces new effects on existing nodes, so we need to decompose again.
            DecomposeTransform.Apply(graph);
            AssertDecomposed(graph);

            AssignInitialStates.ProcessGraph(this, graph);
            AssertDecomposed(graph);

            BreakLoopsTransform.Apply(graph);
            AssertDecomposed(graph);

            PruneUnusedInternalParametersTransform.Apply(graph);
            AssertDecomposed(graph);

            graph.Parameters.PruneOrphanedInternalParameters(graph);
            return SplitIntoSubgraphsTransform.Apply(graph);
        }

        private void WriteParameterBaseBindings()
        {
            if (_parameterBaseBindings is { } bindings)
            {
                foreach (var (name, value) in bindings)
                {
                    if (!Parameters.HasParameter(name)) continue;
                    BaseLayerClip.SetFloatCurve(EditorCurveBinding.FloatCurve("", typeof(Animator), name),
                        AnimationCurve.Constant(0, 1, value));
                }

                _parameterBaseBindings = null;
            }
        }

        private static void AssertDecomposed(ReactionGraph graph)
        {
            foreach (var node in graph.Nodes)
            {
                if (node.Effects.Count != 1)
                    throw new InvalidOperationException("Expected node to be decomposed");
            }
        }

        internal bool HasApplyTreeWork => RootTree.Children.Count > 1;

        internal bool HasBaseTreeWork =>
            BaseLayerTree.Children.Count > 1 ||
            BaseLayerClip.GetFloatCurveBindings().Any() ||
            BaseLayerClip.GetObjectCurveBindings().Any();

        private void RemoveRedundantAlreadyAppliedActions(ReactionGraph graph)
        {
            foreach (var node in graph.Nodes)
            {
                if (node.Expression is not Constant { Value: true }) continue;

                for (var i = node.Effects.Count - 1; i >= 0; i--)
                {
                    if (node.Effects[i] is not AlreadyApplied applied) continue;

                    var action = applied.Inner;
                    if (IsRedundantInitialAction(graph, action))
                    {
                        node.Effects.RemoveAt(i);
                    }
                    else
                    {
                        node.Effects[i] = action;
                    }
                }
            }

            graph.Nodes.RemoveAll(node => node.Effects.Count == 0);
        }

        private bool IsRedundantInitialAction(ReactionGraph graph, IAction action)
        {
            switch (action)
            {
                case NullAction:
                    return true;
                case FloatPropAction prop:
                {
                    var binding = FloatPropAction.GetCurveBinding(prop.Prop, ObjectPathRemapper);
                    return !binding.HasValue || !AnimationIndex.GetClipsForBinding(binding.Value).Any();
                }
                case ObjectPropAction prop:
                {
                    var binding = ObjectPropAction.GetCurveBinding(prop.Prop, ObjectPathRemapper);
                    return !binding.HasValue || !AnimationIndex.GetClipsForBinding(binding.Value).Any();
                }
                case DriveActiveState active:
                {
                    var binding = FloatPropAction.GetCurveBinding(
                        PropertyTarget.ForObjectActive(active.Target),
                        ObjectPathRemapper);
                    return (!binding.HasValue || !AnimationIndex.GetClipsForBinding(binding.Value).Any()) &&
                           !HasObjectActiveState(graph, active.Target);
                }
                default:
                    return false;
            }
        }

        private static bool HasObjectActiveState(ReactionGraph graph, GameObject target)
        {
            return graph.Nodes.Any(node => HasObjectActiveState(node.Expression, target));
        }

        private static bool HasObjectActiveState(IExpression expression, GameObject target)
        {
            if (expression is ObjectActiveState state && state.TargetObject == target) return true;

            var found = false;
            expression.Walk((ref IExpression child) =>
            {
                if (HasObjectActiveState(child, target)) found = true;
            });
            return found;
        }

        /// <summary>
        ///     Removes internal RC parameters from the VAC that are no longer referenced by any
        ///     node in the graph after pruning. This prevents orphaned parameters (e.g. ObjActive/X
        ///     parameters whose EffectGroups were removed by PruneUnusedInternalParametersTransform)
        ///     from remaining in the animator with stale or incorrect default values.
        /// </summary>
        internal void CommitParameters(bool includeAlwaysOne)
        {
            const string rcPrefix = "$$MA/RC/";
            const string delayPrefix = "$$MA/RC/DELAY/";
            var orphans = _vac.Parameters.Keys
                .Where(k => k.StartsWith(rcPrefix)
                            && !k.StartsWith(delayPrefix)
                            && k != ALWAYS_ONE
                            && !Parameters.ParameterDefaults.ContainsKey(k))
                .ToList();

            // Build the pruned dictionary first, then assign once.
            // Assigning to _vac.Parameters is O(n) (it triggers a parameter-change callback),
            // so we batch all removals through Aggregate before the single assignment.
            var parameters = orphans.Aggregate(_vac.Parameters, (dict, name) => dict.Remove(name));
            foreach (var (name, value) in Parameters.ParameterDefaults)
                parameters = parameters.SetItem(name, new AnimatorControllerParameter { name = name, type = AnimatorControllerParameterType.Float, defaultFloat = value });
            if (includeAlwaysOne)
                parameters = parameters.SetItem(ALWAYS_ONE, new AnimatorControllerParameter
                {
                    name = ALWAYS_ONE,
                    type = AnimatorControllerParameterType.Float,
                    defaultFloat = 1
                });
            _vac.Parameters = parameters;
        }
    }
}
