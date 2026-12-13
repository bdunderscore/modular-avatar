#if MA_VRCSDK3_AVATARS

#nullable enable

using System.Linq;
using nadena.dev.modular_avatar.core;
using nadena.dev.modular_avatar.core.editor;
using nadena.dev.modular_avatar.test.Tests;
using nadena.dev.ndmf;
using NUnit.Framework;
using UnityEngine;
using VRC.SDK3.Avatars.ScriptableObjects;
#if MA_VRCSDK3_AVATARS_3_11_0_BETA_1_OR_NEWER
using VRC.SDK3.Avatars.Components;
#endif

namespace nadena.dev.modular_avatar.test.ParamsUsage
{
    public class MAParametersIntrospectionTests : TestBase
    {
        [TestCase(0, false, false)]
        [TestCase(0, true, true)]
        [TestCase(1, false, true)]
        [TestCase(1, true, true)]
        public void MAParameterDefaultsRespectHasDefaultValue(
            float configuredDefault,
            bool explicitDefault,
            bool expectedDefault
        )
        {
            var root = CreateRoot("root");
            var parameters = root.AddComponent<ModularAvatarParameters>();
            parameters.parameters.Add(new ParameterConfig
            {
                nameOrPrefix = "outfit",
                syncType = ParameterSyncType.Bool,
                defaultValue = configuredDefault,
                hasExplicitDefaultValue = explicitDefault,
            });

            var parameter = GetParameter(root, "outfit");

            Assert.That(parameter.DefaultValue.HasValue, Is.EqualTo(expectedDefault));
            if (expectedDefault)
            {
                Assert.That(parameter.DefaultValue, Is.EqualTo(configuredDefault));
            }
        }

        [TestCase(true, true, false)]
        [TestCase(true, false, false)]
        [TestCase(false, true, true)]
        [TestCase(false, false, false)]
        public void MenuItemDefaultsAreOnlyProvidedForManualSelectedItems(
            bool automaticValue,
            bool isDefault,
            bool expectedDefault
        )
        {
            var root = CreateRoot("root");
            var item = root.AddComponent<ModularAvatarMenuItem>();
            item.Control = new VRCExpressionsMenu.Control
            {
                type = VRCExpressionsMenu.Control.ControlType.Toggle,
                parameter = new VRCExpressionsMenu.Control.Parameter { name = "outfit" },
                value = 2.5f,
            };
            item.automaticValue = automaticValue;
            item.isDefault = isDefault;

            var parameter = GetParameter(root, "outfit");

            Assert.That(parameter.DefaultValue.HasValue, Is.EqualTo(expectedDefault));
            if (expectedDefault)
            {
                Assert.That(parameter.DefaultValue, Is.EqualTo(2.5f));
            }
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("  ")]
        public void UnnamedMenuItemWithoutReactiveComponentsDoesNotSupplyAParameter(string? name)
        {
            var root = CreateRoot("root");
            var item = root.AddComponent<ModularAvatarMenuItem>();
            item.Control = new VRCExpressionsMenu.Control
            {
                type = VRCExpressionsMenu.Control.ControlType.Toggle,
                parameter = name == null ? null : new VRCExpressionsMenu.Control.Parameter { name = name },
            };

            Assert.That(ParameterInfo.ForUI.GetParametersForObject(root).Any(p => p.Source == item), Is.False);
        }

        [TestCase(2, 1f, 2)]
        [TestCase(4, 255f, 3)]
        public void GroupedAutomaticMenuItemsReportAllocatedIntWidth(int count, float staleValue, int expectedCompactWidth)
        {
            var root = CreateRoot("root");
            for (var i = 0; i < count; i++)
            {
                AddMenuItem(root, $"Option {i}", automatic: true, value: staleValue);
            }

            AssertGeneratedIntWidth(GetParameter(root, "outfit"), expectedCompactWidth);
        }

