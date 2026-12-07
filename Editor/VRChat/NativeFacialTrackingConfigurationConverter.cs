#nullable enable

#if MA_VRCSDK3_AVATARS_3_10_6_OR_NEWER
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using UnityEditor;
using UnityEngine;
using VRC.SDK3.Avatars.Components;
using VRC.SDKBase;
using static nadena.dev.modular_avatar.core.ModularAvatarNativeFT;

namespace nadena.dev.modular_avatar.core.editor
{
    internal static class NativeFacialTrackingConfigurationConverter
    {
        internal const string VoiceInputName = "Voice";
        internal const int MaxBehaviorInputs = 32;

        internal static readonly string[] TrackingKeyNames = CreateTrackingKeyNames();
        internal static readonly string[] VisemeNames = CreateVisemeNames();
        internal static readonly string[] MappingInputNames = CreateMappingInputNames();
        internal static readonly string[] BehaviorInputNames = CreateBehaviorInputNames();

        private static readonly Dictionary<string, int> TrackingKeyIndices = CreateIndices(TrackingKeyNames);
        private static readonly Dictionary<string, int> VisemeIndices = CreateIndices(VisemeNames);

        internal static bool HasOverrides(ModularAvatarNativeFT? source)
        {
            return source != null && (source.MoveLipSyncToViseme
                                      || source.EyeGaze != EyeGazeOverride.Unset
                                      || source.UseAllTrackingKeys
                                      || source.VisemeDampen != VisemeDampenOverride.Unset);
        }

        internal static VRCAvatarDescriptor.FaceTrackingBlendshapesSet ToNativeSet(BlendshapeSet? source)
        {
            var trackingNames = new string[TrackingKeyNames.Length];
            var trackingMultipliers = CreateDefaultMultipliers(TrackingKeyNames.Length);
            var visemeNames = new string[VisemeNames.Length];
            var visemeMultipliers = CreateDefaultMultipliers(VisemeNames.Length);

            if (source != null)
            {
                foreach (var mapping in source.Mappings)
                {
                    if (mapping == null || (string.IsNullOrEmpty(mapping.BlendshapeName) && mapping.Multiplier == 1))
                        continue;

                    var inputName = mapping.InputName ?? "";
                    if (TrackingKeyIndices.TryGetValue(inputName, out var trackingIndex))
                        CopyMappingToNative(mapping, trackingNames, trackingMultipliers, trackingIndex);
                    else if (VisemeIndices.TryGetValue(inputName, out var visemeIndex))
                        CopyMappingToNative(mapping, visemeNames, visemeMultipliers, visemeIndex);
                }
            }

            return new VRCAvatarDescriptor.FaceTrackingBlendshapesSet
            {
                setName = source?.Name ?? "",
                setWeight = source?.DefaultWeight ?? 1,
                faceTrackingBlendshapeNames = trackingNames,
                faceTrackingBlendshapeMultipliers = trackingMultipliers,
                visemeBlendshapeNames = visemeNames,
                visemeBlendshapeMultipliers = visemeMultipliers,
            };
        }

        private static BlendshapeSet FromNativeSet(VRCAvatarDescriptor.FaceTrackingBlendshapesSet source)
        {
            var mappings = new List<BlendshapeMapping?>(MappingInputNames.Length);
            AddImportedMappings(mappings, source.faceTrackingBlendshapeNames,
                source.faceTrackingBlendshapeMultipliers, TrackingKeyNames);
            AddImportedMappings(mappings, source.visemeBlendshapeNames,
                source.visemeBlendshapeMultipliers, VisemeNames);
            return new BlendshapeSet
            {
                Name = source.setName ?? "",
                DefaultWeight = source.setWeight,
                Mappings = mappings,
            };
        }

        internal static VRCAvatarDescriptor.FaceTrackingParameterBehavior ToNativeBehavior(ParameterBehavior? source,
            out int validInputCount)
        {
            var combine = ToNativeCombine(source?.Combine ?? BehaviorCombine.Max);
            var custom = combine == VRCAvatarDescriptor.ParameterBehaviorCombineMode.Custom;
            validInputCount = 0;
            var keys = new List<int>();
            var names = new List<string>();
            var inverted = new List<bool>();
            foreach (var input in source?.Inputs ?? Empty<BehaviorInput?>())
            {
                if (input == null || !TryGetNativeInput(input.InputName, out var key, out var name)) continue;
                // Custom expressions read named keys directly; keep their dormant input rows intact.
                if (!custom && ++validInputCount > MaxBehaviorInputs) continue;

                keys.Add(key);
                names.Add(name);
                inverted.Add(input.Invert);
            }

            return new VRCAvatarDescriptor.FaceTrackingParameterBehavior
            {
                targetMode = ToNativeTarget(source?.Target ?? BehaviorTarget.ForwardToAnimator),
                outputParameterName = source?.AnimatorParameter ?? "",
                targetBlendSetName = source?.TargetBlendshapeSet ?? "",
                targetBlendshapeName = source?.TargetBlendshape ?? "",
                weightBlendSetName = source?.WeightBlendshapeSet ?? "",
                inputTrackingKeys = keys.ToArray(),
                inputTrackingKeyNames = names.ToArray(),
                inputInverted = inverted.ToArray(),
                combineMode = combine,
                customExpression = source?.Expression ?? "",
            };
        }

