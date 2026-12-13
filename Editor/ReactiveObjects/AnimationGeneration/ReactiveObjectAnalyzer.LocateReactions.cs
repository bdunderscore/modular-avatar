#nullable enable

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using nadena.dev.modular_avatar.core.editor.rc.Actions;
using nadena.dev.modular_avatar.core.editor.rc.Graph;
using nadena.dev.modular_avatar.core.vertex_filters;
using nadena.dev.ndmf;
using nadena.dev.ndmf.preview;
using UnityEngine;

namespace nadena.dev.modular_avatar.core.editor
{
    partial class ReactiveObjectAnalyzer
    {
        private ReactionRule ObjectRule(IAction action, Component controllingObject,
            GameObject? affectedObject = null)
        {
            var rule = new ReactionRule(action);

            BuildConditions(controllingObject, rule, affectedObject);
            
            return rule;
        }

        private string GetActiveSelfProxy(GameObject obj)
        {
            if (_rpe != null)
            {
                return _rpe.GetActiveSelfProxy(obj);
            }
            var param = "__ActiveSelfProxy/" + obj.GetEntityId();
            if (_simulationInitialStates != null)
                _simulationInitialStates[param] = obj.activeSelf ? 1.0f : 0.0f;
            return param;
        }

        private readonly Dictionary<(SkinnedMeshRenderer, string), HashSet<(SkinnedMeshRenderer, string)>>
            _blendshapeSyncMappings = new();

        private void LocateBlendshapeSyncs(GameObject root)
        {
            var components = _computeContext.GetComponentsInChildren<ModularAvatarBlendshapeSync>(root, true);

            foreach (var bss in components)
            {
                var localMesh = _computeContext.GetComponent<SkinnedMeshRenderer>(bss.gameObject);
                if (localMesh == null || localMesh.sharedMesh == null) continue;

                foreach (var entry in _computeContext.Observe(bss, bss_ => bss_.Bindings.ToImmutableList(),
                             Enumerable.SequenceEqual))
                {
                    if (entry.ReferenceMesh == null) continue;

                    var src = entry.ReferenceMesh.Get(bss);
                    if (src == null) continue;

                    var srcMesh = _computeContext.GetComponent<SkinnedMeshRenderer>(src);
                    if (srcMesh == null || srcMesh.sharedMesh == null) continue;

                    var localBlendshape = entry.LocalBlendshape;
                    if (string.IsNullOrWhiteSpace(localBlendshape))
                    {
                        localBlendshape = entry.Blendshape;
                    }

                    var srcBinding = (srcMesh, entry.Blendshape);
                    var dstBinding = (localMesh, localBlendshape);

                    if (!_blendshapeSyncMappings.TryGetValue(srcBinding, out var dstSet))
                    {
                        dstSet = new HashSet<(SkinnedMeshRenderer, string)>();
                        _blendshapeSyncMappings[srcBinding] = dstSet;
                    }

                    dstSet.Add(dstBinding);
                }
            }

            // For recursive blendshape syncs, we need to precompute the full set of affected blendshapes.
            foreach (var (src, dsts) in _blendshapeSyncMappings)
            {
                var visited = new HashSet<(SkinnedMeshRenderer, string)>();
                foreach (var item in Visit(src, visited).ToList())
                {
                    dsts.Add(item);
                }
            }

            IEnumerable<(SkinnedMeshRenderer, string)> Visit(
                (SkinnedMeshRenderer, string) key,
                HashSet<(SkinnedMeshRenderer, string)> visited
            )
            {
                if (!visited.Add(key)) yield break;

                if (_blendshapeSyncMappings.TryGetValue(key, out var children))
                {
                    foreach (var child in children)
                    {
                        foreach (var item in Visit(child, visited))
                        {
                            yield return item;
                        }
                    }
                }

                yield return key;
            }
        }

