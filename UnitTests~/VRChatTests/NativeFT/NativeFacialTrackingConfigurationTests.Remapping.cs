#if MA_VRCSDK3_AVATARS_3_10_6_OR_NEWER
#nullable enable

using System.Linq;
using nadena.dev.modular_avatar.core;
using nadena.dev.modular_avatar.test.SharedInterfaces;
using NUnit.Framework;
using static nadena.dev.modular_avatar.core.ModularAvatarNativeFT;

namespace nadena.dev.modular_avatar.test.Tests
{
    public partial class NativeFacialTrackingConfigurationTests
    {
        [Test]
        public void ForwardBehaviorUsesAnimatorRemapBeforeBarePhysBonePrefixRemap()
        {
            var avatar = CreateAvatar(out var descriptor);
            var parameters = avatar.AddComponent<ModularAvatarParameters>().parameters;
            parameters.Add(new ParameterConfig { nameOrPrefix = "Drive", isPrefix = true, remapTo = "ModuleDrive" });
            parameters.Add(new ParameterConfig { nameOrPrefix = "Drive", remapTo = "AnimatorDrive" });
            var tracking = CreateChild(avatar, "Tracking").AddComponent<ModularAvatarNativeFT>();
            tracking.ParameterBehaviors.Add(Behavior("Drive", BehaviorTarget.ForwardToAnimator));
            tracking.ParameterBehaviors.Add(Behavior("Drive_Angle", BehaviorTarget.ForwardToAnimator));

            ITestSupport.Instance.ProcessAvatar(avatar);

            Assert.That(descriptor.faceTrackingParameterBehaviors.Select(behavior => behavior.outputParameterName),
                Is.EqualTo(new[] { "AnimatorDrive", "ModuleDrive_Angle" }));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void SharedForwardBehaviorRemapsAuthoredNameOncePerBinding(bool overrideSecondScope)
        {
            var avatar = CreateAvatar(out var descriptor);
            var parameters = avatar.AddComponent<ModularAvatarParameters>().parameters;
            parameters.Add(new ParameterConfig { nameOrPrefix = "A", remapTo = "B" });
            parameters.Add(new ParameterConfig { nameOrPrefix = "B", remapTo = "C" });

            var shared = Behavior("A", BehaviorTarget.ForwardToAnimator);
            var first = CreateChild(avatar, "First").AddComponent<ModularAvatarNativeFT>();
            first.ParameterBehaviors.Add(shared);
            first.ParameterBehaviors.Add(shared);
            var second = CreateChild(avatar, "Second").AddComponent<ModularAvatarNativeFT>();
            second.ParameterBehaviors.Add(shared);
            if (overrideSecondScope)
            {
                second.gameObject.AddComponent<ModularAvatarParameters>().parameters.Add(
                    new ParameterConfig { nameOrPrefix = "A", remapTo = "OtherB" });
            }

            ITestSupport.Instance.ProcessAvatar(avatar);

            var secondOutput = overrideSecondScope ? "OtherB" : "B";
            Assert.That(first.ParameterBehaviors.Select(behavior => behavior!.AnimatorParameter),
                Is.EqualTo(new[] { "B", "B" }));
            Assert.That(second.ParameterBehaviors.Single()!.AnimatorParameter, Is.EqualTo(secondOutput));
            Assert.That(descriptor.faceTrackingParameterBehaviors.Select(behavior => behavior.outputParameterName),
                Is.EqualTo(new[] { "B", "B", secondOutput }));
            Assert.That(shared.AnimatorParameter, Is.EqualTo("A"));
        }
    }
}
#endif