        internal static ParameterBehavior FromNativeBehavior(VRCAvatarDescriptor.FaceTrackingParameterBehavior? source)
        {
            var result = new ParameterBehavior();
            if (source == null) return result;

            result.Target = FromNativeTarget(source.targetMode);
            result.AnimatorParameter = source.outputParameterName ?? "";
            result.TargetBlendshapeSet = source.targetBlendSetName ?? "";
            result.TargetBlendshape = source.targetBlendshapeName ?? "";
            result.WeightBlendshapeSet = source.weightBlendSetName ?? "";
            result.Combine = FromNativeCombine(source.combineMode);
            result.Expression = source.customExpression ?? "";

            var keys = source.inputTrackingKeys;
            if (keys == null) return result;

            for (var i = 0; i < keys.Length; i++)
            {
                if (!TryGetAuthoredInput(keys[i], out var name)) continue;
                result.Inputs.Add(new BehaviorInput
                {
                    InputName = name,
                    Invert = IsNativeInputInverted(source, i),
                });
            }

            return result;
        }

        private static bool IsNativeInputInverted(VRCAvatarDescriptor.FaceTrackingParameterBehavior source, int index)
        {
            var inverted = source.inputInverted;
            return inverted != null && index < inverted.Length && inverted[index];
        }

        internal static void ApplyOverrides(VRCAvatarDescriptor? destination,
            ModularAvatarNativeFT? source)
        {
            if (destination == null || source == null) return;

            if (source.MoveLipSyncToViseme)
            {
                destination.lipSync = VRC_AvatarDescriptor.LipSyncStyle.VisemeBlendShapeFaceTracking;
            }

            if (source.EyeGaze != EyeGazeOverride.Unset)
            {
                destination.enableEyeLook = true;
                destination.customEyeLookSettings.eyeGazeMode = source.EyeGaze == EyeGazeOverride.FaceTracking
                    ? VRCAvatarDescriptor.CustomEyeLookSettings.EyeGazeMode.FaceTracking
                    : VRCAvatarDescriptor.CustomEyeLookSettings.EyeGazeMode.Both;
            }

            if (source.UseAllTrackingKeys) destination.useAllTrackingKeys = true;

            if (source.VisemeDampen != VisemeDampenOverride.Unset)
            {
                destination.visemeDampenMode = source.VisemeDampen switch
                {
                    VisemeDampenOverride.None => VRCAvatarDescriptor.VisemeDampenMode.None,
                    VisemeDampenOverride.DampenVisemes => VRCAvatarDescriptor.VisemeDampenMode.DampenVisemes,
                    VisemeDampenOverride.DampenTracking => VRCAvatarDescriptor.VisemeDampenMode.DampenTracking,
                    _ => destination.visemeDampenMode,
                };
                destination.visemeDampenAmount = Mathf.Clamp01(source.VisemeDampenAmount);
            }
        }

