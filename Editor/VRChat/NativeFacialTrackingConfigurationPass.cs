#nullable enable

#if MA_VRCSDK3_AVATARS_3_10_6_OR_NEWER
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using nadena.dev.modular_avatar.editor.ErrorReporting;
using nadena.dev.ndmf;
using nadena.dev.ndmf.vrchat;
using UnityEngine;
using static nadena.dev.modular_avatar.core.ModularAvatarNativeFT;
using static VRC.SDK3.Avatars.Components.VRCAvatarDescriptor;
using Converter = nadena.dev.modular_avatar.core.editor.NativeFacialTrackingConfigurationConverter;

namespace nadena.dev.modular_avatar.core.editor
{
    [RunsOnPlatforms(WellKnownPlatforms.VRChatAvatar30)]
    internal sealed class NativeFacialTrackingConfigurationPass : Pass<NativeFacialTrackingConfigurationPass>
    {
        internal const int MaxFaceTrackingMeshes = 16;

        internal sealed class MeshComposition
        {
            internal bool Contributed;
        }

        internal void TestExecute(ndmf.BuildContext context) => Execute(context);

        internal static bool IsUsableTrackingRenderer([NotNullWhen(true)] SkinnedMeshRenderer? renderer)
            => renderer != null && renderer.sharedMesh != null;

        protected override void Execute(ndmf.BuildContext context)
        {
            var descriptor = context.VRChatAvatarDescriptor();
            if (descriptor == null) return;

            var root = context.AvatarRootTransform;
            var bindings = root.GetComponentsInChildren<ModularAvatarNativeFT>(true)
                .Where(binding => binding.enabled)
                .ToArray();
            if (bindings.Length == 0) return;

            var clear = bindings.Any(binding => binding.ClearBaseConfiguration);
            var faceTrackingGaze = false;
            var bothGaze = false;
            foreach (var binding in bindings)
            {
                faceTrackingGaze |= binding.EyeGaze == EyeGazeOverride.FaceTracking;
                bothGaze |= binding.EyeGaze == EyeGazeOverride.Both;
            }

            if (faceTrackingGaze && bothGaze)
            {
                var conflicting = new List<Object>();
                foreach (var binding in bindings)
                {
                    if (binding.EyeGaze is EyeGazeOverride.FaceTracking or EyeGazeOverride.Both)
                        conflicting.Add(binding);
                }
                BuildReport.LogFatal("error.native_facial_tracking.eye_gaze_conflict", conflicting.ToArray());
                return;
            }

            if (clear)
            {
                descriptor.faceTrackingMeshes = new();
                descriptor.faceTrackingBlendshapesSetList = new();
                descriptor.faceTrackingParameterBehaviors = new();
            }

            var meshes = descriptor.faceTrackingMeshes ??= new();
            var sets = descriptor.faceTrackingBlendshapesSetList ??= new();
            var behaviors = descriptor.faceTrackingParameterBehaviors ??= new();
            HashSet<SkinnedMeshRenderer>? meshMembership = null;
            Dictionary<string, List<Object>>? setOwners = null;
            var contributes = false;
            foreach (var binding in bindings)
            {
                contributes |= Converter.HasOverrides(binding);

                foreach (var reference in binding.FaceTrackingMeshes)
                {
                    if (!Converter.TryResolveMeshReference(binding, reference, descriptor, out var renderer, out _)
                        || renderer == null) continue;

                    contributes = true;
                    if (meshMembership == null) context.GetState<MeshComposition>().Contributed = true;
                    meshMembership ??= new(meshes);
                    if (!meshMembership.Add(renderer)) continue;
                    meshes.Add(renderer);
                }

                foreach (var set in binding.BlendshapeSets)
                {
                    if (set == null) continue;
                    contributes = true;
                    if (setOwners == null)
                    {
                        setOwners = new();
                        foreach (var baseSet in sets)
                        {
                            if (baseSet != null) RecordSetOwner(setOwners, baseSet.setName, descriptor);
                        }
                    }
                    RecordSetOwner(setOwners, set.Name, binding);
                    sets.Add(Converter.ToNativeSet(set));
                }

                var parameterBehaviors = binding.ParameterBehaviors;
                for (var index = 0; index < parameterBehaviors.Count; index++)
                {
                    var behavior = parameterBehaviors[index];
                    if (behavior == null) continue;
                    contributes = true;
                    behaviors.Add(Converter.ToNativeBehavior(behavior, out var validInputCount));
                    if (validInputCount > Converter.MaxBehaviorInputs)
                        BuildReport.Log(ErrorSeverity.NonFatal, "error.native_facial_tracking.behavior_input_limit_exceeded",
                            index + 1, validInputCount, binding);
                }
            }

            if (setOwners != null)
            {
                foreach (var (name, owners) in setOwners)
                {
                    if (owners.Count < 2) continue;
                    var args = new List<object>(owners.Count + 1) { name };
                    foreach (var owner in owners)
                    {
                        if (!args.Contains(owner)) args.Add(owner);
                    }
                    BuildReport.Log(ErrorSeverity.NonFatal, "error.native_facial_tracking.duplicate_set_name", args.ToArray());
                }
            }

            if (!contributes) return;
            descriptor.enableFaceTracking = true;
            foreach (var binding in bindings)
                Converter.ApplyOverrides(descriptor, binding);
        }

        private static void RecordSetOwner(Dictionary<string, List<Object>> setOwners, string? name, Object owner)
        {
            name ??= "";
            if (!setOwners.TryGetValue(name, out var owners)) setOwners.Add(name, owners = new());
            owners.Add(owner);
        }
    }

    [RunsOnPlatforms(WellKnownPlatforms.VRChatAvatar30)]
    internal sealed class NativeFacialTrackingMeshDedupPass : Pass<NativeFacialTrackingMeshDedupPass>
    {
        internal void TestExecute(ndmf.BuildContext context) => Execute(context);

        protected override void Execute(ndmf.BuildContext context)
        {
            var descriptor = context.VRChatAvatarDescriptor();
            if (descriptor == null) return;

            var meshes = descriptor.faceTrackingMeshes;
            // Replacement may have destroyed the bindings that contributed these meshes.
            if (meshes == null || meshes.Count == 0 ||
                !context.GetState<NativeFacialTrackingConfigurationPass.MeshComposition>().Contributed) return;

            HashSet<SkinnedMeshRenderer>? seen = meshes.Count > 1 ? new() : null;
            var count = 0;
            for (var i = 0; i < meshes.Count; i++)
            {
                var renderer = meshes[i];
                if (!NativeFacialTrackingConfigurationPass.IsUsableTrackingRenderer(renderer)
                    || (seen != null && !seen.Add(renderer))) continue;
                if (count != i) meshes[count] = renderer;
                count++;
            }

            if (count < meshes.Count) meshes.RemoveRange(count, meshes.Count - count);
            if (count > NativeFacialTrackingConfigurationPass.MaxFaceTrackingMeshes)
                BuildReport.Log(ErrorSeverity.NonFatal, "error.native_facial_tracking.mesh_limit_exceeded", count, descriptor);
        }
    }
}
#endif