        private void BuildConditions(Component controllingComponent, ReactionRule rule, GameObject? affectedObject)
        {
            var affectedTransform = affectedObject?.transform;
            
            rule.ControllingObject = controllingComponent;

            var conditions = new List<ControlCondition>();

            var cursor = controllingComponent.transform;

            bool did_mami = false;

            _computeContext.ObservePath(controllingComponent.transform);

            while (cursor != null && !RuntimeUtil.IsAvatarRoot(cursor))
            {
                // Only look at the menu item closest to the object we're directly attached to, to avoid submenus
                // causing issues...
                var mami = _computeContext.GetComponent<ModularAvatarMenuItem>(cursor.gameObject);
                if (mami != null && !did_mami)
                {
                    did_mami = true;

                    var menuState = _computeContext.Observe(mami, c =>
                        (c.PortableControl?.Parameter, c.PortableControl?.Type, c.PortableControl?.Value, c.isDefault,
                            c.automaticValue));

                    float? configuredBoolDefault = null;
                    if (_context == null && menuState.automaticValue && menuState.Parameter is { } parameterName &&
                        MenuItemPreviewCondition.GetAmbientParameter(_computeContext, mami.gameObject, parameterName)
                            is { Type: ParameterSyncType.Bool, DefaultValue: var boolDefault })
                    {
                        configuredBoolDefault = boolDefault;
                    }
                    var mami_condition = ParameterAssignerPass.AssignMenuItemParameter(mami, _simulationInitialStates,
                        configuredBoolDefault: configuredBoolDefault);
                    if (mami_condition != null && _context == null)
                    {
                        mami_condition.Parameter = ResolvePreviewParameterName(mami, mami_condition.Parameter);
                        if (!menuState.automaticValue &&
                            TryGetPreviewParameterDefault(mami, mami_condition.Parameter, out var defaultValue))
                        {
                            mami_condition.InitialValue = defaultValue;
                        }
                    }

                    if (mami_condition != null && ForceMenuItems != null &&
                        ForceMenuItems.TryGetValue(mami_condition.Parameter, out var forcedMenuItem))
                    {
                        var enable = forcedMenuItem == mami;
                        mami_condition.InitialValue = 0.5f;
                        mami_condition.ParameterValueLo = enable ? 0 : 999f;
                        mami_condition.ParameterValueHi = 1000;
                        mami_condition.IsConstant = true;
                    }
                    
                    if (mami_condition != null) conditions.Add(mami_condition);
                }

                // We don't need to disable or enable this rule based on parents of the affected object, since
                // the rule is irrelevant when the affected object itself is disabled.
                var cursorTransform = cursor.transform;
                if (affectedTransform == null ||
                    (affectedTransform != cursorTransform && !affectedTransform.IsChildOf(cursorTransform)))
                {
                    conditions.Add(new ControlCondition
                    {
                        Parameter = GetActiveSelfProxy(cursor.gameObject),
                        DebugName = cursor.gameObject.name,
                        IsConstant = false,
                        InitialValue = _computeContext.Observe(cursor.gameObject, go => go.activeSelf) ? 1.0f : 0.0f,
                        ParameterValueLo = 0.5f,
                        ParameterValueHi = float.PositiveInfinity,
                        ReferenceObject = cursor.gameObject,
                        DebugReference = cursor.gameObject,
                    });
                }

                cursor = cursor.parent;
            }

            rule.ControllingConditions = conditions;
        }

