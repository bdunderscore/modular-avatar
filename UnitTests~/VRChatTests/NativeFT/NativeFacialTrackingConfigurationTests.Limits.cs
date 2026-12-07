#if MA_VRCSDK3_AVATARS_3_10_6_OR_NEWER
#nullable enable
using System.Linq;
using nadena.dev.modular_avatar.core;
using nadena.dev.modular_avatar.core.editor;
using nadena.dev.ndmf;
using nadena.dev.ndmf.platform;
using NUnit.Framework;
using VRC.SDK3.Avatars.Components;
using static nadena.dev.modular_avatar.core.ModularAvatarNativeFT;

namespace nadena.dev.modular_avatar.test.Tests
{
    public partial class NativeFacialTrackingConfigurationTests
    {
        [TestCase(32, BehaviorCombine.Add, false)]
        [TestCase(33, BehaviorCombine.Add, true)]
        [TestCase(33, BehaviorCombine.Custom, false)]
        public void BuildEnforcesNonCustomBehaviorInputLimit(int validCount, BehaviorCombine combine, bool warns)
        {
            var avatar = CreateAvatar(out var descriptor);
            var binding = avatar.AddComponent<ModularAvatarNativeFT>();
            var behavior = Behavior("Forward", BehaviorTarget.ForwardToAnimator);
            behavior.Combine = combine;
            behavior.Expression = "JawOpen * 0.5";
            // Blank and missing entries must not consume one of the SDK's input slots.
            behavior.Inputs.Add(null);
            behavior.Inputs.Add(new BehaviorInput());
            var keys = NativeFacialTrackingConfigurationConverter.BehaviorInputNames.Take(validCount).ToArray();
            behavior.Inputs.AddRange(keys.Select((key, index) => new BehaviorInput { InputName = key, Invert = index % 2 == 0 }));
            binding.ParameterBehaviors.Add(behavior);

            var context = CreateContext(avatar, WellKnownPlatforms.VRChatAvatar30);
            using var scope = new ObjectRegistryScope(new ObjectRegistry(avatar.transform));
            var warnings = ErrorReport.CaptureErrors(() => NativeFacialTrackingConfigurationPass.Instance.TestExecute(context))
                .Select(e => e.TheError).OfType<SimpleError>()
                .Where(e => e.TitleKey == "error.native_facial_tracking.behavior_input_limit_exceeded").ToArray();
            Assert.That(warnings, Has.Length.EqualTo(warns ? 1 : 0));
            if (warns)
            {
                Assert.That(warnings[0].Severity, Is.EqualTo(ErrorSeverity.NonFatal));
                Assert.That(warnings[0].TitleSubst.Take(2), Is.EqualTo(new[] { "1", "33" }));
                Assert.That(warnings[0].References.Select(reference => reference.Object), Does.Contain(binding));
            }

            var output = descriptor.faceTrackingParameterBehaviors.Single();
            if (combine == BehaviorCombine.Custom)
            {
                Assert.That(output.combineMode, Is.EqualTo(VRCAvatarDescriptor.ParameterBehaviorCombineMode.Custom));
                Assert.That(output.customExpression, Is.EqualTo(behavior.Expression));
            }
            else
            {
                var emitted = keys.Take(32).ToArray();
                Assert.That(output.inputTrackingKeyNames, Is.EqualTo(emitted));
                Assert.That(output.inputTrackingKeys, Has.Length.EqualTo(emitted.Length));
                Assert.That(output.inputInverted, Is.EqualTo(emitted.Select((_, i) => i % 2 == 0)));
            }
        }
    }
}
#endif
