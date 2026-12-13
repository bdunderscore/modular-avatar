#if MA_VRCSDK3_AVATARS_3_10_6_OR_NEWER
#nullable enable
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using nadena.dev.modular_avatar.core;
using nadena.dev.modular_avatar.core.editor;
using nadena.dev.modular_avatar.test.SharedInterfaces;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using VRC.SDK3.Avatars.Components;
using Object = UnityEngine.Object;

namespace nadena.dev.modular_avatar.test.Tests
{
    public partial class NativeFacialTrackingInspectorTests
    {
        [Test]
        public void BlendshapeCandidatesOnlyUseRenderersListedOnThisBinding()
        {
            var avatar = CreateAvatar(out var descriptor);
            var first = AddRenderer(avatar, "First", "JawOpen");
            var second = AddRenderer(avatar, "Second", "EyeClosedLeft");
            var descriptorMesh = AddRenderer(avatar, "Descriptor", "EyeClosedRight");
            var siblingMesh = AddRenderer(avatar, "Sibling", "vrc.v_aa");
            descriptor.faceTrackingMeshes = new List<SkinnedMeshRenderer> { descriptorMesh, first };
            var sibling = CreateChild(avatar, "Other Binding").AddComponent<ModularAvatarNativeFT>();
            sibling.FaceTrackingMeshes.Add(new AvatarObjectReference(siblingMesh.gameObject));

            var inspected = avatar.AddComponent<ModularAvatarNativeFT>();
            Assert.That(ReadMeshSlotCandidates(inspected), Is.Empty);

            inspected.FaceTrackingMeshes.Add(new AvatarObjectReference(first.gameObject));
            inspected.FaceTrackingMeshes.Add(new AvatarObjectReference { referencePath = "Second" });
            inspected.FaceTrackingMeshes.Add(new AvatarObjectReference { referencePath = "Missing" });
            Assert.That(ReadMeshSlotCandidates(inspected), Is.EqualTo(new[] { "JawOpen", "EyeClosedLeft" }));
        }

        [Test]
        public void BlendshapeCandidatesIncludeListedMeshesPastTheBuildWarningLimit()
        {
            var root = CreateAvatar(out _);
            var inspected = root.AddComponent<ModularAvatarNativeFT>();
            for (var i = 0; i < 16; i++)
                inspected.FaceTrackingMeshes.Add(new AvatarObjectReference(AddRenderer(root, $"Face {i}").gameObject));
            var seventeenth = AddRenderer(root, "Seventeenth", "EyeClosedLeft");
            inspected.FaceTrackingMeshes.Add(new AvatarObjectReference(seventeenth.gameObject));
            Assert.That(ReadMeshSlotCandidates(inspected), Is.EqualTo(new[] { "EyeClosedLeft" }));
        }

        [Test]
        public void BlendshapeCandidatesUseAuthoredMeshBeforeReplacement()
        {
            var source = CreateAvatar(out _);
            var replaced = AddRenderer(source, "Replaced", "EyeClosedRight");
            var replacement = AddRenderer(source, "Replacement", "JawOpen");
            replacement.gameObject.AddComponent<ModularAvatarReplaceObject>().targetObject.Set(replaced.gameObject);
            var inspected = source.AddComponent<ModularAvatarNativeFT>();
            inspected.FaceTrackingMeshes.Add(new AvatarObjectReference(replaced.gameObject));

            Assert.That(ReadMeshSlotCandidates(inspected), Is.EqualTo(new[] { "EyeClosedRight" }));

            var avatar = TrackObject(Object.Instantiate(source));
            ITestSupport.Instance.ProcessAvatar(avatar);
            var builtMeshes = avatar.GetComponent<VRCAvatarDescriptor>().faceTrackingMeshes;
            Assert.That(NativeFacialTrackingEditor.ScanBlendshapeCandidates(builtMeshes),
                Is.EqualTo(new[] { "JawOpen" }));
        }

        [UnityTest]
        public IEnumerator CopyFromDescriptorShowsAnEditableMeshOnAPrefabInstance()
        {
            var source = CreateAvatar(out var descriptor);
            source.AddComponent<ModularAvatarNativeFT>();
            var face = AddRenderer(source, "Face");
            AddRenderer(source, "Replacement");
            descriptor.faceTrackingMeshes = new List<SkinnedMeshRenderer> { face };
            var path = StableRowsPrefabPath("ImportMesh");
            var prefab = PrefabUtility.SaveAsPrefabAsset(source, path);
            var avatar = TrackObject((GameObject)PrefabUtility.InstantiatePrefab(prefab));
            var binding = avatar.GetComponent<ModularAvatarNativeFT>();
            var editor = Editor.CreateEditor(binding);
            var window = EditorWindow.GetWindow<MappingInspectorTestWindow>();
            window.position = new Rect(0, 0, 640, 800);
            try
            {
                var inspector = new InspectorElement(editor);
                MountInspector(window, editor, inspector);
                yield return null;

                var instanceDescriptor = avatar.GetComponent<VRCAvatarDescriptor>();
                typeof(NativeFacialTrackingEditor).GetMethod("CopyConfiguration", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .Invoke(editor, new object[] { true, instanceDescriptor, "Import face tracking" });
                yield return null;

                var meshList = CollectionList(inspector, "mesh-list");
                var field = meshList.Q<ObjectField>();
                var imported = instanceDescriptor.faceTrackingMeshes[0];
                Assert.That(field.enabledInHierarchy, Is.True);
                Assert.That(field.value, Is.SameAs(imported));
                Assert.That(binding.FaceTrackingMeshes[0]!.targetObject, Is.SameAs(imported.gameObject));

                var replacement = avatar.transform.Find("Replacement").GetComponent<SkinnedMeshRenderer>();
                field.value = replacement;
                Assert.That(binding.FaceTrackingMeshes[0]!.Get(binding), Is.SameAs(replacement.gameObject));
                Assert.That(prefab.GetComponent<ModularAvatarNativeFT>().FaceTrackingMeshes, Is.Empty);
            }
            finally
            {
                window.Close();
                Undo.ClearUndo(binding);
                Object.DestroyImmediate(editor);
                AssetDatabase.DeleteAsset(path);
            }
        }

        private static List<string> ReadMeshSlotCandidates(ModularAvatarNativeFT binding)
        {
            var editor = Editor.CreateEditor(binding);
            try
            {
                var getter = typeof(NativeFacialTrackingEditor).GetMethod("GetBlendshapeCandidates",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                return (List<string>)getter!.Invoke(editor, null);
            }
            finally
            {
                Object.DestroyImmediate(editor);
            }
        }
    }
}
#endif