        private Dictionary<object, AnimatedProperty> FindShapes(GameObject root)
        {
            var changers = _computeContext.GetComponentsInChildren<ModularAvatarShapeChanger>(root, true);

            Dictionary<object, AnimatedProperty> shapeKeys = new();

            foreach (var changer in changers)
            {
                if (changer.Shapes == null) continue;
                var shapes = _computeContext.Observe(changer, 
                    c => c.Shapes.Select(s => s.Clone()).ToList(), 
                    (a,b) => a.SequenceEqual(b)
                    );

                var threshold = _computeContext.Observe(changer, c => c.Threshold);

                foreach (var shape in shapes)
                {
                    var renderer = _computeContext.GetComponent<SkinnedMeshRenderer>(shape.Object.Get(changer));
                    if (renderer == null) continue;
                    
                    var mesh = _computeContext.Observe(renderer, r => r.sharedMesh);
                    _computeContext.Observe(mesh);
                    if (mesh == null) continue;

                    var shapeId = mesh.GetBlendShapeIndex(shape.ShapeName);
                    if (shapeId < 0) continue;

                    var key = new ShapeKeyTarget(renderer, shape.ShapeName);
                    var deleteTarget = MeshSectionTarget.ForShape(renderer, shape.ShapeName);
                    var value = shape.ChangeType == ShapeChangeType.Delete ? 100 : shape.Value;

                    if (shape.ChangeType != ShapeChangeType.Delete)
                    {
                        RegisterAction(key, new SetShapeKey(renderer, shape.ShapeName, value), changer);
                        RegisterAction(deleteTarget, HideMeshSection.Retain(deleteTarget), changer);

                        if (_blendshapeSyncMappings.TryGetValue((renderer, shape.ShapeName), out var bindings))
                        {
                            // Propagate the new value through any Blendshape Syncs we might have.
                            // Note that we don't propagate deletes; it's common to e.g. want to delete breasts from the
                            // base model while retaining outerwear that matches the breast size.
                            foreach (var binding in bindings)
                            {
                                var bindingKey = new ShapeKeyTarget(binding.Item1, binding.Item2);
                                var bindingRenderer = binding.Item1;

                                var bindingMesh = bindingRenderer.sharedMesh;
                                if (bindingMesh == null) continue;

                                var bindingShapeIndex = bindingMesh.GetBlendShapeIndex(binding.Item2);
                                if (bindingShapeIndex < 0) continue;

                                RegisterAction(bindingKey,
                                    new SetShapeKey(bindingRenderer, binding.Item2, value), changer);
                            }
                        }
                    }

                    if (shape.ChangeType == ShapeChangeType.Delete)
                    {
                        RegisterAction(deleteTarget,
                            new HideMeshSection(deleteTarget, new VertexFilterByShape(shape.ShapeName, threshold)),
                            changer);
                    }
                }
            }

            return shapeKeys;

            void RegisterAction(object key, IAction reactionAction, ModularAvatarShapeChanger changer)
            {
                if (!shapeKeys.TryGetValue(key, out var info))
                {
                    info = new AnimatedProperty(key);
                    shapeKeys[key] = info;
                }

                var action = ObjectRule(reactionAction, changer);
                action.Inverted = _computeContext.Observe(changer, c => c.Inverted);

                if (info.actionGroups.Count == 0)
                {
                    info.actionGroups.Add(action);
                }
                else if (!info.actionGroups[^1].TryMerge(action))
                {
                    info.actionGroups.Add(action);
                }
            }
        }

        private void FindMeshCutter(Dictionary<object, AnimatedProperty> objectGroups, GameObject root)
        {
            var deleters = _computeContext.GetComponentsInChildren<ModularAvatarMeshCutter>(root, true);

            foreach (var deleter in deleters)
            {
                if (deleter.Object == null) continue;

                var obj = _computeContext.Observe(deleter, c => c.Object.Clone());
                var renderer = _computeContext.GetComponent<SkinnedMeshRenderer>(obj.Get(deleter));
                if (renderer == null) continue;

                var mesh = _computeContext.Observe(renderer, r => r.sharedMesh);
                _computeContext.Observe(mesh);
                if (mesh == null) continue;

                var filterComponents = _computeContext.GetComponents<IMeshSelectorBehavior>(deleter.gameObject);

                var filterList = new List<IMeshSelector>();
                foreach (var component in filterComponents)
                {
                    if (VertexFilterRegistry.TryGetVertexFilter(component, _computeContext, out var filter))
                    {
                        // A successful lookup constructs a selector.
                        filterList.Add(filter!);
                    }
                }

                if (filterList.Count == 0) continue;

                IMeshSelector meshSelector;
                if (filterList.Count == 1)
                {
                    meshSelector = filterList[0];
                }
                else
                {
                    switch (_computeContext.Observe(deleter, d => d.MultiMode))
                    {
                        case MeshCutterMultiMode.VertexUnion:
                            meshSelector = new ORFilter(filterList);
                            break;

                        case MeshCutterMultiMode.VertexIntersection:
                        default:
                            meshSelector = new ANDFilter(filterList);
                            break;
                    }
                }
                meshSelector.Observe(_computeContext);

                var key = MeshSectionTarget.ForMask(renderer, meshSelector);

                if (!objectGroups.TryGetValue(key, out var group))
                {
                    group = new AnimatedProperty(key);
                    objectGroups[key] = group;
                }

                var action = ObjectRule(
                    new HideMeshSection(MeshSectionTarget.ForMask(renderer, meshSelector), meshSelector),
                    deleter, renderer.gameObject);
                action.Inverted = _computeContext.Observe(deleter, c => c.Inverted);

                if (group.actionGroups.Count == 0 || !group.actionGroups[^1].TryMerge(action))
                {
                    group.actionGroups.Add(action);
                }
            }
        }

