#if MA_VRCSDK3_AVATARS

using System.Collections.Generic;
using System.Linq;
using nadena.dev.modular_avatar.test.Tests;
using nadena.dev.modular_avatar.core;
using nadena.dev.modular_avatar.core.editor;
using nadena.dev.ndmf;
using NUnit.Framework;
using UnityEngine;
using VRC.SDK3.Avatars.Components;
using VRC.SDK3.Avatars.ScriptableObjects;

namespace nadena.dev.modular_avatar.test.ReactiveComponent.ParameterAssignment
{
    public class ParameterAutoValueRangeTests : TestBase
    {
        private const string ParameterName = "Test";

        [Test]
        public void AutoAssignedIntValues_StayWithinVrcRange_AndEmitErrorWhenExhausted()
        {
            var root = CreateAvatar(out var descriptor);
            var items = Enumerable.Range(0, 260).Select(i => AddItem(root, i.ToString())).ToArray();

            AssertOutOfRange(Assign(root, descriptor));

            Assert.That(items.Select(item => item.Control.value), Is.All.InRange(0f, 255f));
            Assert.That(descriptor.expressionParameters.parameters.Single().valueType,
                Is.EqualTo(VRCExpressionParameters.ValueType.Int));
        }

#if MA_VRCSDK3_AVATARS_3_11_0_BETA_1_OR_NEWER
        [TestCase(2, 2)]
        [TestCase(3, 2)]
        [TestCase(4, 3)]
        public void GeneratedInt_UsesMinimumWidthForAutomaticValues(int itemCount, int expectedWidth)
        {
            var root = CreateAvatar(out var descriptor);
            var items = Enumerable.Range(0, itemCount).Select(i => AddItem(root, i.ToString())).ToArray();

            Assert.That(Assign(root, descriptor), Is.Empty);

            Assert.That(items.Select(item => item.Control.value),
                Is.EqualTo(Enumerable.Range(1, itemCount).Select(i => (float)i)));
            AssertIntParameter(descriptor, expectedWidth, signed: false, defaultValue: 0);
        }

