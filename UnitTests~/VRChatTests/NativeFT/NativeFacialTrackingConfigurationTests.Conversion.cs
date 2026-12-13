#if MA_VRCSDK3_AVATARS_3_10_6_OR_NEWER
#nullable enable

using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using nadena.dev.modular_avatar.core;
using nadena.dev.modular_avatar.test.SharedInterfaces;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using VRC.SDK3.Avatars.Components;
using VRC.SDKBase;
using static nadena.dev.modular_avatar.core.ModularAvatarNativeFT;
using Converter = nadena.dev.modular_avatar.core.editor.NativeFacialTrackingConfigurationConverter;

namespace nadena.dev.modular_avatar.test.Tests
{
    public partial class NativeFacialTrackingConfigurationTests
    {
        [TestCase(false)]
        [TestCase(true)]
        public void BuildKeepsEarlyArmatureMeshAfterScaleAdjuster(bool replaceArmature)
        {
            var avatar = CreateAvatar(out var descriptor);
            var fakeArmature = CreateChild(avatar, "Armature");
            // The empty first Armature is skipped in Resolving. Scale Adjuster gives it a
            // child before tracking composition, so a fresh path lookup would pick it.
            fakeArmature.AddComponent<ModularAvatarScaleAdjuster>();
            var renderer = AddRenderer(avatar, "Armature", "JawOpen");
            CreateChild(renderer.gameObject, "Hips");

            var binding = CreateChild(avatar, "Tracking").AddComponent<ModularAvatarNativeFT>();
            binding.FaceTrackingMeshes.Add(new AvatarObjectReference { referencePath = "Armature" });
            if (replaceArmature)
            {
                renderer = AddRenderer(avatar, "Replacement", "JawOpen");
                renderer.gameObject.AddComponent<ModularAvatarReplaceObject>().targetObject.referencePath = "Armature";
            }

            ITestSupport.Instance.ProcessAvatar(avatar);

            Assert.That(descriptor.faceTrackingMeshes, Is.EqualTo(new[] { renderer }));
        }

        [Test]
        public void DescriptorExportCompactsDuplicateMeshesInEncounterOrder()
        {
            var root = CreateAvatar(out var descriptor);
            var component = root.AddComponent<ModularAvatarNativeFT>();
            var renderers = AddTrackingLimitRenderers(root);
            foreach (var renderer in renderers)
            {
                component.FaceTrackingMeshes.Add(new AvatarObjectReference(renderer.gameObject));
                component.FaceTrackingMeshes.Add(null);
                component.FaceTrackingMeshes.Add(new AvatarObjectReference(renderer.gameObject));
            }

            Assert.That(Converter.ExportToDescriptor(component, descriptor, out var error, out _), Is.True, error);

            Assert.That(descriptor.faceTrackingMeshes, Is.EqualTo(renderers));
        }

        [Test]
        public void DescriptorExportSkipsMeshlessRendererBeforeTrackingLimit()
        {
            var root = CreateAvatar(out var descriptor);
            var component = root.AddComponent<ModularAvatarNativeFT>();
            var meshless = CreateChild(root, "Meshless").AddComponent<SkinnedMeshRenderer>();
            component.FaceTrackingMeshes.Add(new AvatarObjectReference(meshless.gameObject));
            var renderers = AddTrackingLimitRenderers(root);
            component.FaceTrackingMeshes.AddRange(renderers.Select(renderer => new AvatarObjectReference(renderer.gameObject)));

            Assert.That(Converter.ExportToDescriptor(component, descriptor, out var error, out _), Is.True, error);

            Assert.That(descriptor.faceTrackingMeshes, Is.EqualTo(renderers));
        }