        private void FindMaterialChangers(Dictionary<object, AnimatedProperty> objectGroups, GameObject root)
        {
            var changers = _computeContext.GetComponentsInChildren<IModularAvatarMaterialChanger>(root, true);
            var renderers = _computeContext.GetComponentsInChildren<Renderer>(root, true);
            var interestingRenderers = new HashSet<Renderer>();

            foreach (var changer in changers)
            {
                switch (changer)
                {
                    case ModularAvatarMaterialSetter setter: RegisterMaterialSetter(setter); break;
                    case ModularAvatarMaterialSwap swap: RegisterMaterialSwap(swap); break;
                }
            }

            ObserveMaterialSetters(changers.OfType<ModularAvatarMaterialSetter>());
            ObserveMaterialSwaps(changers.OfType<ModularAvatarMaterialSwap>());

            void ObserveMaterialSetters(IEnumerable<ModularAvatarMaterialSetter> setters)
            {
            }

            void ObserveMaterialSwaps(IEnumerable<ModularAvatarMaterialSwap> swaps)
            {
                foreach (var renderer in interestingRenderers)
                {
                    // Observe whether any of the renderer’s sharedMaterials have changed
                    var currentRegistry = ObjectRegistry.ActiveRegistry;

                    _computeContext.Observe(renderer, r => r.sharedMaterials, SequenceEqualByOriginalMaterial);

                    bool SequenceEqualByOriginalMaterial(Material[] ax, Material[] bx)
                    {
                        if (ax.Length != bx.Length) return false;

                        var activeRegistry = ObjectRegistry.ActiveRegistry;

                        for (var i = 0; i < ax.Length; i++)
                        {
                            Object a = ax[i];
                            Object b = bx[i];

                            a = currentRegistry?.GetReference(a, false)?.Object
                                ?? activeRegistry?.GetReference(a, false)?.Object
                                ?? a;
                            b = currentRegistry?.GetReference(b, false)?.Object
                                ?? activeRegistry?.GetReference(b, false)?.Object
                                ?? b;
                            if (a != b) return false;
                        }

                        return true;
                    }
                    
                    // Re-evaluate the context if the hierarchy changes. Note that this will force the above Observe
                    // to be re-evaluated as well.
                    _computeContext.ObservePath(renderer.transform);
                }
            }

            void RegisterMaterialSetter(ModularAvatarMaterialSetter setter)
            {
                if (setter.Objects == null) return;

                foreach (var obj in _computeContext.Observe(setter, c => c.Objects.Select(o => o.Clone()).ToList(),
                    Enumerable.SequenceEqual))
                {
                    var renderer = _computeContext.GetComponent<Renderer>(obj.Object.Get(setter));
                    if (renderer == null || obj.MaterialIndex < 0 || renderer.sharedMaterials.Length <= obj.MaterialIndex) continue;

                    RegisterAction(setter, renderer, obj.MaterialIndex, obj.Material);

                    interestingRenderers.Add(renderer);
                }
            }

            void RegisterMaterialSwap(ModularAvatarMaterialSwap swap)
            {
                if (swap.Swaps == null) return;

                var swapRoot = _computeContext.Observe(swap, c => c.Root.Get(swap));
                foreach (var obj in _computeContext.Observe(swap, c => c.Swaps.Select(o => o.Clone()).ToList(),
                    Enumerable.SequenceEqual))
                {
                    var objFrom =
                        obj.From ? ObjectRegistry.GetReference(obj.From)?.Object as Material ?? obj.From : null;

                    foreach (var renderer in renderers)
                    {
                        if (swapRoot != null && !renderer.transform.IsChildOf(swapRoot.transform)) continue;

                        interestingRenderers.Add(renderer);

                        var mats = renderer.sharedMaterials;
                        for (var i = 0; i < mats.Length; i++)
                        {
                            var m = mats[i];
                            var originalMaterial = ObjectRegistry.GetReference(m)?.Object as Material ?? m;
                            if (originalMaterial == objFrom)
                            {
                                RegisterAction(swap, renderer, i, obj.To);
                            }
                        }
                    }
                }
            }

            void RegisterAction(ReactiveComponent component, Renderer renderer, int index, Material? material)
            {
                var key = new MaterialSlotTarget(renderer, index);

                if (!objectGroups.TryGetValue(key, out var group))
                {
                    group = new AnimatedProperty(key);
                    objectGroups[key] = group;
                }

                var action = ObjectRule(new SetMaterial(renderer, index, material), component);
                action.Inverted = _computeContext.Observe(component, c => c.Inverted);

                if (group.actionGroups.Count == 0)
                    group.actionGroups.Add(action);
                else if (!group.actionGroups[^1].TryMerge(action)) group.actionGroups.Add(action);
            }
        }