        [TestCase(1f, 3)]
        [TestCase(16f, 5)]
        public void GroupedAutomaticMenuItemsAccountForManualValues(float manualValue, int expectedCompactWidth)
        {
            var root = CreateRoot("root");
            for (var i = 0; i < 3; i++)
            {
                AddMenuItem(root, $"Option {i}", automatic: true, value: 255);
            }

            AddMenuItem(root, "Manual option", automatic: false, value: manualValue);

            // Reserving 1 pushes the last automatic option to 4; a sparse 16 needs five bits on its own.
            AssertGeneratedIntWidth(GetParameter(root, "outfit"), expectedCompactWidth);
        }

#if MA_VRCSDK3_AVATARS_3_11_0_BETA_1_OR_NEWER
        [TestCase(true)]
        [TestCase(false)]
        public void GroupedAutomaticMenuItemsPreserveDeclaredIntWidth(bool fromDescriptor)
        {
            const int declaredWidth = 5;
            var root = CreateRoot("root");
            if (fromDescriptor)
            {
                var expressionParameters = TrackObject(ScriptableObject.CreateInstance<VRCExpressionParameters>());
                expressionParameters.parameters = new[]
                {
                    new VRCExpressionParameters.Parameter
                    {
                        name = "outfit",
                        valueType = VRCExpressionParameters.ValueType.Int,
                        networkSynced = true,
                        bitWidth = declaredWidth,
                        defaultValue = 0,
                    },
                };
                root.GetComponent<VRCAvatarDescriptor>().expressionParameters = expressionParameters;
            }
            else
            {
                root.AddComponent<ModularAvatarParameters>().parameters.Add(new ParameterConfig
                {
                    nameOrPrefix = "outfit",
                    syncType = ParameterSyncType.Int,
                    bitWidth = declaredWidth,
                    defaultValue = 0,
                    hasExplicitDefaultValue = true,
                });
            }

            AddMenuItem(root, "First option", automatic: true, value: 1);
            AddMenuItem(root, "Second option", automatic: true, value: 1);

            var parameter = ParameterInfo.ForUI.GetParametersForObject(root, (conflict, existing, _) =>
            {
                if (existing.EffectiveName == "outfit") Assert.Fail($"Unexpected outfit parameter conflict: {conflict}");
            }).Single(p => p.EffectiveName == "outfit");

            AssertIntWidth(parameter, declaredWidth);
            Assert.That(parameter.DefaultValue, Is.EqualTo(0f));
        }
#endif

        private void AddMenuItem(GameObject root, string name, bool automatic, float value)
        {
            var menu = CreateChild(root, name);
            var item = menu.AddComponent<ModularAvatarMenuItem>();
            item.Control = new VRCExpressionsMenu.Control
            {
                type = VRCExpressionsMenu.Control.ControlType.Toggle,
                parameter = new VRCExpressionsMenu.Control.Parameter { name = "outfit" },
                value = value,
            };
            item.automaticValue = automatic;
            item.isDefault = false;
            item.isSynced = true;
            menu.AddComponent<ModularAvatarObjectToggle>();
        }

        private static void AssertGeneratedIntWidth(ProvidedParameter parameter, int expectedCompactWidth)
        {
#if MA_VRCSDK3_AVATARS_3_11_0_BETA_1_OR_NEWER
            AssertIntWidth(parameter, expectedCompactWidth);
#else
            AssertIntWidth(parameter, 8);
#endif
        }

        private static void AssertIntWidth(ProvidedParameter parameter, int expectedWidth)
        {
            Assert.That(parameter.ParameterType, Is.EqualTo(AnimatorControllerParameterType.Int));
            Assert.That(parameter.NumericBitWidth, Is.EqualTo(expectedWidth));
            Assert.That(parameter.BitUsage, Is.EqualTo(expectedWidth));
        }

        private static ProvidedParameter GetParameter(GameObject root, string name)
        {
            return ParameterInfo.ForUI.GetParametersForObject(root)
                .Single(parameter => parameter.EffectiveName == name);
        }
    }
}

#endif