        [Test]
        public void DescriptorExportRejectsInvalidReferenceAfterTrackingLimitWithoutChangingDescriptor()
        {
            var root = CreateAvatar(out var descriptor);
            var component = root.AddComponent<ModularAvatarNativeFT>();
            var renderers = AddTrackingLimitRenderers(root);
            component.FaceTrackingMeshes.AddRange(renderers.Select(renderer => new AvatarObjectReference(renderer.gameObject)));
            var outside = TrackObject(new GameObject("Outside")).AddComponent<SkinnedMeshRenderer>();
            component.FaceTrackingMeshes.Add(new AvatarObjectReference(outside.gameObject));
            component.MoveLipSyncToViseme = true;
            descriptor.faceTrackingMeshes = new List<SkinnedMeshRenderer> { renderers[0] };
            var original = EditorJsonUtility.ToJson(descriptor);

            Assert.That(Converter.ExportToDescriptor(component, descriptor, out var error, out _), Is.False);
            Assert.That(error, Is.EqualTo(outside.name));
            Assert.That(EditorJsonUtility.ToJson(descriptor), Is.EqualTo(original));
        }

        [Test]
        public void DescriptorReimportReplacesMeshRowsInDescriptorOrder()
        {
            var root = CreateAvatar(out var descriptor);
            var component = root.AddComponent<ModularAvatarNativeFT>();
            var first = AddRenderer(root, "First");
            var second = AddRenderer(root, "Second");
            var added = AddRenderer(root, "Added");
            var firstReference = new AvatarObjectReference(first.gameObject);
            var secondReference = new AvatarObjectReference { referencePath = second.name };
            component.FaceTrackingMeshes.AddRange(new[] { firstReference, secondReference });

            var reordered = new[] { second, first, first, added };
            descriptor.faceTrackingMeshes = new List<SkinnedMeshRenderer> { second, first, null!, first, added };

            Assert.That(Converter.ImportFromDescriptor(descriptor, component, out var error), Is.True, error);
            Assert.That(component.FaceTrackingMeshes.Select(reference => reference!.Get(component)),
                Is.EqualTo(reordered.Select(renderer => renderer.gameObject)));
            Assert.That(component.FaceTrackingMeshes[0], Is.Not.SameAs(secondReference));
            Assert.That(component.FaceTrackingMeshes[1], Is.Not.SameAs(firstReference));
            Assert.That(component.FaceTrackingMeshes[2], Is.Not.SameAs(component.FaceTrackingMeshes[1]));
        }

        [Test]
        public void DescriptorReimportUsesCurrentMeshPathDespiteCachedRename()
        {
            var root = CreateAvatar(out var descriptor);
            var component = root.AddComponent<ModularAvatarNativeFT>();
            var renderer = AddRenderer(root, "Face");
            var reference = new AvatarObjectReference { referencePath = renderer.name };
            component.FaceTrackingMeshes.Add(reference);
            descriptor.faceTrackingMeshes = new List<SkinnedMeshRenderer> { renderer };
            Assert.That(reference.Get(component), Is.SameAs(renderer.gameObject));
            // Reimport within the same editor update, before the hierarchy-change event clears the resolution.
            renderer.name = "Updated Face";

            Assert.That(Converter.ImportFromDescriptor(descriptor, component, out var error), Is.True, error);
            var imported = component.FaceTrackingMeshes.Single()!;
            Assert.That(imported, Is.Not.SameAs(reference));
            Assert.That(imported.targetObject, Is.SameAs(renderer.gameObject));
            Assert.That(imported.referencePath, Is.EqualTo(renderer.name));
        }

        [Test]
        public void DescriptorReimportReplacesSharedMeshOnlyOnDestinationHost()
        {
            var root = CreateAvatar(out var descriptor);
            var component = root.AddComponent<ModularAvatarNativeFT>();
            var renderer = AddRenderer(root, "Face");
            var otherRoot = CreateAvatar(out _);
            var otherComponent = otherRoot.AddComponent<ModularAvatarNativeFT>();
            var otherRenderer = AddRenderer(otherRoot, "Face");
            var shared = new AvatarObjectReference(otherRenderer.gameObject);
            component.FaceTrackingMeshes.AddRange(new[] { shared, shared });
            otherComponent.FaceTrackingMeshes.Add(shared);
            descriptor.faceTrackingMeshes = new List<SkinnedMeshRenderer> { renderer };

            otherRenderer.name = "Renamed Other Face";
            AvatarObjectReference.InvalidateAll();
            Assert.That(shared.Get(otherComponent), Is.SameAs(otherRenderer.gameObject));
            Assert.That(component.FaceTrackingMeshes[0], Is.SameAs(otherComponent.FaceTrackingMeshes.Single()));

            Assert.That(Converter.ImportFromDescriptor(descriptor, component, out var error), Is.True, error);
            var imported = component.FaceTrackingMeshes.Single()!;
            Assert.That(imported, Is.Not.SameAs(shared));
            Assert.That(imported.targetObject, Is.SameAs(renderer.gameObject));
            Assert.That(imported.referencePath, Is.EqualTo(renderer.name));
            Assert.That(otherComponent.FaceTrackingMeshes.Single(), Is.SameAs(shared));
            Assert.That(shared.targetObject, Is.SameAs(otherRenderer.gameObject));
            Assert.That(shared.referencePath, Is.EqualTo("Face"));
        }

