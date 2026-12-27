#if MA_VRCSDK3_AVATARS
#region

using System.Collections.Generic;
using System.Linq;
using nadena.dev.modular_avatar.editor.ErrorReporting;
using UnityEngine;
using VRC.SDK3.Avatars.Components;
using ErrorSeverity = nadena.dev.ndmf.ErrorSeverity;
using Object = UnityEngine.Object;

#endregion

namespace nadena.dev.modular_avatar.core.editor
{
    internal class VisibleHeadAccessoryValidation
    {
        internal Transform HeadBone { get; }

        internal enum ReadyStatus
        {
            Ready,
            ParentMarked,
            NotUnderHead
        }

        public VisibleHeadAccessoryValidation(GameObject avatarRoot)
        {
            var animator = avatarRoot.GetComponent<Animator>();
            HeadBone = animator != null && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Head) : null;
        }

        internal ReadyStatus Validate(ModularAvatarVisibleHeadAccessory target)
        {
            ReadyStatus status = ReadyStatus.NotUnderHead;
            Transform node = target.transform.parent;

            while (node != null)
            {
                if (node.GetComponent<ModularAvatarVisibleHeadAccessory>()) return ReadyStatus.ParentMarked;

                if (node == HeadBone)
                {
                    status = ReadyStatus.Ready;
                    break;
                }

                node = node.parent;
            }

            return status;
        }
    }
    
    internal class VisibleHeadAccessoryProcessor
    {
        private const int MaxHeadChopTargets = 32;
        private const int MaxHeadChopComponents = 16;

        private BuildContext _context;
        private VisibleHeadAccessoryValidation _validator;
        
        private Transform _avatarTransform;

        private HashSet<Transform> _visibleBones = new HashSet<Transform>();
        private readonly HashSet<Transform> _headChopTargets = new();

        public VisibleHeadAccessoryProcessor(BuildContext context)
        {
            _context = context;
            _avatarTransform = context.AvatarRootTransform;
            
            _validator = new VisibleHeadAccessoryValidation(context.AvatarRootObject);
        }

        public void Process()
        {
            bool didWork = false;

            foreach (var target in _avatarTransform.GetComponentsInChildren<ModularAvatarVisibleHeadAccessory>(true))
            {
                var w = BuildReport.ReportingObject(target, () => Process(target));
                didWork = didWork || w;
            }

            if (didWork)
            {
                // Shared clone transform mapping (cross-mesh dedup)
                var cloneMappings = new Dictionary<Transform, Transform>();

                Transform RemapBone(Transform original)
                {
                    if (!cloneMappings.TryGetValue(original, out var clone))
                    {
                        clone = new GameObject(original.name + " (VHA Clone)").transform;
                        clone.SetParent(original, false);
                        clone.gameObject.AddComponent<ModularAvatarPBBlocker>();
                        _headChopTargets.Add(clone);
                        cloneMappings[original] = clone;
                    }

                    return clone;
                }

                // Process meshes
                foreach (var smr in _avatarTransform.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    if (smr.sharedMesh == null) continue;

                    var mp = new VisibleHeadAccessoryMeshProcessor(smr, _visibleBones, _context, RemapBone);
                    BuildReport.ReportingObject(smr, () => mp.Retarget());
                }

                CreateHeadChops();
            }
        }

        private void CreateHeadChops()
        {
            // Head Chop applies to the entire subtree unless a child has its own settings.
            _headChopTargets.RemoveWhere(target => _headChopTargets.Any(parent => parent != target && target.IsChildOf(parent)));

            var existingCount = _avatarTransform.GetComponentsInChildren<VRCHeadChop>(true).Length;
            var availableSlots = Mathf.Max(0, MaxHeadChopComponents - existingCount);
            var targetCount = Mathf.Min(_headChopTargets.Count, availableSlots * MaxHeadChopTargets);
            if (targetCount < _headChopTargets.Count)
            {
                BuildReport.Log(ErrorSeverity.NonFatal, "error.visible_head_accessory.head_chop_limit",
                    _context.AvatarRootObject);
            }

            using var targets = _headChopTargets.GetEnumerator();
            for (var offset = 0; offset < targetCount; offset += MaxHeadChopTargets)
            {
                var bones = new VRCHeadChop.HeadChopBone[Mathf.Min(MaxHeadChopTargets, targetCount - offset)];
                for (var i = 0; i < bones.Length; i++)
                {
                    targets.MoveNext();
                    bones[i] = new VRCHeadChop.HeadChopBone
                    {
                        transform = targets.Current,
                        applyCondition = VRCHeadChop.HeadChopBone.ApplyCondition.AlwaysApply,
                        scaleFactor = 1
                    };
                }

                var name = offset == 0 ? "VHA HeadChop" : $"VHA HeadChop {offset / MaxHeadChopTargets + 1}";
                var headChopObj = new GameObject(name);
                headChopObj.transform.SetParent(_avatarTransform, false);
                var headChop = headChopObj.AddComponent<VRCHeadChop>();
                headChop.targetBones = bones;
                headChop.globalScaleFactor = 1;
            }
        }

        bool Process(ModularAvatarVisibleHeadAccessory target)
        {
            bool didWork = false;
            
            if (_validator.Validate(target) == VisibleHeadAccessoryValidation.ReadyStatus.Ready)
            {
                // All transforms under the VHA component should be visible in first person
                foreach (var xform in target.GetComponentsInChildren<Transform>(true))
                {
                    _visibleBones.Add(xform);
                }
                _headChopTargets.Add(target.transform);

                didWork = true;
            }

            Object.DestroyImmediate(target);

            return didWork;
        }
    }
}

#endif