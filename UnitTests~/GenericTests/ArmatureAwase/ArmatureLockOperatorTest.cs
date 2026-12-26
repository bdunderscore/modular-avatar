using System.Linq;
using nadena.dev.modular_avatar.core.armature_lock;
using nadena.dev.ndmf;
using nadena.dev.ndmf.preview;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace nadena.dev.modular_avatar.test.ArmatureAwase
{
    public class ArmatureLockOperatorTest
    {
        [Test]
        public void UpdatesAcrossSpareAndReleasedSlots()
        {
            var op = new InspectableOnewayArmatureLockOperator();
            var releasedRoot = new GameObject("Released bones");
            var activeRoot = new GameObject("Active bones");
            try
            {
                var releasedBones = Enumerable.Range(0, 4).Select(i =>
                    (CreateBone(releasedRoot.transform, $"Base {i}"), CreateBone(releasedRoot.transform, $"Target {i}")))
                    .ToArray();
                using var released = op.RegisterLock(releasedBones);
                var (releasedBase, releasedTarget) = releasedBones[0];
                var activeBase = CreateBone(activeRoot.transform, "Base");
                var activeTarget = CreateBone(activeRoot.transform, "Target");
                using var active = op.RegisterLock(new[] { (activeBase, activeTarget) });

                // Growing from four to five bones leaves one spare slot.
                int spareSlot = active.Segment.Offset + active.Segment.Length;
                int[] unusedSlots = Enumerable.Range(released.Segment.Offset, released.Segment.Length)
                    .Append(spareSlot).ToArray();
                releasedBase.localPosition = Vector3.forward;
                activeBase.localPosition = Vector3.right;
                active.UpdateNow();
                Assert.That(activeTarget.localPosition, Is.EqualTo(Vector3.right));
                Assert.That(releasedTarget.localPosition, Is.EqualTo(Vector3.zero));

                // Updating a different lock must not consume the pending movement.
                released.UpdateNow();
                Assert.That(releasedTarget.localPosition, Is.EqualTo(Vector3.forward));
                LogAssert.NoUnexpectedReceived();

                released.Dispose();
                Object.DestroyImmediate(releasedRoot);
                activeBase.localPosition = Vector3.up;
                active.UpdateNow();
                Assert.That(activeTarget.localPosition, Is.EqualTo(Vector3.up));
                AssertDistinctLivePlaceholders(unusedSlots.Select(slot => op.GetBone(slot, baseBone: true)).ToArray(),
                    "base");
                AssertDistinctLivePlaceholders(unusedSlots.Select(slot => op.GetBone(slot, baseBone: false)).ToArray(),
                    "target");
                LogAssert.NoUnexpectedReceived();
            }
            finally
            {
                DeferDestroy.DestroyImmediate(op);
                if (releasedRoot != null) Object.DestroyImmediate(releasedRoot);
                Object.DestroyImmediate(activeRoot);
            }
        }

        private static void AssertDistinctLivePlaceholders(Transform[] placeholders, string side)
        {
            Assert.That(placeholders.All(placeholder => placeholder != null), Is.True,
                $"Each unused {side} slot must have a live placeholder.");
            Assert.That(placeholders.Select(placeholder => placeholder.GetEntityId()), Is.Unique,
                $"Each unused {side} slot must have a distinct placeholder.");
        }

        [TestCase(true)]
        [TestCase(false)]
        public void ReplacesDestroyedBoneAndInvalidatesLock(bool destroyBaseBone)
        {
            var op = new InspectableOnewayArmatureLockOperator();
            var root = new GameObject("Bones");
            try
            {
                var baseBone = CreateBone(root.transform, "Base");
                var targetBone = CreateBone(root.transform, "Target");
                using var job = op.RegisterLock(new[] { (baseBone, targetBone) });
                using var other = op.RegisterLock(new[]
                {
                    (CreateBone(root.transform, "Other base"), CreateBone(root.transform, "Other target"))
                });
                op.Update();
                Assert.That(job.IsValid, Is.True);

                Object.DestroyImmediate((destroyBaseBone ? baseBone : targetBone).gameObject);
                // Releasing another lock refreshes the arrays without changing their capacity.
                other.Dispose();
                job.UpdateNow();

                Assert.That(job.IsValid, Is.False);
                var replacement = op.GetBone(job.Segment.Offset, destroyBaseBone);
                Assert.That(replacement != null, Is.True, "The destroyed bone slot must contain a live transform.");
                Assert.That(replacement.gameObject.hideFlags.HasFlag(HideFlags.DontSave), Is.True);
                Assert.That(NDMFPreviewSceneManager.IsPreviewScene(replacement.gameObject.scene), Is.True);
                LogAssert.NoUnexpectedReceived();
            }
            finally
            {
                DeferDestroy.DestroyImmediate(op);
                Object.DestroyImmediate(root);
            }
        }

        private sealed class InspectableOnewayArmatureLockOperator : OnewayArmatureLockOperator
        {
            internal Transform GetBone(int slot, bool baseBone) =>
                (baseBone ? BaseTransforms : TargetTransforms)[slot];
        }

        private static Transform CreateBone(Transform parent, string name)
        {
            var bone = new GameObject(name).transform;
            bone.SetParent(parent, false);
            return bone;
        }
    }
}