        [Test]
        public void DescriptorExportResolvesSharedMeshForEachAvatarRoot()
        {
            var root = CreateAvatar(out var descriptor);
            var component = root.AddComponent<ModularAvatarNativeFT>();
            var renderer = AddRenderer(root, "Face");
            var otherRoot = CreateAvatar(out var otherDescriptor);
            var otherComponent = otherRoot.AddComponent<ModularAvatarNativeFT>();
            var otherRenderer = AddRenderer(otherRoot, "Face");
            var shared = new AvatarObjectReference(renderer.gameObject);
            component.FaceTrackingMeshes.Add(shared);
            otherComponent.FaceTrackingMeshes.Add(shared);
            AvatarObjectReference.InvalidateAll();
            // Export the same row on both roots without changing the hierarchy or invalidating its cache.
            Assert.That(Converter.ExportToDescriptor(otherComponent, otherDescriptor, out var otherError, out _),
                Is.True, otherError);
            Assert.That(otherDescriptor.faceTrackingMeshes.Single(), Is.SameAs(otherRenderer));

            Assert.That(Converter.ExportToDescriptor(component, descriptor, out var exportError, out _),
                Is.True, exportError);
            Assert.That(descriptor.faceTrackingMeshes.Single(), Is.SameAs(renderer));
        }

        [Test]
        public void MeshRowValidationRemovesOnlySharedInstances()
        {
            var avatar = CreateAvatar(out _);
            var component = avatar.AddComponent<ModularAvatarNativeFT>();
            var face = AddRenderer(avatar, "Face");
            var first = new AvatarObjectReference { referencePath = face.name };
            var separate = first.Clone();
            component.FaceTrackingMeshes.AddRange(new[] { first, first, separate, null, separate, first, null });
            // Inline serialization copies each row, so exercise validation before Unity round-trips the list.
            typeof(ModularAvatarNativeFT).GetMethod("OnValidate", BindingFlags.Instance | BindingFlags.NonPublic)!
                .Invoke(component, null);

            var rows = component.FaceTrackingMeshes;
            Assert.That(rows, Has.Count.EqualTo(4));
            Assert.That(rows[0], Is.SameAs(first));
            Assert.That(rows[1], Is.SameAs(separate), "Distinct references to the same mesh must survive.");
            Assert.That(rows[2], Is.Null);
            Assert.That(rows[3], Is.Null);
        }

