#region

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using nadena.dev.modular_avatar.core.editor.plugin;
using nadena.dev.ndmf;
using nadena.dev.ndmf.preview;
using UnityEngine;
#endregion

namespace nadena.dev.modular_avatar.core.editor
{
    [ParameterProviderFor(typeof(ModularAvatarMenuItem))]
    internal class MAMenuItemIntrospection : IParameterProvider
    {
        private readonly ModularAvatarMenuItem _component;

        public MAMenuItemIntrospection(ModularAvatarMenuItem menuItem)
        {
            _component = menuItem;
        }

        public IEnumerable<ProvidedParameter> GetSuppliedParameters(ndmf.BuildContext context = null)
        {
            var control = _component.Control;
            if (control == null ||
                !GetMenuParameters(ComputeContext.NullContext).TryGetValue(_component, out var parameter)) yield break;

            var hidden = false;
            var name = control.parameter?.name;
            if (string.IsNullOrWhiteSpace(name))
            {
                name = GeneratedName(_component);
                hidden = true;
            }

            yield return new ProvidedParameter(name, ParameterNamespace.Animator, _component, PluginDefinition.Instance,
                parameter.Type)
            {
                ExpandTypeOnConflict = true,
                WantSynced = _component.isSynced && !parameter.IsDeclared,
                IsHidden = hidden,
                DefaultValue = !_component.automaticValue && _component.isDefault ? control.value : null,
                NumericBitWidth = parameter.Width,
                IsAnimatorOnly = parameter.IsDeclared
            };
        }

        private static readonly PropCache<GameObject, Dictionary<ModularAvatarMenuItem,
            (AnimatorControllerParameterType Type, int? Width, bool IsDeclared)>> MenuParameters =
            new("MAMenuItemIntrospection", CollectMenuParameters);

        public void ObserveDependencies(ComputeContext context) => GetMenuParameters(context);

        private Dictionary<ModularAvatarMenuItem, (AnimatorControllerParameterType Type, int? Width, bool IsDeclared)>
            GetMenuParameters(ComputeContext context)
        {
            context.ObservePath(_component.transform);
            var avatar = RuntimeUtil.FindAvatarInParents(_component.transform);
            return MenuParameters.Get(context, avatar != null ? avatar.gameObject : _component.transform.root.gameObject);
        }

        private static Dictionary<ModularAvatarMenuItem, (AnimatorControllerParameterType Type, int? Width, bool IsDeclared)>
            CollectMenuParameters(ComputeContext context, GameObject root)
        {
            var info = ParameterInfo.ForPreview(context);
            var groups = new Dictionary<string, List<ModularAvatarMenuItem>>();
            foreach (var item in context.GetComponentsInChildren<ModularAvatarMenuItem>(root, true))
            {
                context.Observe(item);
                if (item.Control == null) continue;

                var excluded = false;
                for (var parent = item.transform; parent != root.transform; parent = parent.parent)
                {
                    if (!context.Observe(parent.gameObject, obj => obj.CompareTag("EditorOnly"))) continue;
                    excluded = true;
                    break;
                }
                if (excluded) continue;

                var name = item.Control.parameter?.name;
                if (string.IsNullOrWhiteSpace(name))
                    context.GetComponentsInChildren<ReactiveComponent>(item.gameObject, true);
                if (!ParameterAssignerPass.ShouldAssignParametersToMami(item)) continue;

                if (string.IsNullOrWhiteSpace(name))
                {
                    // Unnamed items have independent generated parameters, even when object names match.
                    name = GeneratedName(item);
                }
                else if (info.GetParameterRemappingsAt(item.gameObject)
                         .TryGetValue((ParameterNamespace.Animator, name), out var mapping))
                {
                    name = mapping.ParameterName;
                }

                if (!groups.TryGetValue(name, out var group)) groups.Add(name, group = new());
                group.Add(item);
            }

            var result = new Dictionary<ModularAvatarMenuItem, (AnimatorControllerParameterType, int?, bool)>();
            foreach (var (name, items) in groups)
            {
                var declaration = MenuItemPreviewCondition.GetAmbientParameterAtRoot(context, root, name);
                if (declaration.HasValue)
                {
                    var type = declaration.Value.Type switch
                    {
                        ParameterSyncType.Bool => AnimatorControllerParameterType.Bool,
                        ParameterSyncType.Int => AnimatorControllerParameterType.Int,
                        _ => AnimatorControllerParameterType.Float
                    };
                    // The declaring provider owns the width and sync settings, not the menu.
                    foreach (var item in items) result.Add(item, (type, null, true));
                }
                else
                {
                    var parameter = MenuItemParameterAllocator.Infer(name, items);
                    foreach (var item in items) result.Add(item, (parameter.AnimatorType, parameter.NumericBitWidth, false));
                }
            }

            return result;
        }