        [TestCase(7, 3, false)]
        [TestCase(8, 4, true)]
        [TestCase(255, 8, false)]
        public void GeneratedInt_UsesMinimumWidthForSparseManualValues(
            int manualValue, int expectedWidth, bool selected)
        {
            var root = CreateAvatar(out var descriptor);
            var manual = AddItem(root, "Manual", manualValue, selected);
            var automatic = AddItem(root, "Automatic");

            Assert.That(Assign(root, descriptor), Is.Empty);

            Assert.That(manual.Control.value, Is.EqualTo(manualValue));
            Assert.That(automatic.Control.value, Is.EqualTo(1f));
            AssertIntParameter(descriptor, expectedWidth, signed: false, defaultValue: selected ? manualValue : 0);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ExistingUnsignedInt_AssignsThroughMaximumAndReportsExhaustion(bool exhausted)
        {
            var root = CreateAvatar(out var descriptor, ExistingInt(bitWidth: 2));
            var items = Enumerable.Range(0, exhausted ? 4 : 3).Select(i => AddItem(root, i.ToString())).ToArray();

            var errors = Assign(root, descriptor);

            if (exhausted)
                AssertOutOfRange(errors);
            else
                Assert.That(errors, Is.Empty);
            Assert.That(items.Select(item => item.Control.value), Is.All.InRange(0f, 3f));
            Assert.That(items.Take(3).Select(item => item.Control.value), Is.EqualTo(new[] { 1f, 2f, 3f }));
            AssertIntParameter(descriptor, bitWidth: 2, signed: false, defaultValue: 0);
        }

        [TestCase(4, false, false)]
        [TestCase(4, true, false)]
        [TestCase(-1, false, false)]
        [TestCase(-3, false, true)]
        [TestCase(2, false, true)]
        public void ExistingInt_ReportsManualValuesOutsideConfiguredRange(int value, bool selected, bool signed)
        {
            var root = CreateAvatar(out var descriptor, ExistingInt(bitWidth: 2, signed: signed));
            AddItem(root, "Manual", value, selected);

            AssertOutOfRange(Assign(root, descriptor));
        }

        [Test]
        public void ExistingSignedInt_AcceptsNegativeDefaultAndAssignsUnusedNegativeValue()
        {
            var root = CreateAvatar(out var descriptor, ExistingInt(bitWidth: 2, signed: true, defaultValue: -2));
            var manual = AddItem(root, "Manual", -2, selected: true);
            var first = AddItem(root, "First");
            var second = AddItem(root, "Second");

            Assert.That(Assign(root, descriptor), Is.Empty);

            Assert.That(manual.Control.value, Is.EqualTo(-2f));
            Assert.That(first.Control.value, Is.EqualTo(1f));
            Assert.That(second.Control.value, Is.EqualTo(-1f));
            AssertIntParameter(descriptor, bitWidth: 2, signed: true, defaultValue: -2);
        }

        private static VRCExpressionParameters.Parameter ExistingInt(
            byte bitWidth, bool signed = false, int defaultValue = 0)
        {
            return new VRCExpressionParameters.Parameter
            {
                name = ParameterName,
                valueType = VRCExpressionParameters.ValueType.Int,
                bitWidth = bitWidth,
                flippedRepresentation = signed,
                defaultValue = defaultValue,
            };
        }

        private static void AssertIntParameter(VRCAvatarDescriptor descriptor, int bitWidth, bool signed, int defaultValue)
        {
            var parameter = descriptor.expressionParameters.parameters.Single();
            Assert.That(parameter.valueType, Is.EqualTo(VRCExpressionParameters.ValueType.Int));
            Assert.That(parameter.bitWidth, Is.EqualTo(bitWidth));
            Assert.That(parameter.flippedRepresentation, Is.EqualTo(signed));
            Assert.That(parameter.defaultValue, Is.EqualTo(defaultValue));
        }
#endif

        private GameObject CreateAvatar(
            out VRCAvatarDescriptor descriptor, params VRCExpressionParameters.Parameter[] parameters)
        {
            var root = CreateRoot("Root");
            descriptor = root.GetComponent<VRCAvatarDescriptor>();
            descriptor.expressionParameters = TrackObject(ScriptableObject.CreateInstance<VRCExpressionParameters>());
            descriptor.expressionParameters.parameters = parameters;
            return root;
        }

        private ModularAvatarMenuItem AddItem(GameObject root, string name, int? value = null, bool selected = false)
        {
            var item = CreateChild(root, name).AddComponent<ModularAvatarMenuItem>();
            item.Control = new VRCExpressionsMenu.Control
            {
                name = name,
                type = VRCExpressionsMenu.Control.ControlType.Toggle,
                parameter = new() { name = ParameterName },
                value = value.GetValueOrDefault(),
            };
            item.automaticValue = !value.HasValue;
            item.isDefault = selected;
            return item;
        }

        private List<ErrorContext> Assign(GameObject root, VRCAvatarDescriptor descriptor)
        {
            var original = descriptor.expressionParameters;
            var context = new nadena.dev.ndmf.BuildContext(root, null);
            var errors = ErrorReport.CaptureErrors(() => new ParameterAssignerPass().TestExecute(context));
            if (descriptor.expressionParameters != original) TrackObject(descriptor.expressionParameters);
            return errors;
        }

        private static void AssertOutOfRange(List<ErrorContext> errors)
        {
            var error = errors.Select(context => context.TheError).OfType<SimpleError>()
                .FirstOrDefault(error => error.TitleKey == "error.parameter_assigner.value_out_of_range");
            Assert.That(error, Is.Not.Null);
            Assert.That(error.Severity, Is.EqualTo(ErrorSeverity.Error));
        }
    }
}

#endif