        internal static bool ImportFromDescriptor(VRCAvatarDescriptor? source,
            ModularAvatarNativeFT? destination, out string? error, string? undoName = null)
        {
            error = null;
            if (source == null || destination == null) return false;

            if (!TryCreateMeshReferences(source, out var meshes, out error)) return false;

            var sourceSets = source.faceTrackingBlendshapesSetList;
            var sets = new List<BlendshapeSet?>(sourceSets?.Count ?? 0);
            foreach (var set in sourceSets ?? Empty<VRCAvatarDescriptor.FaceTrackingBlendshapesSet>())
            {
                if (set != null) sets.Add(FromNativeSet(set));
            }

            var sourceBehaviors = source.faceTrackingParameterBehaviors;
            var behaviors = new List<ParameterBehavior?>(sourceBehaviors?.Count ?? 0);
            foreach (var behavior in sourceBehaviors ?? Empty<VRCAvatarDescriptor.FaceTrackingParameterBehavior>())
            {
                if (behavior != null) behaviors.Add(FromNativeBehavior(behavior));
            }

            var eyeGaze = EyeGazeOverride.Unset;
            if (source.enableEyeLook)
            {
                eyeGaze = source.customEyeLookSettings.eyeGazeMode switch
                {
                    VRCAvatarDescriptor.CustomEyeLookSettings.EyeGazeMode.FaceTracking => EyeGazeOverride.FaceTracking,
                    VRCAvatarDescriptor.CustomEyeLookSettings.EyeGazeMode.Both => EyeGazeOverride.Both,
                    _ => EyeGazeOverride.Unset,
                };
            }

            var nativeVisemeLipSync = source.lipSync == VRC_AvatarDescriptor.LipSyncStyle.VisemeBlendShapeFaceTracking;
            var dampeningActive = source.enableFaceTracking && source.useAllTrackingKeys && nativeVisemeLipSync;
            var visemeDampen = FromNativeDampen(source.visemeDampenMode, dampeningActive);

            // The old managed-reference registry is needed for Undo on prefab instances.
            if (undoName != null) Undo.RegisterCompleteObjectUndo(destination, undoName);
            destination.FaceTrackingMeshes = meshes;
            destination.BlendshapeSets = sets;
            destination.ParameterBehaviors = behaviors;
            destination.MoveLipSyncToViseme = nativeVisemeLipSync;
            destination.EyeGaze = eyeGaze;
            destination.UseAllTrackingKeys = source.useAllTrackingKeys;
            destination.VisemeDampen = visemeDampen;
            destination.VisemeDampenAmount = visemeDampen == VisemeDampenOverride.Unset ? 0 : source.visemeDampenAmount;
            return true;
        }

        internal static bool ExportToDescriptor(ModularAvatarNativeFT? source,
            VRCAvatarDescriptor? destination, out string? error, out int overLimitInputCount)
        {
            error = null;
            overLimitInputCount = 0;
            if (source == null || destination == null) return false;

            // Size for the supported configuration without discarding valid overflow.
            var references = source.FaceTrackingMeshes;
            var meshes = new List<SkinnedMeshRenderer>(
                Math.Min(references.Count, NativeFacialTrackingConfigurationPass.MaxFaceTrackingMeshes));
            HashSet<SkinnedMeshRenderer>? seenMeshes = references.Count > 1 ? new() : null;
            foreach (var reference in references)
            {
                if (!TryResolveMeshReference(source, reference, destination, out var mesh, out error)) return false;
                if (NativeFacialTrackingConfigurationPass.IsUsableTrackingRenderer(mesh)
                    && (seenMeshes == null || seenMeshes.Add(mesh))) meshes.Add(mesh);
            }

            var behaviors = new List<VRCAvatarDescriptor.FaceTrackingParameterBehavior>();
            foreach (var behavior in source.ParameterBehaviors)
            {
                if (behavior == null) continue;
                var native = ToNativeBehavior(behavior, out var inputCount);
                if (inputCount > MaxBehaviorInputs)
                {
                    overLimitInputCount = inputCount;
                    return false;
                }
                behaviors.Add(native);
            }

            var sets = new List<VRCAvatarDescriptor.FaceTrackingBlendshapesSet>();
            foreach (var set in source.BlendshapeSets)
            {
                if (set != null) sets.Add(ToNativeSet(set));
            }

            destination.faceTrackingMeshes = meshes;
            destination.faceTrackingBlendshapesSetList = sets;
            destination.faceTrackingParameterBehaviors = behaviors;
            ApplyOverrides(destination, source);
            if (meshes.Count != 0 || sets.Count != 0 || behaviors.Count != 0 || HasOverrides(source))
            {
                destination.enableFaceTracking = true;
            }
            return true;
        }

        private static bool TryCreateMeshReferences(VRCAvatarDescriptor source,
            out List<AvatarObjectReference?> references, out string? error)
        {
            references = new List<AvatarObjectReference?>(source.faceTrackingMeshes?.Count ?? 0);
            error = null;

            foreach (var renderer in source.faceTrackingMeshes ?? Empty<SkinnedMeshRenderer>())
            {
                if (renderer == null) continue;
                var target = renderer.gameObject;
                if (!IsInAvatar(source, target) || target.GetComponent<SkinnedMeshRenderer>() != renderer)
                {
                    error = renderer.name;
                    return false;
                }

                var reference = new AvatarObjectReference(target);
                if (string.IsNullOrEmpty(reference.referencePath))
                {
                    error = renderer.name;
                    return false;
                }
                references.Add(reference);
            }
            return true;
        }