        [Test]
        public void DescriptorImportRejectsLaterInvalidMeshWithoutRefreshingExistingRows()
        {
            var root = CreateAvatar(out var descriptor);
            var component = root.AddComponent<ModularAvatarNativeFT>();
            var renderer = AddRenderer(root, "Face");
            var renamed = AddRenderer(root, "New Name");
            var otherAvatar = CreateAvatar(out _);
            var otherComponent = otherAvatar.AddComponent<ModularAvatarNativeFT>();
            var outside = AddRenderer(otherAvatar, "Face");
            var shared = new AvatarObjectReference(outside.gameObject);
            outside.name = "Outside";
            var stale = new AvatarObjectReference { targetObject = renamed.gameObject, referencePath = "Old Name" };
            component.FaceTrackingMeshes.AddRange(new[] { shared, stale });
            otherComponent.FaceTrackingMeshes.Add(shared);
            component.BlendshapeSets.Add(SetWithJaw("Face", "Original"));
            component.ParameterBehaviors.Add(new ParameterBehavior { AnimatorParameter = "Original" });
            component.VisemeDampen = VisemeDampenOverride.DampenTracking;
            component.VisemeDampenAmount = .4f;
            descriptor.faceTrackingBlendshapesSetList = new List<VRCAvatarDescriptor.FaceTrackingBlendshapesSet>
            {
                NativeSet("Face"),
            };
            descriptor.faceTrackingParameterBehaviors = new List<VRCAvatarDescriptor.FaceTrackingParameterBehavior>
            {
                NativeBehavior("Replacement"),
            };
            descriptor.visemeDampenMode = VRCAvatarDescriptor.VisemeDampenMode.DampenVisemes;
            descriptor.visemeDampenAmount = .8f;
            var originalMeshes = component.FaceTrackingMeshes;
            var originalSets = component.BlendshapeSets;
            var originalBehaviors = component.ParameterBehaviors;
            descriptor.faceTrackingMeshes = new List<SkinnedMeshRenderer> { renderer, renamed, outside };
            var original = EditorJsonUtility.ToJson(component);
            var originalOther = EditorJsonUtility.ToJson(otherComponent);

            Assert.That(Converter.ImportFromDescriptor(descriptor, component, out var error), Is.False);
            Assert.That(error, Is.EqualTo(outside.name));
            Assert.That(EditorJsonUtility.ToJson(component), Is.EqualTo(original));
            Assert.That(component.FaceTrackingMeshes, Is.SameAs(originalMeshes));
            Assert.That(component.BlendshapeSets, Is.SameAs(originalSets));
            Assert.That(component.ParameterBehaviors, Is.SameAs(originalBehaviors));
            Assert.That(component.FaceTrackingMeshes[0], Is.SameAs(shared));
            Assert.That(component.FaceTrackingMeshes[1], Is.SameAs(stale));
            Assert.That(otherComponent.FaceTrackingMeshes.Single(), Is.SameAs(shared));
            Assert.That(EditorJsonUtility.ToJson(otherComponent), Is.EqualTo(originalOther));
        }

        private SkinnedMeshRenderer[] AddTrackingLimitRenderers(GameObject root)
        {
            var first = AddRenderer(root, "Face 0", "JawOpen");
            var renderers = new SkinnedMeshRenderer[16];
            renderers[0] = first;
            for (var i = 1; i < renderers.Length; i++)
            {
                renderers[i] = CreateChild(root, $"Face {i}").AddComponent<SkinnedMeshRenderer>();
                renderers[i].sharedMesh = first.sharedMesh;
            }
            return renderers;
        }

        [Test]
        public void DescriptorCopyRoundTripsUnnamedMultipliersWithMissingNames()
        {
            var root = CreateAvatar(out var descriptor);
            var component = root.AddComponent<ModularAvatarNativeFT>();
            var trackingKey = Converter.TrackingKeyNames[0];
            var visemes = Converter.VisemeNames;
            var sparseSet = Set("Face");
            sparseSet.Mappings.Add(new BlendshapeMapping { InputName = visemes[0], BlendshapeName = "Old Speech" });
            component.BlendshapeSets.Add(sparseSet);
            descriptor.faceTrackingBlendshapesSetList = new List<VRCAvatarDescriptor.FaceTrackingBlendshapesSet>
            {
                new()
                {
                    setName = "Face",
                    faceTrackingBlendshapeNames = null,
                    faceTrackingBlendshapeMultipliers = new[] { .4f, 1f },
                    visemeBlendshapeNames = new[] { "Speech", "" },
                    visemeBlendshapeMultipliers = new[] { 1f, .7f, 0f },
                },
            };

            Assert.That(Converter.ImportFromDescriptor(descriptor, component, out var importError), Is.True, importError);
            var mappings = component.BlendshapeSets.Single()!.Mappings;
            Assert.That(component.BlendshapeSets.Single(), Is.Not.SameAs(sparseSet));
            Assert.That(sparseSet.Mappings.Single()!.BlendshapeName, Is.EqualTo("Old Speech"));
            Assert.That(mappings.Select(mapping => mapping!.InputName), Is.EqualTo(Converter.MappingInputNames));
            Assert.That(mappings.Where(mapping => mapping!.BlendshapeName != "" || mapping.Multiplier != 1)
                .Select(mapping => (mapping!.InputName, mapping.BlendshapeName, mapping.Multiplier)), Is.EqualTo(new[]
                {
                    (trackingKey, "", .4f), (visemes[0], "Speech", 1f), (visemes[1], "", .7f), (visemes[2], "", 0f),
                }));

            mappings.Add(new BlendshapeMapping { InputName = visemes[0], Multiplier = .2f });
            mappings.Add(new BlendshapeMapping { InputName = trackingKey });
            Assert.That(Converter.ExportToDescriptor(component, descriptor, out var exportError, out _), Is.True, exportError);

            var exported = descriptor.faceTrackingBlendshapesSetList.Single();
            Assert.That(exported.faceTrackingBlendshapeNames[0], Is.Null.Or.Empty);
            Assert.That(exported.faceTrackingBlendshapeMultipliers[0], Is.EqualTo(.4f));
            Assert.That(exported.visemeBlendshapeNames[0], Is.EqualTo("Speech"));
            Assert.That(exported.visemeBlendshapeNames[1], Is.Null.Or.Empty);
            Assert.That(exported.visemeBlendshapeNames[2], Is.Null.Or.Empty);
            Assert.That(exported.visemeBlendshapeMultipliers.Take(3), Is.EqualTo(new[] { 1f, .7f, 0f }));
        }