        private static string GeneratedName(ModularAvatarMenuItem item) =>
            $"{ParameterAssignerPass.AUTOMATIC_PARAMETER_PREFIX}{item.gameObject.name}${item.GetEntityId()}";
    }

    [ParameterProviderFor(typeof(ModularAvatarParameters))]
    internal class MAParametersIntrospection : IParameterProvider
    {
        private readonly ModularAvatarParameters _component;

        public MAParametersIntrospection(ModularAvatarParameters parameters)
        {
            _component = parameters;
        }

        public IEnumerable<ProvidedParameter> GetSuppliedParameters(ndmf.BuildContext context = null)
        {
            return _component.parameters
                .Select(p =>
            {
                AnimatorControllerParameterType paramType;
                bool animatorOnly = false;

                switch (p.syncType)
                {
                    case ParameterSyncType.Bool:
                        paramType = AnimatorControllerParameterType.Bool;
                        break;
                    case ParameterSyncType.Float:
                        paramType = AnimatorControllerParameterType.Float;
                        break;
                    case ParameterSyncType.Int:
                        paramType = AnimatorControllerParameterType.Int;
                        break;
                    default:
                        paramType = AnimatorControllerParameterType.Float;
                        animatorOnly = true;
                        break;
                }

                var parameter = new ProvidedParameter(
                    p.nameOrPrefix,
                    p.isPrefix ? ParameterNamespace.PhysBonesPrefix : ParameterNamespace.Animator,
                    _component, PluginDefinition.Instance, paramType)
                {
                    IsAnimatorOnly = animatorOnly,
                    WantSynced = !p.localOnly && !animatorOnly,
                    IsHidden = p.internalParameter,
                    DefaultValue = p.HasDefaultValue ? p.defaultValue : null,
                    NumericBitWidth = p.bitWidth != 0 ? p.bitWidth : null,
                    LerpDuration = p.useCustomLerpDuration ? p.customLerpDuration : null,
                };

                // For Default variant, NDMF itself resolves its default signedness.
                switch (p.representation)
                {
                    case ParameterRepresentation.Unsigned:
                        parameter.Signedness = ParameterSignedness.Unsigned;
                        break;
                    case ParameterRepresentation.Signed:
                        parameter.Signedness = ParameterSignedness.Signed;
                        break;
                }

                return parameter;
            });
        }

        public void RemapParameters(ref ImmutableDictionary<(ParameterNamespace, string), ParameterMapping> nameMap,
            ndmf.BuildContext context = null)
        {
            var remappings = context != null ? ParameterRenameMappings.Get(context) : null;

            // TODO - internal parameter handling
            foreach (var p in _component.parameters)
            {
                ParameterNamespace ns = p.isPrefix ? ParameterNamespace.PhysBonesPrefix : ParameterNamespace.Animator;
                string remapTo = null;
                if (p.internalParameter)
                {
                    if (remappings != null)
                    {
                        remapTo = remappings.Remap(_component, ns, p.nameOrPrefix);
                    }
                    else
                    {
                        remapTo = p.nameOrPrefix + "$" + _component.GetEntityId().ToString();
                    }
                }
                else if (string.IsNullOrEmpty(p.remapTo))
                {
                    continue;
                }
                else
                {
                    remapTo = p.remapTo;
                }

                if (nameMap.TryGetValue((ns, remapTo), out var existingMapping))
                {
                    remapTo = existingMapping.ParameterName;
                }

                nameMap = nameMap.SetItem((ns, p.nameOrPrefix), new ParameterMapping(remapTo, p.internalParameter));
            }
        }
    }
}