        internal static bool TryResolveMeshReference(ModularAvatarNativeFT source,
            AvatarObjectReference? reference, VRCAvatarDescriptor? avatar, out SkinnedMeshRenderer? renderer,
            out string? error)
        {
            renderer = null;
            error = null;
            if (reference == null) return true;
            if (string.IsNullOrEmpty(reference.referencePath) && reference.targetObject == null) return true;

            var target = reference.Get(source);
            if (target == null || !IsInAvatar(avatar, target))
            {
                error = reference.targetObject != null ? reference.targetObject.name : reference.referencePath;
                return false;
            }

            renderer = target.GetComponent<SkinnedMeshRenderer>();
            if (renderer == null)
            {
                error = target.name;
                return false;
            }
            return true;
        }

        private static void CopyMappingToNative(BlendshapeMapping mapping, string[] names, float[] multipliers, int index)
        {
            var name = mapping.BlendshapeName ?? "";
            // Unnamed settings should not override a named mapping for the same input.
            if (name.Length == 0 && !string.IsNullOrEmpty(names[index])) return;
            names[index] = name;
            multipliers[index] = mapping.Multiplier;
        }

        private static void AddImportedMappings(List<BlendshapeMapping?> destination,
            string?[]? names, float[]? multipliers, string[] catalog)
        {
            for (var i = 0; i < catalog.Length; i++)
            {
                destination.Add(new BlendshapeMapping
                {
                    InputName = catalog[i],
                    BlendshapeName = names != null && i < names.Length ? names[i] ?? "" : "",
                    Multiplier = multipliers != null && i < multipliers.Length ? multipliers[i] : 1,
                });
            }
        }

        private static bool TryGetNativeInput(string? inputName, out int key,
            [NotNullWhen(true)] out string? canonicalName)
        {
            if (inputName == VoiceInputName)
            {
                key = (int)VRCAvatarDescriptor.FaceTrackingKey.Max;
                canonicalName = VoiceInputName;
                return true;
            }
            if (TrackingKeyIndices.TryGetValue(inputName ?? "", out key))
            {
                canonicalName = TrackingKeyNames[key];
                return true;
            }
            if (VisemeIndices.TryGetValue(inputName ?? "", out var visemeIndex))
            {
                key = VRCAvatarDescriptor.FaceTrackingVisemeInputStart + visemeIndex;
                canonicalName = VisemeNames[visemeIndex];
                return true;
            }

            key = 0;
            canonicalName = null;
            return false;
        }

        private static bool TryGetAuthoredInput(int key, [NotNullWhen(true)] out string? name)
        {
            if (key == (int)VRCAvatarDescriptor.FaceTrackingKey.Max)
            {
                name = VoiceInputName;
                return true;
            }
            if (key >= 0 && key < TrackingKeyNames.Length)
            {
                name = TrackingKeyNames[key];
                return true;
            }

            var visemeIndex = key - VRCAvatarDescriptor.FaceTrackingVisemeInputStart;
            if (visemeIndex >= 0 && visemeIndex < VisemeNames.Length)
            {
                name = VisemeNames[visemeIndex];
                return true;
            }

            name = null;
            return false;
        }

        private static VRCAvatarDescriptor.ParameterBehaviorTargetMode ToNativeTarget(BehaviorTarget target)
        {
            return target switch
            {
                BehaviorTarget.ApplyBlendSetWeight => VRCAvatarDescriptor.ParameterBehaviorTargetMode.ApplyBlendSetWeight,
                BehaviorTarget.ApplyToBlendshape => VRCAvatarDescriptor.ParameterBehaviorTargetMode.ApplyToBlendshape,
                BehaviorTarget.LimitBlendshapeMax => VRCAvatarDescriptor.ParameterBehaviorTargetMode.LimitBlendshapeMax,
                BehaviorTarget.LimitBlendshapeMin => VRCAvatarDescriptor.ParameterBehaviorTargetMode.LimitBlendshapeMin,
                _ => VRCAvatarDescriptor.ParameterBehaviorTargetMode.ForwardToAnimator,
            };
        }

        private static BehaviorTarget FromNativeTarget(VRCAvatarDescriptor.ParameterBehaviorTargetMode target)
        {
            return target switch
            {
                VRCAvatarDescriptor.ParameterBehaviorTargetMode.ApplyBlendSetWeight => BehaviorTarget.ApplyBlendSetWeight,
                VRCAvatarDescriptor.ParameterBehaviorTargetMode.ApplyToBlendshape => BehaviorTarget.ApplyToBlendshape,
                VRCAvatarDescriptor.ParameterBehaviorTargetMode.LimitBlendshapeMax => BehaviorTarget.LimitBlendshapeMax,
                VRCAvatarDescriptor.ParameterBehaviorTargetMode.LimitBlendshapeMin => BehaviorTarget.LimitBlendshapeMin,
                _ => BehaviorTarget.ForwardToAnimator,
            };
        }

