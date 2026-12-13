#nullable enable

#if MA_VRCSDK3_AVATARS
using System.Collections.Generic;
using System.Linq;
using nadena.dev.ndmf;
using nadena.dev.ndmf.vrchat;
using UnityEngine;
using VRC.SDK3.Avatars.ScriptableObjects;

namespace nadena.dev.modular_avatar.core.editor
{
    /// <summary>
    ///     Creates/allocates parameters to any Menu Items that need them.
    /// </summary>
    [RunsOnPlatforms(WellKnownPlatforms.VRChatAvatar30)]
    internal class ParameterAssignerPass : Pass<ParameterAssignerPass>
    {
        internal const string AUTOMATIC_PARAMETER_PREFIX = "__MA/AutoParam/";

        internal static bool ShouldAssignParametersToMami(ModularAvatarMenuItem? item)
        {
            if (item == null) return false;
            if (!string.IsNullOrWhiteSpace(item.Control?.parameter?.name)) return true;

            var control = item.PortableControl;
            switch (control.Type)
            {
                case PortableControlType.Button:
                case PortableControlType.Toggle:
                    // ok
                    break;
                default:
                    return false;
            }
            
            foreach (var rc in item.GetComponentsInChildren<ReactiveComponent>(true))
            {
                // Only track components where this is the closest parent
                if (rc.transform == item.transform)
                {
                    return true;
                }
                
                var parentMami = rc.GetComponentInParent<ModularAvatarMenuItem>();
                if (parentMami == item)
                {
                    return true;
                }
            }
            
            return false;
        }

        internal void TestExecute(ndmf.BuildContext context)
        {
            Execute(context);
        }
        
        protected override void Execute(ndmf.BuildContext context)
        {
            var descriptor = context.VRChatAvatarDescriptor();
            
            var mappings = ParameterRenameMappings.Get(context);
            // These entries were introduced by MA without a declared default. Their expression-asset zero is only
            // a placeholder until menu control assignment determines the actual initial value.
            var parametersWithoutDefault = context.GetState<DefaultValues>().ParametersWithoutDefault;

            var expParams = descriptor.expressionParameters;
            var declaredParams = expParams.parameters
                .GroupBy(p => p.name).Select(l => l.First())
                .ToDictionary(p => p.name);
            Dictionary<string, VRCExpressionParameters.Parameter> newParameters = new();
            Dictionary<string, float>? existingParameterDefaultUpdates = null;

            Dictionary<string, List<ModularAvatarMenuItem>> _mamiByParam = new();
            foreach (var mami in context.AvatarRootTransform.GetComponentsInChildren<ModularAvatarMenuItem>(true))
            {
                var control = mami.PortableControl;
                if (string.IsNullOrWhiteSpace(control.Parameter))
                {
                    if (!ShouldAssignParametersToMami(mami)) continue;

                    control.Parameter = mappings.Remap(mami, ParameterNamespace.Animator,
                        AUTOMATIC_PARAMETER_PREFIX + mami.gameObject.name);
                }

                var paramName = control.Parameter;
                if (string.IsNullOrWhiteSpace(paramName)) continue;

                if (!_mamiByParam.TryGetValue(paramName, out var mamiList))
                {
                    mamiList = new List<ModularAvatarMenuItem>();
                    _mamiByParam[paramName] = mamiList;
                }

                mamiList.Add(mami);
            }

            foreach (var (paramName, list) in _mamiByParam)
            {
                declaredParams.TryGetValue(paramName, out var declared);
                float? defaultValue = parametersWithoutDefault.Contains(paramName) ? null : declared?.defaultValue;
                var parameter = MenuItemParameterAllocator.Allocate(paramName, list, declared, ref defaultValue, apply: true);
                if (parameter is { } generated)
                {
                    newParameters[paramName] = generated.ToExpressionParameter(paramName, defaultValue.GetValueOrDefault());
                }
                else if (declared != null && defaultValue is { } updatedDefault && updatedDefault != declared.defaultValue)
                {
                    existingParameterDefaultUpdates ??= new Dictionary<string, float>();
                    existingParameterDefaultUpdates[paramName] = updatedDefault;
                }
            }

            if (newParameters.Count > 0 || existingParameterDefaultUpdates != null)
            {
                if (!context.IsTemporaryAsset(expParams))
                {
                    expParams = Object.Instantiate(expParams);
                    descriptor.expressionParameters = expParams;
                }

                if (existingParameterDefaultUpdates != null)
                {
                    foreach (var parameter in expParams.parameters)
                    {
                        if (existingParameterDefaultUpdates.Remove(parameter.name, out var defaultValue))
                        {
                            parameter.defaultValue = defaultValue;
                        }
                    }
                }

                if (newParameters.Count > 0)
                {
                    expParams.parameters = expParams.parameters.Concat(newParameters.Values).ToArray();
                }
            }
        }

