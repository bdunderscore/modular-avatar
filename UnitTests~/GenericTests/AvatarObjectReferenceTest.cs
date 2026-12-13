using nadena.dev.modular_avatar.test.Tests;
using nadena.dev.modular_avatar.core;
using NUnit.Framework;

namespace nadena.dev.modular_avatar.test.Tests
{
    public class AvatarObjectReferenceTest : TestBase
    {
        [Test]
        public void whenFakeArmaturePresent_bindsToRealArmature()
        {
            var root = CreateRoot("root");
            var fake_armature = CreateChild(root, "Armature");
            var real_armature = CreateChild(root, "Armature");
            
            var hips = CreateChild(real_armature, "Hips");
    
            var reference = new AvatarObjectReference();
            reference.referencePath = "Armature";
            
            Assert.AreEqual(real_armature, reference.Get(root.transform));
        }

        [Test]
        public void GetResolvesSamePathSeparatelyForEachAvatar()
        {
            var firstAvatar = CreateRoot("First avatar");
            var firstTarget = CreateChild(firstAvatar, "Target");
            var secondAvatar = CreateRoot("Second avatar");
            var secondTarget = CreateChild(secondAvatar, "Target");
            var reference = new AvatarObjectReference { referencePath = "Target" };

            Assert.AreEqual(firstTarget, reference.Get(firstAvatar.transform));
            Assert.AreEqual(secondTarget, reference.Get(secondAvatar.transform));
            Assert.AreEqual(firstTarget, reference.Get(firstAvatar.transform));
        }

        [Test]
        public void GetDoesNotReturnCachedTargetOutsideAnAvatar()
        {
            var avatar = CreateRoot("Avatar");
            var target = CreateChild(avatar, "Target");
            var outsideAvatar = TrackObject(new UnityEngine.GameObject("Outside avatar"));
            var reference = new AvatarObjectReference(target);

            Assert.AreEqual(target, reference.Get(avatar.transform));
            Assert.IsNull(reference.Get(outsideAvatar.transform));
        }

        [Test]
        public void SetDoesNotCacheATargetFromAnotherAvatar()
        {
            var firstAvatar = CreateRoot("First avatar");
            var firstTarget = CreateChild(firstAvatar, "Target");
            var secondAvatar = CreateRoot("Second avatar");
            var secondTarget = CreateChild(secondAvatar, "Target");
            var reference = new AvatarObjectReference(firstTarget);

            Assert.AreEqual(firstTarget, reference.Get(firstAvatar.transform));
            reference.Set(secondTarget);

            Assert.AreEqual(firstTarget, reference.Get(firstAvatar.transform));
            Assert.AreEqual(secondTarget, reference.Get(secondAvatar.transform));
        }
    }
}