        private static VRCAvatarDescriptor.ParameterBehaviorCombineMode ToNativeCombine(BehaviorCombine combine)
        {
            return combine switch
            {
                BehaviorCombine.Min => VRCAvatarDescriptor.ParameterBehaviorCombineMode.Min,
                BehaviorCombine.Add => VRCAvatarDescriptor.ParameterBehaviorCombineMode.Add,
                BehaviorCombine.Multiply => VRCAvatarDescriptor.ParameterBehaviorCombineMode.Multiply,
                BehaviorCombine.Custom => VRCAvatarDescriptor.ParameterBehaviorCombineMode.Custom,
                _ => VRCAvatarDescriptor.ParameterBehaviorCombineMode.Max,
            };
        }

        private static BehaviorCombine FromNativeCombine(VRCAvatarDescriptor.ParameterBehaviorCombineMode combine)
        {
            return combine switch
            {
                VRCAvatarDescriptor.ParameterBehaviorCombineMode.Min => BehaviorCombine.Min,
                VRCAvatarDescriptor.ParameterBehaviorCombineMode.Add => BehaviorCombine.Add,
                VRCAvatarDescriptor.ParameterBehaviorCombineMode.Multiply => BehaviorCombine.Multiply,
                VRCAvatarDescriptor.ParameterBehaviorCombineMode.Custom => BehaviorCombine.Custom,
                _ => BehaviorCombine.Max,
            };
        }

        private static VisemeDampenOverride FromNativeDampen(VRCAvatarDescriptor.VisemeDampenMode mode,
            bool dampeningActive)
        {
            return mode switch
            {
                VRCAvatarDescriptor.VisemeDampenMode.None when dampeningActive => VisemeDampenOverride.None,
                VRCAvatarDescriptor.VisemeDampenMode.DampenVisemes => VisemeDampenOverride.DampenVisemes,
                VRCAvatarDescriptor.VisemeDampenMode.DampenTracking => VisemeDampenOverride.DampenTracking,
                _ => VisemeDampenOverride.Unset,
            };
        }

        private static string[] CreateTrackingKeyNames()
        {
            var names = new string[(int)VRCAvatarDescriptor.FaceTrackingKey.Max];
            for (var i = 0; i < names.Length; i++) names[i] = ((VRCAvatarDescriptor.FaceTrackingKey)i).ToString();
            return names;
        }

        private static string[] CreateVisemeNames()
        {
            var names = new string[(int)VRC_AvatarDescriptor.Viseme.Count];
            for (var i = 0; i < names.Length; i++)
            {
                names[i] = VRCAvatarDescriptor.GetFaceTrackingVisemeInputName((VRCAvatarDescriptor.Viseme)i);
            }
            return names;
        }

        private static string[] CreateMappingInputNames()
        {
            var names = new string[TrackingKeyNames.Length + VisemeNames.Length];
            Array.Copy(TrackingKeyNames, names, TrackingKeyNames.Length);
            Array.Copy(VisemeNames, 0, names, TrackingKeyNames.Length, VisemeNames.Length);
            return names;
        }

        private static string[] CreateBehaviorInputNames()
        {
            var names = new string[TrackingKeyNames.Length + VisemeNames.Length + 1];
            Array.Copy(TrackingKeyNames, names, TrackingKeyNames.Length);
            Array.Copy(VisemeNames, 0, names, TrackingKeyNames.Length, VisemeNames.Length);
            names[^1] = VoiceInputName;
            return names;
        }

        private static Dictionary<string, int> CreateIndices(string[] names)
        {
            var indices = new Dictionary<string, int>(names.Length, StringComparer.Ordinal);
            for (var i = 0; i < names.Length; i++) indices[names[i]] = i;
            return indices;
        }

        private static float[] CreateDefaultMultipliers(int count)
        {
            var multipliers = new float[count];
            for (var i = 0; i < multipliers.Length; i++) multipliers[i] = 1;
            return multipliers;
        }

        private static bool IsInAvatar(VRCAvatarDescriptor? avatar, GameObject? target)
        {
            return avatar != null && target != null
                                  && (target == avatar.gameObject || target.transform.IsChildOf(avatar.transform));
        }

        private static IEnumerable<T> Empty<T>()
        {
            return Array.Empty<T>();
        }
    }
}
#endif
