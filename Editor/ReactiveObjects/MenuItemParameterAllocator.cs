#nullable enable

#if MA_VRCSDK3_AVATARS
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using VRC.SDK3.Avatars.ScriptableObjects;
using BuildReport = nadena.dev.modular_avatar.editor.ErrorReporting.BuildReport;

namespace nadena.dev.modular_avatar.core.editor
{
    internal static class MenuItemParameterAllocator
    {
        private const int FullIntBitWidth = 8;

        internal static GeneratedParameter Infer(string name, List<ModularAvatarMenuItem> items)
        {
            float? defaultValue = null;
            return Allocate(name, items, null, ref defaultValue, apply: false)!.Value;
        }

        internal static GeneratedParameter? Allocate(
            string name, List<ModularAvatarMenuItem> items, VRCExpressionParameters.Parameter? declared,
            ref float? defaultValue, bool apply)
        {
            if (declared?.valueType == VRCExpressionParameters.ValueType.Bool)
            {
                if (!apply) return null;

                // Bool menu items effectively can only have value 1. For single-value bool controls, we choose
                // to respect the default value set by MA Parameters (or expression parameters) rather than
                // the default value of the menu item, for better compatibility with legacy behavior.
                var activeValue = defaultValue.GetValueOrDefault() != 0 ? 1f : 0f;
                foreach (var item in items)
                {
                    var control = item.PortableControl;
                    if (item.automaticValue) control.Value = 1;
                    item.isDefault = control.Value == activeValue;
                }

                return null;
            }

            var minValue = 0;
            var maxValue = (1 << FullIntBitWidth) - 1;
#if MA_VRCSDK3_AVATARS_3_11_0_BETA_1_OR_NEWER
            var isDeclaredInt = declared?.valueType == VRCExpressionParameters.ValueType.Int;
            if (isDeclaredInt)
            {
                var width = declared!.GetBitWidthByType();
                var signed = declared.GetRepresentationByType() == VRCExpressionParameters.Parameter.ValueRepresentation.Signed;
                var magnitude = 1 << (signed ? width - 1 : width);
                minValue = signed ? -magnitude : 0;
                maxValue = magnitude - 1;
            }
#endif

            int? selectedValue = null;
            if (defaultValue is { } configuredDefault && !Mathf.Approximately(0, configuredDefault))
            {
                selectedValue = (int)configuredDefault;
            }
            else
            {
                var manualDefault = items.FirstOrDefault(m => m.isDefault && !m.automaticValue);
                if (manualDefault != null) selectedValue = (int)manualDefault.PortableControl.Value;

                if (items.Count == 1 && items[0].isDefault && items[0].automaticValue)
                {
                    selectedValue = 1;
                    defaultValue = 1;
                }
            }

            HashSet<int> usedValues = new();
            if (selectedValue.HasValue) usedValues.Add(selectedValue.Value);
            foreach (var item in items)
            {
                if (item.automaticValue) continue;
                var value = item.PortableControl.Value;
                usedValues.Add((int)value);
                if (apply)
                {
                    item.isDefault = selectedValue.HasValue && (int)value == selectedValue.Value;
                }
            }

            var nextPositive = 1;
            var nextNegative = -1;
            int? TakeUnusedValue()
            {
                while (nextPositive <= maxValue)
                {
                    var candidate = nextPositive++;
                    if (usedValues.Add(candidate)) return candidate;
                }

                while (nextNegative >= minValue)
                {
                    var candidate = nextNegative--;
                    if (usedValues.Add(candidate)) return candidate;
                }

                return null;
            }

            var allocatedDefaultForSelectedAutomatic = false;
            if (!selectedValue.HasValue)
            {
                selectedValue = usedValues.Add(0) ? 0 : TakeUnusedValue();
                allocatedDefaultForSelectedAutomatic = items.Any(m => m.automaticValue && m.isDefault);
            }

            if (declared != null
                && (!defaultValue.HasValue || !Mathf.Approximately(defaultValue.Value, selectedValue.GetValueOrDefault()))
                && (allocatedDefaultForSelectedAutomatic
                    || (defaultValue == null && items.Any(m => m.automaticValue))))
            {
                defaultValue = selectedValue.GetValueOrDefault();
            }

            void ReportOutOfRange(ModularAvatarMenuItem item)
            {
                if (apply) BuildReport.LogFatal("error.parameter_assigner.value_out_of_range", name, minValue, maxValue, item);
            }

            var valueType = VRCExpressionParameters.ValueType.Bool;
            var isSaved = false;
            var isSynced = false;
#if MA_VRCSDK3_AVATARS_3_11_0_BETA_1_OR_NEWER
            float largestValue = selectedValue.GetValueOrDefault();
            ModularAvatarMenuItem? largestValueItem = null;
#endif
            foreach (var item in items)
            {
                var control = item.PortableControl;
                var value = control.Value;
                if (item.automaticValue)
                {
                    if (item.isDefault)
                    {
#if MA_VRCSDK3_AVATARS_3_11_0_BETA_1_OR_NEWER
                        // We failed to assign a default value to this menu item, which means that we must
                        // have run out of available values.
                        if (!selectedValue.HasValue && (declared == null || isDeclaredInt))
                        {
                            ReportOutOfRange(item);
                            continue;
                        }
#endif
                        value = selectedValue.GetValueOrDefault();
                    }
                    else if (declared != null && declared.valueType != VRCExpressionParameters.ValueType.Int)
                    {
                        // A lone toggle must activate at 1; multiple controls act as a two-state toggle.
                        if (items.Count == 1)
                        {
                            value = 1;
                            defaultValue = 0;
                        }
                        else
                        {
                            value = selectedValue is 0 or null ? 1 : 0;
                        }
                    }
                    else
                    {
                        var allocated = TakeUnusedValue();
                        if (!allocated.HasValue)
                        {
                            ReportOutOfRange(item);
                            break;
                        }

                        value = allocated.Value;
                    }
                }

#if MA_VRCSDK3_AVATARS_3_11_0_BETA_1_OR_NEWER
                if (isDeclaredInt && !(value >= minValue && value <= maxValue))
                {
                    ReportOutOfRange(item);
                    continue;
                }

                if (declared == null && value >= largestValue)
                {
                    largestValue = value;
                    largestValueItem = item;
                }
#endif
                if (apply && item.automaticValue) control.Value = value;
                if (declared != null) continue;

                var itemType = InferExpressionParameterType(value);
                if (valueType == VRCExpressionParameters.ValueType.Bool || itemType == VRCExpressionParameters.ValueType.Float)
                {
                    valueType = itemType;
                }

                isSaved |= item.isSaved;
                isSynced |= item.isSynced;
            }

            if (declared != null) return null;

            int? bitWidth = valueType == VRCExpressionParameters.ValueType.Int ? FullIntBitWidth : null;
#if MA_VRCSDK3_AVATARS_3_11_0_BETA_1_OR_NEWER
            if (bitWidth.HasValue)
            {
                if (largestValue > maxValue && largestValueItem != null) ReportOutOfRange(largestValueItem);

                var width = VRCExpressionParameters.Parameter.MinBitWidth;
                while (width < VRCExpressionParameters.Parameter.MaxBitWidth && largestValue > (1 << width) - 1)
                {
                    width++;
                }

                bitWidth = width;
            }
#endif
            defaultValue = selectedValue.GetValueOrDefault();
            return new GeneratedParameter(valueType, bitWidth, isSaved, isSynced);
        }