        private void FindReactiveMoves(Dictionary<object, AnimatedProperty> objectGroups, GameObject root)
        {
            var moves = _computeContext.GetComponentsInChildren<ModularAvatarReactiveMove>(root, true);

            foreach (var move in moves)
            {
                var settings = _computeContext.Observe(move, c => (
                    ToMove: c.ToMove?.Clone(),
                    WhereTo: c.WhereTo?.Clone(),
                    c.FixToWorld,
                    c.SetsPosition,
                    c.SetsRotation,
                    c.SetsScale,
                    c.TransitionTime,
                    c.Inverted
                ));
                var toMove = settings.ToMove?.Get(move)?.transform;
                var whereTo = settings.WhereTo?.Get(move)?.transform;
                if (toMove == null) continue;
                if (!settings.SetsPosition && !settings.SetsRotation && !settings.SetsScale) continue;

                AddReactiveMove(objectGroups, move, toMove, whereTo,
                    settings.FixToWorld, settings.SetsPosition, settings.SetsRotation,
                    settings.SetsScale, settings.TransitionTime, settings.Inverted);
            }
        }

        private void AddReactiveMove(
            Dictionary<object, AnimatedProperty> objectGroups,
            ModularAvatarReactiveMove move,
            Transform toMove,
            Transform? whereTo,
            bool fixToWorld,
            bool setsPosition,
            bool setsRotation,
            bool setsScale,
            float transitionTime,
            bool inverted
        )
        {
            if (toMove == whereTo)
            {
                // Self-reference: Convert to fixed-to-world
                fixToWorld = true;
                whereTo = null;
            }

            if (setsPosition)
            {
                AddReactiveMoveChannel(objectGroups, move, toMove, whereTo, fixToWorld,
                    ReactiveMoveChannels.Position, transitionTime, inverted);
            }

            if (setsRotation)
            {
                AddReactiveMoveChannel(objectGroups, move, toMove, whereTo, fixToWorld,
                    ReactiveMoveChannels.Rotation, transitionTime, inverted);
            }

            if (setsScale)
            {
                AddReactiveMoveChannel(objectGroups, move, toMove, whereTo, fixToWorld,
                    ReactiveMoveChannels.Scale, transitionTime, inverted);
            }
        }

        private void AddReactiveMoveChannel(
            Dictionary<object, AnimatedProperty> objectGroups,
            ModularAvatarReactiveMove move,
            Transform toMove,
            Transform? whereTo,
            bool fixToWorld,
            ReactiveMoveChannels channel,
            float transitionTime,
            bool inverted
        )
        {
            var moveAction = new ReactiveMoveAction(toMove, whereTo, fixToWorld, channel, transitionTime);
            var action = ObjectRule(moveAction, move, toMove.gameObject);
            action.Inverted = inverted;

            if (!objectGroups.TryGetValue(moveAction.TargetKey, out var group))
            {
                group = new AnimatedProperty(moveAction.TargetKey);
                objectGroups[moveAction.TargetKey] = group;
            }

            if (group.actionGroups.Count == 0 || !group.actionGroups[^1].TryMerge(action))
            {
                group.actionGroups.Add(action);
            }
        }

        private void FindObjectToggles(Dictionary<object, AnimatedProperty> objectGroups, GameObject root)
        {
            var toggles = _computeContext.GetComponentsInChildren<ModularAvatarObjectToggle>(root, true);

            foreach (var toggle in toggles)
            {
                if (toggle.Objects == null) continue;

                foreach (var obj in _computeContext.Observe(toggle, c => c.Objects.Select(o => o.Clone()).ToList(),
                             Enumerable.SequenceEqual))
                {
                    var target = obj.Object.Get(toggle);
                    if (target == null) continue;

                    var key = new ObjectActiveTarget(target);

                    if (!objectGroups.TryGetValue(key, out var group))
                    {
                        group = new AnimatedProperty(key);
                        objectGroups[key] = group;
                    }

                    var action = ObjectRule(new DriveActiveState(target, obj.Active), toggle);
                    action.Inverted = _computeContext.Observe(toggle, c => c.Inverted);

                    if (group.actionGroups.Count == 0)
                        group.actionGroups.Add(action);
                    else if (!group.actionGroups[^1].TryMerge(action)) group.actionGroups.Add(action);
                }
            }
        }
    }
}
