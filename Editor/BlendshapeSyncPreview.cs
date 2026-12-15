#if MA_VRCSDK3_AVATARS

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading.Tasks;
using nadena.dev.ndmf.preview;
using UnityEditor.Graphs;
using UnityEngine;

namespace nadena.dev.modular_avatar.core.editor
{
    internal class BlendshapeSyncPreview : IRenderFilter
    {
        
        static TogglablePreviewNode EnableNode = TogglablePreviewNode.Create(
            () => "Blendshape Sync",
            qualifiedName: "nadena.dev.modular-avatar/BlendshapeSyncPreview",
            true
        );
        
        public IEnumerable<TogglablePreviewNode> GetPreviewControlNodes()
        {
            yield return EnableNode;
        }

        public bool IsEnabled(ComputeContext context)
        {
            return context.Observe(EnableNode.IsEnabled);
        }

        struct RenderGroupBinding : IEquatable<RenderGroupBinding>
        {
            public SkinnedMeshRenderer originalSourceRenderer;
            public string sourceBlendshape, targetBlendshape;
            public ModularAvatarBlendshapeSync.RemapCurve remapCurve;

            public bool Equals(RenderGroupBinding other)
            {
                return Equals(originalSourceRenderer, other.originalSourceRenderer) && sourceBlendshape == other.sourceBlendshape && targetBlendshape == other.targetBlendshape && Equals(remapCurve, other.remapCurve);
            }

            public override bool Equals(object obj)
            {
                return obj is RenderGroupBinding other && Equals(other);
            }

            public override int GetHashCode()
            {
                return HashCode.Combine(originalSourceRenderer, sourceBlendshape, targetBlendshape, remapCurve);
            }
        }
        
        public ImmutableList<RenderGroup> GetTargetGroups(ComputeContext context)
        {
            // Group at the avatar level, and resolve bindings eagerly so we know what other renderers we
            // need to be watching.
            
            return context.GetAvatarRoots()
                .Select(avatar =>
                {
                    HashSet<SkinnedMeshRenderer> interestingRenderers = new();
                    Dictionary<SkinnedMeshRenderer, List<RenderGroupBinding>> groups = new();

                    foreach (var sync in avatar.GetComponentsInChildren<ModularAvatarBlendshapeSync>(false))
                    {
                        var syncHostRenderer = sync.GetComponent<SkinnedMeshRenderer>();
                        if (syncHostRenderer == null) continue;
                        
                        List<RenderGroupBinding> bindings = new();
                        foreach (var binding in context.Observe(sync, sync => sync.Bindings.ToArray(), (a, b) => a.SequenceEqual(b)))
                        {
                            var sourceRenderer = binding.ReferenceMesh?.Get(sync);
                            if (sourceRenderer == null) continue; // TODO - ComputeContext handling for nonexistent path lookup

                            context.ObservePath(sourceRenderer.transform);
                            var sourceSmr = context.GetComponent<SkinnedMeshRenderer>(sourceRenderer);
                            if (sourceSmr == null) continue;
                            
                            bindings.Add(new RenderGroupBinding()
                            {
                                originalSourceRenderer = sourceSmr,
                                sourceBlendshape = binding.Blendshape,
                                targetBlendshape = string.IsNullOrEmpty(binding.LocalBlendshape) ? binding.Blendshape : binding.LocalBlendshape,
                                remapCurve = new(binding.RemapCurve)
                            });

                            interestingRenderers.Add(sourceSmr);
                            interestingRenderers.Add(syncHostRenderer);
                        }

                        groups[syncHostRenderer] = bindings;
                    }

                    return RenderGroup.For(interestingRenderers).WithData(groups, (a, b) =>
                    {
                        if (a.Count != b.Count) return false;
                        return a.All(kvp => b.TryGetValue(kvp.Key, out var bVal) && kvp.Value.SequenceEqual(bVal));
                    });
                })
                .ToImmutableList();
        }
        
        public Task<IRenderFilterNode> Instantiate(RenderGroup group, IEnumerable<(Renderer, Renderer)> proxyPairs, ComputeContext context)
        {
            var node = new Node(group);
            return node.Refresh(proxyPairs, context, RenderAspects.Everything);
        }

        private class Node : IRenderFilterNode
        {
            public RenderAspects WhatChanged => RenderAspects.Shapes;

            private Dictionary<SkinnedMeshRenderer, List<RenderGroupBinding>> inputBindings;
            private Dictionary<SkinnedMeshRenderer, List<ModularAvatarBlendshapeSync.EditorBlendshapeBinding>> _mappings = new();
            
            public Node(RenderGroup group)
            {
                inputBindings = group.GetData<Dictionary<SkinnedMeshRenderer, List<RenderGroupBinding>>>();
            }
            
            public Task<IRenderFilterNode> Refresh(IEnumerable<(Renderer, Renderer)> proxyPairs, ComputeContext context, RenderAspects updatedAspects)
            {
                Dictionary<SkinnedMeshRenderer, List<ModularAvatarBlendshapeSync.EditorBlendshapeBinding>> mappings = new();
                Dictionary<SkinnedMeshRenderer, SkinnedMeshRenderer> origToProxy = proxyPairs
                    .Select(kvp => (kvp.Item1 as SkinnedMeshRenderer, kvp.Item2 as SkinnedMeshRenderer))
                    .Where(kvp => kvp.Item1 != null && kvp.Item2 != null)
                    .ToDictionary(kvp => kvp.Item1, kvp => kvp.Item2);
                
                foreach (var kvp in inputBindings)
                {
                    if (!origToProxy.TryGetValue(kvp.Key, out var targetProxy)) continue;
                    if (targetProxy.sharedMesh == null) continue;

                    List<ModularAvatarBlendshapeSync.EditorBlendshapeBinding> meshMappings = new();

                    foreach (var binding in kvp.Value)
                    {
                        if (!origToProxy.TryGetValue(binding.originalSourceRenderer, out var sourceProxy)) continue;
                        if (sourceProxy.sharedMesh == null) continue;
                        
                        var sourceIndex = binding.originalSourceRenderer.sharedMesh.GetBlendShapeIndex(binding.sourceBlendshape);
                        if (sourceIndex < 0) continue;
                        
                        var targetIndex = targetProxy.sharedMesh.GetBlendShapeIndex(binding.targetBlendshape);
                        if (targetIndex < 0) continue;
                        
                        meshMappings.Add(new()
                        {
                            SourceMesh = sourceProxy,
                            BindingIndex = -1,
                            LocalBlendshapeIndex = targetIndex,
                            RemapCurve = binding.remapCurve,
                            SourceBlendshapeIndex = sourceIndex
                        });
                    }
                    
                    mappings.Add(targetProxy, meshMappings);
                }

                this._mappings = mappings;
                
                return Task.FromResult<IRenderFilterNode>(this);
            }

            public void OnFrame(Renderer original, Renderer proxy)
            {
                if (proxy is not SkinnedMeshRenderer localRenderer) return;
                if (!_mappings.TryGetValue(localRenderer, out var mappings)) return;
                var mesh = localRenderer.sharedMesh;
                if (mesh == null) return;
                
                foreach (var mapping in mappings)
                {
                    mapping.Apply(localRenderer);
                }
            }
        }
    }
}

#endif