        [TestCase(true, true, true, true)]
        [TestCase(false, true, true, false)]
        [TestCase(true, false, true, false)]
        [TestCase(true, true, false, false)]
        public void DescriptorCopyOnlyImportsNoneWhenDampeningIsActive(bool enableFaceTracking, bool useAllTrackingKeys,
            bool nativeVisemeLipSync, bool expectOverride)
        {
            var root = CreateAvatar(out var descriptor);
            var component = root.AddComponent<ModularAvatarNativeFT>();
            descriptor.enableFaceTracking = enableFaceTracking;
            descriptor.lipSync = nativeVisemeLipSync
                ? VRC_AvatarDescriptor.LipSyncStyle.VisemeBlendShapeFaceTracking
                : VRC_AvatarDescriptor.LipSyncStyle.Default;
            descriptor.useAllTrackingKeys = useAllTrackingKeys;
            descriptor.visemeDampenMode = VRCAvatarDescriptor.VisemeDampenMode.None;
            descriptor.visemeDampenAmount = .25f;

            Assert.That(Converter.ImportFromDescriptor(descriptor, component, out var importError), Is.True, importError);
            Assert.That(component.VisemeDampen, Is.EqualTo(expectOverride ? VisemeDampenOverride.None : VisemeDampenOverride.Unset));
            descriptor.visemeDampenMode = VRCAvatarDescriptor.VisemeDampenMode.DampenTracking;
            descriptor.visemeDampenAmount = .9f;
            Assert.That(Converter.ExportToDescriptor(component, descriptor, out var exportError, out _), Is.True, exportError);

            Assert.That(descriptor.visemeDampenMode, Is.EqualTo(expectOverride
                ? VRCAvatarDescriptor.VisemeDampenMode.None
                : VRCAvatarDescriptor.VisemeDampenMode.DampenTracking));
            Assert.That(descriptor.visemeDampenAmount, Is.EqualTo(expectOverride ? .25f : .9f));
        }