        internal static ControlCondition? AssignMenuItemParameter(
            ModularAvatarMenuItem? mami,
            Dictionary<string, float>? simulationInitialStates = null,
            IDictionary<string, ModularAvatarMenuItem?>? isDefaultOverrides = null,
            bool? forceSimulation = null,
            float? configuredBoolDefault = null
            )
        {
            var isSimulation = (simulationInitialStates != null || forceSimulation == true);

            var control = mami?.PortableControl;
            var paramName = control?.Parameter;
            var value = configuredBoolDefault.HasValue ? 1f : control?.Value ?? 0;
            var isDefault = configuredBoolDefault.HasValue ? configuredBoolDefault.Value != 0 : mami?.isDefault == true;
            if (mami != null && control != null && isSimulation && ShouldAssignParametersToMami(mami))
            {
                var simulationParamName = control.Parameter;
                if (string.IsNullOrWhiteSpace(simulationParamName))
                    simulationParamName = "___AutoProp/" + mami.GetEntityId().ToString();
                paramName = simulationParamName;

                if (simulationInitialStates != null)
                {
                    var simulationIsDefault = isDefault;
                    ModularAvatarMenuItem? target = null;
                    if (isDefaultOverrides?.TryGetValue(simulationParamName, out target) == true)
                        simulationIsDefault = ReferenceEquals(mami, target);

                    if (simulationIsDefault)
                    {
                        simulationInitialStates[simulationParamName] = value;
                    }
                    else
                    {
                        simulationInitialStates.TryAdd(simulationParamName, ControlCondition.UnselectedMenuItemInitialValue);
                    }
                }
            }
            
            if (string.IsNullOrWhiteSpace(paramName)) return null;
            if (mami == null || control == null) return null;
            
            return new ControlCondition
            {
                Parameter = paramName!,
                DebugName = mami.gameObject.name,
                IsConstant = false,
                // Note: This slightly odd-looking value is key to making the Auto checkbox work for editor previews;
                // we basically force-disable any conditions for nonselected menu items and force-enable any for default
                // menu items.
                InitialValue = isDefault ? value : ControlCondition.UnselectedMenuItemInitialValue,
                ParameterValueLo = value - 0.005f,
                ParameterValueHi = value + 0.005f,
                DebugReference = mami,
            };
        }
    }
}
#else
using System.Collections.Generic;
using nadena.dev.ndmf;

namespace nadena.dev.modular_avatar.core.editor
{
    /// <summary>
    ///     Creates/allocates parameters to any Menu Items that need them.
    ///
    ///     (non-VRChat SDK stub)
    /// </summary>
    internal class ParameterAssignerPass : Pass<ParameterAssignerPass>
    {
        protected override void Execute(ndmf.BuildContext context)
        {
            
        }
        
        internal void TestExecute(ndmf.BuildContext context)
        {
            Execute(context);
        }
        
        internal static bool ShouldAssignParametersToMami(ModularAvatarMenuItem? item)
        {
            return false;
        }

        internal static ControlCondition? AssignMenuItemParameter(
            ModularAvatarMenuItem? mami,
            Dictionary<string, float>? simulationInitialStates = null,
            IDictionary<string, ModularAvatarMenuItem?>? isDefaultOverrides = null,
            bool? forceSimulation = null,
            float? configuredBoolDefault = null
        )
        {
            return null;
        }
    }
}

#endif