        private static VRCExpressionParameters.ValueType InferExpressionParameterType(float value)
        {
            if (value < 0 || Mathf.Abs(value - Mathf.Round(value)) > 0.01f)
                return VRCExpressionParameters.ValueType.Float;

            return value > 1 ? VRCExpressionParameters.ValueType.Int : VRCExpressionParameters.ValueType.Bool;
        }

        internal readonly struct GeneratedParameter
        {
            private readonly VRCExpressionParameters.ValueType _valueType;
            internal readonly int? NumericBitWidth;
            private readonly bool _saved;
            private readonly bool _networkSynced;

            internal AnimatorControllerParameterType AnimatorType => _valueType switch
            {
                VRCExpressionParameters.ValueType.Bool => AnimatorControllerParameterType.Bool,
                VRCExpressionParameters.ValueType.Int => AnimatorControllerParameterType.Int,
                VRCExpressionParameters.ValueType.Float => AnimatorControllerParameterType.Float,
                _ => 0,
            };

            internal GeneratedParameter(VRCExpressionParameters.ValueType valueType, int? numericBitWidth,
                bool saved, bool networkSynced)
            {
                _valueType = valueType;
                NumericBitWidth = numericBitWidth;
                _saved = saved;
                _networkSynced = networkSynced;
            }

            internal VRCExpressionParameters.Parameter ToExpressionParameter(string name, float defaultValue)
            {
                var parameter = new VRCExpressionParameters.Parameter
                {
                    name = name,
                    valueType = _valueType,
                    saved = _saved,
                    defaultValue = defaultValue,
                    networkSynced = _networkSynced
                };
#if MA_VRCSDK3_AVATARS_3_11_0_BETA_1_OR_NEWER
                if (NumericBitWidth is { } bitWidth) parameter.bitWidth = (byte)bitWidth;
#endif
                return parameter;
            }
        }
    }
}
#endif