        [Test]
        public void DescriptorReimportReplacesBehaviorAndInputRowsInDescriptorOrder()
        {
            var root = CreateAvatar(out var descriptor);
            var component = root.AddComponent<ModularAvatarNativeFT>();
            var oldInput = new BehaviorInput { InputName = "Voice", Invert = true };
            var oldBehavior = new ParameterBehavior
            {
                AnimatorParameter = "Forward",
                Inputs = new List<BehaviorInput?> { oldInput, new() { InputName = "JawOpen" } },
            };
            component.ParameterBehaviors.Add(oldBehavior);

            var voice = (int)VRCAvatarDescriptor.FaceTrackingKey.Max;
            var jaw = (int)VRCAvatarDescriptor.FaceTrackingKey.JawOpen;
            var nativeDistinct = NativeBehavior("Forward");
            nativeDistinct.inputTrackingKeys = new[] { jaw, voice };
            nativeDistinct.inputInverted = new[] { false, true };
            var nativeDuplicate = NativeBehavior("Forward");
            nativeDuplicate.inputTrackingKeys = new[] { int.MaxValue, voice, jaw };
            nativeDuplicate.inputInverted = new[] { false, true };
            var nativeChanged = NativeBehavior("Forward");
            nativeChanged.inputTrackingKeys = new[] { voice, jaw };
            nativeChanged.inputInverted = new[] { false, false };
            descriptor.faceTrackingParameterBehaviors = new List<VRCAvatarDescriptor.FaceTrackingParameterBehavior>
            {
                nativeDistinct, nativeDuplicate, nativeDuplicate, nativeDuplicate, nativeChanged,
            };

            Assert.That(Converter.ImportFromDescriptor(descriptor, component, out var error), Is.True, error);
            var rows = component.ParameterBehaviors;
            Assert.That(rows.Select(row => row!.AnimatorParameter), Is.EqualTo(Enumerable.Repeat("Forward", 5)));
            Assert.That(rows[0]!.Inputs.Select(input => (input!.InputName, input.Invert)),
                Is.EqualTo(new[] { ("JawOpen", false), ("Voice", true) }));
            for (var i = 1; i <= 3; i++)
            {
                Assert.That(rows[i]!.Inputs.Select(input => (input!.InputName, input.Invert)),
                    Is.EqualTo(new[] { ("Voice", true), ("JawOpen", false) }));
                Assert.That(rows[i], Is.Not.SameAs(oldBehavior));
                Assert.That(rows[i]!.Inputs[0], Is.Not.SameAs(oldInput));
            }
            Assert.That(rows[4]!.Inputs.Select(input => (input!.InputName, input.Invert)),
                Is.EqualTo(new[] { ("Voice", false), ("JawOpen", false) }));

            rows[1]!.Inputs[0]!.Invert = false;
            Assert.That(rows[2]!.Inputs[0]!.Invert, Is.True);
            Assert.That(rows[3]!.Inputs[0]!.Invert, Is.True);
            Assert.That(oldInput.Invert, Is.True);
        }

        [Test]
        public void DescriptorExportRejectsExcessInputsWithoutChangingDescriptor()
        {
            var root = CreateAvatar(out var descriptor);
            var component = root.AddComponent<ModularAvatarNativeFT>();
            var native = NativeBehavior("TooMany");
            native.inputTrackingKeys = Enumerable.Repeat((int)VRCAvatarDescriptor.FaceTrackingKey.JawOpen, 33).ToArray();
            descriptor.faceTrackingParameterBehaviors = new List<VRCAvatarDescriptor.FaceTrackingParameterBehavior> { native };
            Assert.That(Converter.ImportFromDescriptor(descriptor, component, out var importError), Is.True, importError);
            var inputs = component.ParameterBehaviors.Single()!.Inputs;
            Assert.That(inputs, Has.Count.EqualTo(33), "Imported rows must remain editable even past the runtime limit.");
            inputs.Insert(0, new BehaviorInput { InputName = "UnknownKey" });
            var newMesh = AddRenderer(root, "Replacement Face");
            component.FaceTrackingMeshes.Add(new AvatarObjectReference(newMesh.gameObject));
            component.BlendshapeSets.Add(Set("Replacement Set"));
            component.MoveLipSyncToViseme = true;

            descriptor.enableFaceTracking = false;
            descriptor.faceTrackingMeshes = new List<SkinnedMeshRenderer> { AddRenderer(root, "Existing Face") };
            descriptor.faceTrackingBlendshapesSetList = new List<VRCAvatarDescriptor.FaceTrackingBlendshapesSet> { NativeSet("Existing Set") };
            descriptor.faceTrackingParameterBehaviors[0] = NativeBehavior("Existing Behavior");
            var original = EditorJsonUtility.ToJson(descriptor);

            Assert.That(Converter.ExportToDescriptor(component, descriptor, out var error, out var count), Is.False);
            Assert.That(error, Is.Null, "Input overflow must not be mistaken for a mesh reference error.");
            Assert.That(count, Is.EqualTo(33));
            Assert.That(EditorJsonUtility.ToJson(descriptor), Is.EqualTo(original));
        }
    }
}
#endif
