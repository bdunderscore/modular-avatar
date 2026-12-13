#if MA_VRCSDK3_AVATARS_3_10_6_OR_NEWER
#nullable enable
using System.Linq;
using nadena.dev.modular_avatar.core;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using static nadena.dev.modular_avatar.core.ModularAvatarNativeFT;
using Object = UnityEngine.Object;

namespace nadena.dev.modular_avatar.test.Tests
{
    public partial class NativeFacialTrackingConfigurationTests
    {
        [Test]
        public void ReorderingPrefabBaseKeepsInputOverridesWithRowsAndMeshOverridesAtTheirIndices()
        {
            var source = CreateAvatar(out _);
            var configuration = AddStableRowFixture(source);
            var first = source.transform.Find("FirstMesh").gameObject;
            var second = source.transform.Find("SecondMesh").gameObject;
            configuration.ParameterBehaviors[0]!.Inputs.AddRange(new[]
            {
                new BehaviorInput { InputName = "Voice" },
                new BehaviorInput { InputName = "JawOpen" },
            });
            configuration.FaceTrackingMeshes.AddRange(new[]
            {
                new AvatarObjectReference(first),
                new AvatarObjectReference(second),
            });
            var basePath = StableRowsPrefabPath("ManagedBase");
            var variantPath = StableRowsPrefabPath("ManagedVariant");
            try
            {
                var prefab = PrefabUtility.SaveAsPrefabAsset(source, basePath);
                var instance = TrackObject((GameObject)PrefabUtility.InstantiatePrefab(prefab));
                OverrideSecondStableRows(instance);
                var variant = PrefabUtility.SaveAsPrefabAsset(instance, variantPath);
                Assert.That(PrefabUtility.GetPrefabAssetType(variant), Is.EqualTo(PrefabAssetType.Variant));

                ReorderStableRowsPrefab(basePath);
                var reloaded = TrackObject((GameObject)PrefabUtility.InstantiatePrefab(
                    AssetDatabase.LoadAssetAtPath<GameObject>(variantPath)));
                AssertStableRows(reloaded, new[] { "JawOpen", "Voice" }, new[] { true, false },
                    new[] { "SecondMesh", "OverrideMesh" });
            }
            finally
            {
                AssetDatabase.DeleteAsset(variantPath);
                AssetDatabase.DeleteAsset(basePath);
            }
        }

        private ModularAvatarNativeFT AddStableRowFixture(GameObject root)
        {
            AddRenderer(root, "FirstMesh");
            AddRenderer(root, "SecondMesh");
            AddRenderer(root, "OverrideMesh");
            var configuration = root.AddComponent<ModularAvatarNativeFT>();
            configuration.ParameterBehaviors.Add(Behavior("Tracking", BehaviorTarget.ForwardToAnimator));
            return configuration;
        }

        private static SerializedProperty StableRowsInputs(SerializedObject serialized) => serialized
            .FindProperty(nameof(ModularAvatarNativeFT.m_parameterBehaviors)).GetArrayElementAtIndex(0)
            .FindPropertyRelative(nameof(ParameterBehavior.m_inputs));

        private static void SetStableRowMesh(SerializedProperty row, GameObject avatar, string name)
        {
            row.FindPropertyRelative(nameof(AvatarObjectReference.referencePath)).stringValue = name;
            row.FindPropertyRelative(nameof(AvatarObjectReference.targetObject)).objectReferenceValue =
                avatar.transform.Find(name).gameObject;
        }

        private static void OverrideSecondStableRows(GameObject instance)
        {
            using var serialized = new SerializedObject(instance.GetComponent<ModularAvatarNativeFT>());
            StableRowsInputs(serialized).GetArrayElementAtIndex(1)
                .FindPropertyRelative(nameof(BehaviorInput.m_invert)).boolValue = true;
            SetStableRowMesh(serialized.FindProperty(nameof(ModularAvatarNativeFT.m_faceTrackingMeshes))
                .GetArrayElementAtIndex(1), instance, "OverrideMesh");
            serialized.ApplyModifiedProperties();
        }

        private static void ReorderStableRowsPrefab(string path)
        {
            var contents = PrefabUtility.LoadPrefabContents(path);
            try
            {
                using var serialized = new SerializedObject(contents.GetComponent<ModularAvatarNativeFT>());
                Assert.That(StableRowsInputs(serialized).MoveArrayElement(1, 0), Is.True);
                Assert.That(serialized.FindProperty(nameof(ModularAvatarNativeFT.m_faceTrackingMeshes))
                    .MoveArrayElement(1, 0), Is.True);
                serialized.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(contents, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }

        private static void AssertStableRows(GameObject avatar, string[] inputs, bool[] inverts, string[] meshes)
        {
            var configuration = avatar.GetComponent<ModularAvatarNativeFT>();
            Assert.That(configuration.ParameterBehaviors[0]!.Inputs.Select(input => input!.InputName), Is.EqualTo(inputs));
            Assert.That(configuration.ParameterBehaviors[0]!.Inputs.Select(input => input!.Invert), Is.EqualTo(inverts));
            Assert.That(configuration.FaceTrackingMeshes.Select(mesh => mesh!.referencePath), Is.EqualTo(meshes));
            Assert.That(configuration.FaceTrackingMeshes.Select(mesh => mesh!.targetObject),
                Is.EqualTo(meshes.Select(name => avatar.transform.Find(name).gameObject)));
        }
    }
}
#endif
