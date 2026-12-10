#nullable enable

#if MA_VRCSDK3_AVATARS
using System.Collections.Generic;
using System.Linq;
using nadena.dev.ndmf;
using UnityEngine;
using VRC.SDK3.Avatars.ScriptableObjects;
using BuildReport = nadena.dev.modular_avatar.editor.ErrorReporting.BuildReport;

namespace nadena.dev.modular_avatar.core.editor
{
    /// <summary>
    ///     Creates/allocates parameters to any Menu Items that need them.
    /// </summary>
    internal class ParameterAssignerPass : Pass<ParameterAssignerPass>
    {
        internal const string AUTOMATIC_PARAMETER_PREFIX = "__MA/AutoParam/";

        internal static bool ShouldAssignParametersToMami(ModularAvatarMenuItem? item)
        {
            if (item == null) return false;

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
            if (!context.AvatarDescriptor) return;
            
            var mappings = ParameterRenameMappings.Get(context);
            // These entries were introduced by MA without a declared default. Their expression-asset zero is only
            // a placeholder until menu control assignment determines the actual initial value.
            var parametersWithoutDefault = context.GetState<DefaultValues>().ParametersWithoutDefault;

            var declaredParams = context.AvatarDescriptor.expressionParameters.parameters
                .GroupBy(p => p.name).Select(l => l.First())
                .ToDictionary(p => p.name);
            Dictionary<string, VRCExpressionParameters.Parameter> newParameters = new();
            Dictionary<string, float>? existingParameterDefaultUpdates = null;
            var configuredBoolParameters = new HashSet<string>();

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
                else if (mami.automaticValue
                         && declaredParams.TryGetValue(control.Parameter, out var declared)
                         && declared.valueType == VRCExpressionParameters.ValueType.Bool)
                {
                    // A configured Bool has one activation value. The menu does not own its default.
                    control.Value = 1;
                    mami.isDefault = declared.defaultValue != 0;
                    configuredBoolParameters.Add(declared.name);
                    continue;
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
                // Assign automatic values first
                int? defaultValue = null;
                var parameterWasInsertedWithoutDefault = parametersWithoutDefault.Contains(paramName);
                if (declaredParams.TryGetValue(paramName, out var p)
                    && !parameterWasInsertedWithoutDefault
                    && !Mathf.Approximately(0, p.defaultValue))
                {
                    defaultValue = (int) p.defaultValue;
                }
                else
                {
                    var floatDefault = list.FirstOrDefault(m => m.isDefault && !m.automaticValue)?.PortableControl
                        .Value;
                    if (floatDefault.HasValue) defaultValue = (int) floatDefault.Value;

                    if (list.Count == 1 && list[0].isDefault && list[0].automaticValue)
                    {
                        // If we have only a single entry, it's probably an on-off toggle, so we'll implicitly let 1
                        // be the 'selected' default value (if this is default and automatic value).
                        defaultValue = 1;

                        if (p != null)
                        {
                            existingParameterDefaultUpdates ??= new Dictionary<string, float>();
                            existingParameterDefaultUpdates[paramName] = defaultValue.Value;
                        }
                    }
                }

                HashSet<int> usedValues = new();
                if (defaultValue.HasValue) usedValues.Add(defaultValue.Value);

                var usesConfiguredBoolDefault = configuredBoolParameters.Contains(paramName);
                foreach (var item in list)
                {
                    if (!item.automaticValue)
                    {
                        usedValues.Add((int)item.PortableControl.Value);
                        // A manual item sharing this Bool keeps its value, but cannot select another default.
                        item.isDefault = usesConfiguredBoolDefault
                            ? item.PortableControl.Value == (p!.defaultValue != 0 ? 1f : 0f)
                            : defaultValue.HasValue && (int)item.PortableControl.Value == defaultValue;
                    }
                }

                var allocatedDefaultForSelectedAutomatic = false;

                if (!defaultValue.HasValue)
                {
                    for (int i = 0; i < 256; i++)
                    {
                        if (!usedValues.Contains(i))
                        {
                            defaultValue = i;
                            usedValues.Add(i);
                            break;
                        }
                    }

                    allocatedDefaultForSelectedAutomatic = list.Any(m => m.automaticValue && m.isDefault);
                }

                if (p != null
                    && !Mathf.Approximately(p.defaultValue, defaultValue.GetValueOrDefault())
                    && (allocatedDefaultForSelectedAutomatic
                        || (parameterWasInsertedWithoutDefault && list.Any(m => m.automaticValue))))
                {
                    existingParameterDefaultUpdates ??= new Dictionary<string, float>();
                    existingParameterDefaultUpdates[paramName] = defaultValue.GetValueOrDefault();
                }
                var nextValue = 1;

                var valueType = VRCExpressionParameters.ValueType.Bool;
                var isSaved = false;
                var isSynced = false;

                foreach (var mami in list)
                {
                    var control = mami.PortableControl;
                    if (mami.automaticValue)
                    {
                        if (mami.isDefault)
                        {
                            control.Value = defaultValue.GetValueOrDefault();
                        }
                        else if (p != null && p.valueType != VRCExpressionParameters.ValueType.Int)
                        {
                            // For a float or bool value, we don't really have a lot of good choices.
                            // If we have only one toggle, the only option is 1: A toggle for 0 in VRChat
                            // can't be turned off.
                            if (list.Count == 1)
                            {
                                control.Value = 1;
                                // Since the control is non-default, this implies the expression params default
                                // must be 0.
                                existingParameterDefaultUpdates ??= new Dictionary<string, float>();
                                existingParameterDefaultUpdates[paramName] = 0;
                            }
                            else
                            {
                                // If we have multiple controls, we assume it's a two-state toggle, and give
                                // the non-default controls the opposite from the exp params default.
                                control.Value = defaultValue is 0 or null ? 1 : 0;
                            }
                        }
                        else
                        {
                            while (usedValues.Contains(nextValue) && nextValue < 256) nextValue++;

                            if (nextValue >= 256)
                            {
                                BuildReport.LogFatal("error.parameter_assigner.value_out_of_range", paramName, mami);
                                break;
                            }

                            control.Value = nextValue;
                            usedValues.Add(nextValue);
                        }
                    }

                    var newValueType = mami.ExpressionParametersValueType;
                    if (valueType == VRCExpressionParameters.ValueType.Bool || newValueType == VRCExpressionParameters.ValueType.Float)
                    {
                        valueType = newValueType;
                    }

                    isSaved |= mami.isSaved;
                    isSynced |= mami.isSynced;
                }

                if (!declaredParams.ContainsKey(paramName))
                {
                    var newParam = new VRCExpressionParameters.Parameter
                    {
                        name = paramName,
                        valueType = valueType,
                        saved = isSaved,
                        defaultValue = defaultValue.GetValueOrDefault(),
                        networkSynced = isSynced
                    };
                    newParameters[paramName] = newParam;
                }
            }

            if (newParameters.Count > 0 || existingParameterDefaultUpdates != null)
            {
                var expParams = context.AvatarDescriptor.expressionParameters;
                if (!context.IsTemporaryAsset(expParams))
                {
                    expParams = Object.Instantiate(expParams);
                    context.AvatarDescriptor.expressionParameters = expParams;
                }

                if (existingParameterDefaultUpdates != null)
                {
                    foreach (var parameter in expParams.parameters)
                    {
                        if (!configuredBoolParameters.Contains(parameter.name) &&
                            existingParameterDefaultUpdates.TryGetValue(parameter.name, out var defaultValue))
                        {
                            parameter.defaultValue = defaultValue;
                            existingParameterDefaultUpdates.Remove(parameter.name);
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
                if (simulationParamName.Length == 0)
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
                Parameter = paramName,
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
