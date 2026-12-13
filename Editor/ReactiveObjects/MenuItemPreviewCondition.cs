#nullable enable

using nadena.dev.ndmf.preview;
using UnityEngine;

#if MA_VRCSDK3_AVATARS
using System.Collections.Generic;
using nadena.dev.ndmf;
using VRC.SDK3.Avatars.Components;
using ValueType = VRC.SDK3.Avatars.ScriptableObjects.VRCExpressionParameters.ValueType;
#endif

namespace nadena.dev.modular_avatar.core.editor
{
    internal static class MenuItemPreviewCondition
    {
        /// <summary>
        /// Resolves a menu item's parameter name in the remapping scope of <paramref name="reference"/>
        /// and looks up its expression parameter declaration on the enclosing avatar.
        /// </summary>
        /// <returns>
        /// The raw default and type, or <see langword="null"/> if the name is blank, there is no
        /// enclosing avatar, the parameter is not declared, or the VRChat SDK is unavailable.
        /// </returns>
        internal static (float DefaultValue, ParameterSyncType Type)? GetAmbientParameter(
            ComputeContext context, GameObject reference, string name)
        {
#if MA_VRCSDK3_AVATARS
            if (string.IsNullOrWhiteSpace(name)) return null;

            var remaps = ParameterIntrospectionCache.GetParameterRemappingsAt(context, reference);
            if (remaps.TryGetValue((ParameterNamespace.Animator, name), out var remap))
                name = remap.ParameterName;

            context.ObservePath(reference.transform);
            var root = RuntimeUtil.FindAvatarInParents(reference.transform);
            return root != null ? GetAmbientParameterAtRoot(context, root.gameObject, name) : null;
#else
            return null;
#endif
        }

        /// <summary>
        /// Looks up an expression parameter declaration on the avatar root using an already-remapped name.
        /// </summary>
        /// <returns>The raw default and type, or <see langword="null"/> if the parameter is not declared.</returns>
        internal static (float DefaultValue, ParameterSyncType Type)? GetAmbientParameterAtRoot(
            ComputeContext context, GameObject root, string name)
        {
#if MA_VRCSDK3_AVATARS
            return AmbientParameters.Get(context, root).TryGetValue(name, out var parameter) ? parameter : null;
#else
            return null;
#endif
        }

#if MA_VRCSDK3_AVATARS
        private static readonly PropCache<GameObject, Dictionary<string, (float DefaultValue, ParameterSyncType Type)>>
            AmbientParameters = new("MenuItemAmbientParameters", CollectAmbientParameters);

        /// <summary>
        /// Builds the cached lookup from the Expression Parameters asset and MA Parameters declarations.
        /// An asset entry fixes the parameter type; a declared MA default can override its default value.
        /// </summary>
        private static Dictionary<string, (float DefaultValue, ParameterSyncType Type)> CollectAmbientParameters(
            ComputeContext context, GameObject root)
        {
            var parameters = new Dictionary<string, (float DefaultValue, ParameterSyncType Type)>();
            var descriptor = context.GetComponent<VRCAvatarDescriptor>(root);
            if (descriptor == null) return parameters;

            var asset = context.Observe(descriptor, d => d.expressionParameters);
            if (asset != null)
            {
                context.Observe(asset);
                if (asset.parameters != null)
                {
                    foreach (var parameter in asset.parameters)
                    {
                        var type = parameter.valueType switch
                        {
                            ValueType.Bool => ParameterSyncType.Bool,
                            ValueType.Int => ParameterSyncType.Int,
                            ValueType.Float => ParameterSyncType.Float,
                            _ => ParameterSyncType.NotSynced
                        };
                        parameters.TryAdd(parameter.name, (parameter.defaultValue, type));
                    }
                }
            }

            // Use only declarations: merged parameter introspection can inherit a menu item's default.
            var info = ParameterInfo.ForPreview(context);
            var configs = new Dictionary<string, ParameterConfig>();
            foreach (var provider in context.GetComponentsInChildren<ModularAvatarParameters>(root, true))
            {
                context.Observe(provider);
                var remaps = info.GetParameterRemappingsAt(provider, true);
                foreach (var config in provider.parameters)
                {
                    if (config.isPrefix || string.IsNullOrWhiteSpace(config.nameOrPrefix)) continue;
                    var name = remaps.TryGetValue((ParameterNamespace.Animator, config.nameOrPrefix), out var remap)
                        ? remap.ParameterName
                        : config.nameOrPrefix;
                    if (!configs.TryGetValue(name, out var merged))
                    {
                        configs.Add(name, config);
                        continue;
                    }

                    if (merged.syncType == ParameterSyncType.NotSynced) merged.syncType = config.syncType;
                    if (!merged.HasDefaultValue && config.HasDefaultValue)
                    {
                        merged.defaultValue = config.defaultValue;
                        merged.hasExplicitDefaultValue = config.hasExplicitDefaultValue;
                    }

                    configs[name] = merged;
                }
            }

            foreach (var (name, config) in configs)
            {
                if (config.syncType == ParameterSyncType.NotSynced) continue;
                if (parameters.TryGetValue(name, out var assetParameter))
                {
                    if (config.HasDefaultValue) parameters[name] = (config.defaultValue, assetParameter.Type);
                }
                else
                {
                    parameters.Add(name, (config.defaultValue, config.syncType));
                }
            }

            return parameters;
        }
#endif
    }
}
