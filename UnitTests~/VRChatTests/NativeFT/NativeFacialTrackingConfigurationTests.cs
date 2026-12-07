#if MA_VRCSDK3_AVATARS_3_10_6_OR_NEWER
#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using nadena.dev.modular_avatar.core;
using nadena.dev.modular_avatar.core.editor;
using nadena.dev.modular_avatar.test.SharedInterfaces;
using nadena.dev.ndmf;
using nadena.dev.ndmf.platform;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using VRC.SDK3.Avatars.Components;
using VRC.SDKBase;
using static nadena.dev.modular_avatar.core.ModularAvatarNativeFT;
using Object = UnityEngine.Object;

namespace nadena.dev.modular_avatar.test.Tests
{
    public partial class NativeFacialTrackingConfigurationTests : NativeFTTestBase
    {
        [TestCase(false)]
        [TestCase(true)]
        public void ComposesScopedBindingsAndReplacesReferencedRenderers(bool clearBase)
        {
            var source = CreateAvatar(out var sourceDescriptor);
            var baseMesh = AddRenderer(source, "Base");
            var replacedMesh = AddRenderer(source, "Replaced");
            var replacementMesh = AddRenderer(source, "Replacement");
            sourceDescriptor.faceTrackingMeshes = new List<SkinnedMeshRenderer> { baseMesh };
            sourceDescriptor.faceTrackingBlendshapesSetList = new List<VRCAvatarDescriptor.FaceTrackingBlendshapesSet>
            {
                NativeSet("Base"),
            };
            sourceDescriptor.faceTrackingParameterBehaviors = new List<VRCAvatarDescriptor.FaceTrackingParameterBehavior>
            {
                NativeBehavior("Drive"),
            };

            var scope = CreateChild(source, "First");
            var parameters = scope.AddComponent<ModularAvatarParameters>();
            parameters.parameters.Add(new ParameterConfig { nameOrPrefix = "Drive", remapTo = "ModuleDrive" });
            var first = CreateChild(scope, "Nested").AddComponent<ModularAvatarNativeFT>();
            first.EyeGaze = EyeGazeOverride.Both;
            first.FaceTrackingMeshes.Add(new AvatarObjectReference(replacedMesh.gameObject));
            first.BlendshapeSets.Add(Set("FirstSet"));
            first.ParameterBehaviors.Add(Behavior("Drive", BehaviorTarget.ForwardToAnimator));
            var literal = new ParameterBehavior
            {
                Target = BehaviorTarget.ApplyToBlendshape,
                AnimatorParameter = "Drive",
                TargetBlendshapeSet = "Drive",
                TargetBlendshape = "Drive",
                WeightBlendshapeSet = "Drive",
                Expression = "Voice * Viseme_aa",
            };
            literal.Inputs.Add(new BehaviorInput { InputName = "Voice", Invert = true });
            literal.Inputs.Add(new BehaviorInput { InputName = "Viseme_aa" });
            first.ParameterBehaviors.Add(literal);

            var second = CreateChild(source, "Second").AddComponent<ModularAvatarNativeFT>();
            second.ClearBaseConfiguration = clearBase;
            second.EyeGaze = EyeGazeOverride.Both;
            second.FaceTrackingMeshes.Add(new AvatarObjectReference { referencePath = "Replaced" });
            second.BlendshapeSets.Add(Set("SecondSet"));
            second.ParameterBehaviors.Add(Behavior("Drive", BehaviorTarget.ForwardToAnimator));
            replacementMesh.gameObject.AddComponent<ModularAvatarReplaceObject>().targetObject.Set(replacedMesh.gameObject);

            var avatar = TrackObject(Object.Instantiate(source));
            var descriptor = avatar.GetComponent<VRCAvatarDescriptor>();
            var builtBase = avatar.transform.Find("Base").GetComponent<SkinnedMeshRenderer>();
            var builtReplacement = avatar.transform.Find("Replacement").GetComponent<SkinnedMeshRenderer>();
            var original = EditorJsonUtility.ToJson(sourceDescriptor);
            ITestSupport.Instance.ProcessAvatar(avatar);

            Assert.That(descriptor.faceTrackingMeshes, Is.EqualTo(clearBase
                ? new[] { builtReplacement } : new[] { builtBase, builtReplacement }));
            Assert.That(descriptor.faceTrackingBlendshapesSetList.Select(x => x.setName), Is.EqualTo(clearBase
                ? new[] { "FirstSet", "SecondSet" } : new[] { "Base", "FirstSet", "SecondSet" }));
            Assert.That(descriptor.faceTrackingParameterBehaviors.Select(x => x.outputParameterName), Is.EqualTo(clearBase
                ? new[] { "ModuleDrive", "Drive", "Drive" } : new[] { "Drive", "ModuleDrive", "Drive", "Drive" }));
            Assert.That(descriptor.enableFaceTracking, Is.True);
            Assert.That(descriptor.customEyeLookSettings.eyeGazeMode,
                Is.EqualTo(VRCAvatarDescriptor.CustomEyeLookSettings.EyeGazeMode.Both));

            var builtLiteral = descriptor.faceTrackingParameterBehaviors[clearBase ? 1 : 2];
            Assert.That(builtLiteral.targetBlendSetName, Is.EqualTo("Drive"));
            Assert.That(builtLiteral.targetBlendshapeName, Is.EqualTo("Drive"));
            Assert.That(builtLiteral.weightBlendSetName, Is.EqualTo("Drive"));
            Assert.That(builtLiteral.customExpression, Is.EqualTo("Voice * Viseme_aa"));
            Assert.That(builtLiteral.inputTrackingKeyNames, Is.EqualTo(new[] { "Voice", "Viseme_aa" }));
            Assert.That(builtLiteral.inputInverted, Is.EqualTo(new[] { true, false }));
            Assert.That(EditorJsonUtility.ToJson(sourceDescriptor), Is.EqualTo(original), "Build preserves source descriptor.");
            Assert.That(first.ParameterBehaviors[0]!.AnimatorParameter, Is.EqualTo("Drive"), "Build preserves source binding.");
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ForwardBehaviorsUseTheAutoRenamedParameterInTheirOwnScope(bool prefix)
        {
            const string baseName = "LocalFaceTrackingDrive";
            var originalName = prefix ? baseName + "_SenderVelocityX" : baseName;
            var avatar = CreateAvatar(out var descriptor);
            AddModule("First");
            AddModule("Second");

            ITestSupport.Instance.ProcessAvatar(avatar);

            var fx = (AnimatorController)FindFxController(avatar).animatorController;
            var outputs = descriptor.faceTrackingParameterBehaviors.Select(behavior => behavior.outputParameterName)
                .ToArray();
            var first = OutputForLayer("First");
            var second = OutputForLayer("Second");
            Assert.That(first, Is.Not.EqualTo(originalName));
            Assert.That(second, Is.Not.EqualTo(originalName));
            Assert.That(first, Is.Not.EqualTo(second), "Separate modules must not share an auto-renamed parameter.");
            Assert.That(outputs, Is.EqualTo(new[] { first, second }));
            Assert.That(fx.parameters.Select(parameter => parameter.name), Does.Not.Contain(originalName));
            Assert.That(fx.parameters.Count(parameter => parameter.name == first), Is.EqualTo(1));
            Assert.That(fx.parameters.Count(parameter => parameter.name == second), Is.EqualTo(1));

            string OutputForLayer(string layerName) => fx.layers.Single(layer => layer.name == layerName)
                .stateMachine.defaultState.transitions.Single().conditions.Single().parameter;

            void AddModule(string name)
            {
                var module = CreateChild(avatar, name);
                module.AddComponent<ModularAvatarParameters>().parameters.Add(new ParameterConfig
                {
                    nameOrPrefix = baseName,
                    isPrefix = prefix,
                    internalParameter = true,
                });
                CreateChild(module, "Tracking").AddComponent<ModularAvatarNativeFT>().ParameterBehaviors
                    .Add(Behavior(originalName, BehaviorTarget.ForwardToAnimator));

                var controller = TrackObject(new AnimatorController());
                controller.AddParameter(originalName, AnimatorControllerParameterType.Float);
                var stateMachine = TrackObject(new AnimatorStateMachine());
                var idle = TrackObject(stateMachine.AddState("Idle"));
                var active = TrackObject(stateMachine.AddState("Active"));
                stateMachine.defaultState = idle;
                var transition = TrackObject(idle.AddTransition(active));
                transition.AddCondition(AnimatorConditionMode.Greater, 0.5f, originalName);
                controller.layers = new[]
                {
                    new AnimatorControllerLayer { name = name, defaultWeight = 1, stateMachine = stateMachine },
                };
                module.AddComponent<ModularAvatarMergeAnimator>().animator = controller;
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void OnlyEnabledClearRequestersClearBaseWithoutEnablingTracking(bool clearEnabled)
        {
            var root = CreateAvatar(out var descriptor);
            descriptor.enableFaceTracking = false;
            descriptor.lipSync = VRC_AvatarDescriptor.LipSyncStyle.Default;
            descriptor.enableEyeLook = false;
            descriptor.visemeDampenMode = VRCAvatarDescriptor.VisemeDampenMode.DampenTracking;
            descriptor.visemeDampenAmount = .7f;
            descriptor.faceTrackingMeshes = new List<SkinnedMeshRenderer> { AddRenderer(root, "Base") };
            descriptor.faceTrackingBlendshapesSetList = new List<VRCAvatarDescriptor.FaceTrackingBlendshapesSet> { NativeSet("Base") };
            descriptor.faceTrackingParameterBehaviors = new List<VRCAvatarDescriptor.FaceTrackingParameterBehavior> { NativeBehavior("Base") };

            var disabled = CreateChild(root, "Disabled").AddComponent<ModularAvatarNativeFT>();
            disabled.enabled = false;
            disabled.ClearBaseConfiguration = true;
            disabled.BlendshapeSets.Add(Set("Ignored"));
            var clear = CreateChild(root, "Clear").AddComponent<ModularAvatarNativeFT>();
            clear.ClearBaseConfiguration = true;
            clear.enabled = clearEnabled;
            clear.gameObject.SetActive(false);

            new NativeFacialTrackingConfigurationPass().TestExecute(CreateContext(root, WellKnownPlatforms.VRChatAvatar30));

            var expected = clearEnabled ? System.Array.Empty<string>() : new[] { "Base" };
            Assert.That(descriptor.faceTrackingMeshes.Select(mesh => mesh.name), Is.EqualTo(expected));
            Assert.That(descriptor.faceTrackingBlendshapesSetList.Select(set => set.setName), Is.EqualTo(expected));
            Assert.That(descriptor.faceTrackingParameterBehaviors.Select(behavior => behavior.outputParameterName),
                Is.EqualTo(expected));
            Assert.That(descriptor.enableFaceTracking, Is.False, "Clear-only binding must not enable tracking.");
            Assert.That(descriptor.lipSync, Is.EqualTo(VRC_AvatarDescriptor.LipSyncStyle.Default));
            Assert.That(descriptor.enableEyeLook, Is.False);
            Assert.That(descriptor.visemeDampenMode, Is.EqualTo(VRCAvatarDescriptor.VisemeDampenMode.DampenTracking));
            Assert.That(descriptor.visemeDampenAmount, Is.EqualTo(.7f));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void SetOnlyBindingClearsUnreplacedDescriptorCollectionsWhenRequested(bool clearBase)
        {
            var root = CreateAvatar(out var descriptor);
            var mesh = AddRenderer(root, "Base Mesh");
            descriptor.faceTrackingMeshes = new List<SkinnedMeshRenderer> { mesh };
            descriptor.faceTrackingBlendshapesSetList = new List<VRCAvatarDescriptor.FaceTrackingBlendshapesSet>
                { NativeSet("Base Set") };
            descriptor.faceTrackingParameterBehaviors = new List<VRCAvatarDescriptor.FaceTrackingParameterBehavior>
                { NativeBehavior("Base Output") };
            var binding = root.AddComponent<ModularAvatarNativeFT>();
            binding.ClearBaseConfiguration = clearBase;
            binding.BlendshapeSets.Add(Set("Added Set"));

            new NativeFacialTrackingConfigurationPass().TestExecute(CreateContext(root, WellKnownPlatforms.VRChatAvatar30));

            Assert.That(descriptor.faceTrackingMeshes,
                Is.EqualTo(clearBase ? System.Array.Empty<SkinnedMeshRenderer>() : new[] { mesh }));
            Assert.That(descriptor.faceTrackingBlendshapesSetList.Select(set => set.setName),
                Is.EqualTo(clearBase ? new[] { "Added Set" } : new[] { "Base Set", "Added Set" }));
            Assert.That(descriptor.faceTrackingParameterBehaviors.Select(behavior => behavior.outputParameterName),
                Is.EqualTo(clearBase ? System.Array.Empty<string>() : new[] { "Base Output" }));
        }

        [Test]
        public void ExplicitOverridesApplyWhileUnsetFollowerDoesNotChangeSourceValues()
        {
            var root = CreateAvatar(out var descriptor);
            descriptor.lipSync = VRC_AvatarDescriptor.LipSyncStyle.Default;
            descriptor.enableEyeLook = false;
            descriptor.customEyeLookSettings.eyeGazeMode = VRCAvatarDescriptor.CustomEyeLookSettings.EyeGazeMode.BoneRotation;
            var legacyEye = CreateChild(root, "Legacy Eye").transform;
            descriptor.customEyeLookSettings.leftEye = legacyEye;
            descriptor.useAllTrackingKeys = false;
            descriptor.visemeDampenMode = VRCAvatarDescriptor.VisemeDampenMode.DampenVisemes;
            descriptor.visemeDampenAmount = .9f;

            var source = CreateChild(root, "Source").AddComponent<ModularAvatarNativeFT>();
            source.MoveLipSyncToViseme = true;
            source.EyeGaze = EyeGazeOverride.Both;
            source.UseAllTrackingKeys = true;
            source.VisemeDampen = VisemeDampenOverride.None;
            source.VisemeDampenAmount = .25f;
            var follower = CreateChild(root, "Follower").AddComponent<ModularAvatarNativeFT>();
            follower.VisemeDampenAmount = .99f;

            new NativeFacialTrackingConfigurationPass().TestExecute(CreateContext(root, WellKnownPlatforms.VRChatAvatar30));

            Assert.That(descriptor.enableFaceTracking, Is.True);
            Assert.That(descriptor.lipSync, Is.EqualTo(VRC_AvatarDescriptor.LipSyncStyle.VisemeBlendShapeFaceTracking));
            Assert.That(descriptor.enableEyeLook, Is.True);
            Assert.That(descriptor.customEyeLookSettings.eyeGazeMode,
                Is.EqualTo(VRCAvatarDescriptor.CustomEyeLookSettings.EyeGazeMode.Both));
            Assert.That(descriptor.customEyeLookSettings.leftEye, Is.SameAs(legacyEye));
            Assert.That(descriptor.useAllTrackingKeys, Is.True);
            Assert.That(descriptor.visemeDampenMode, Is.EqualTo(VRCAvatarDescriptor.VisemeDampenMode.None));
            Assert.That(descriptor.visemeDampenAmount, Is.EqualTo(.25f));
        }

        [Test]
        public void ConflictingEyeGazeReportsAllSourcesAndDoesNotWriteDescriptor()
        {
            var root = CreateAvatar(out var descriptor);
            descriptor.faceTrackingBlendshapesSetList = new List<VRCAvatarDescriptor.FaceTrackingBlendshapesSet> { NativeSet("Unchanged") };
            var face = CreateChild(root, "Face").AddComponent<ModularAvatarNativeFT>();
            face.EyeGaze = EyeGazeOverride.FaceTracking;
            face.ClearBaseConfiguration = true;
            var both = CreateChild(root, "Both").AddComponent<ModularAvatarNativeFT>();
            both.EyeGaze = EyeGazeOverride.Both;
            var original = EditorJsonUtility.ToJson(descriptor);

            using (new ObjectRegistryScope(new ObjectRegistry(root.transform)))
            {
                var errors = ErrorReport.CaptureErrors(() =>
                    new NativeFacialTrackingConfigurationPass().TestExecute(CreateContext(root, WellKnownPlatforms.VRChatAvatar30)));
                var error = errors.Select(e => e.TheError).OfType<SimpleError>().Single(e =>
                    e.TitleKey == "error.native_facial_tracking.eye_gaze_conflict");
                Assert.That(error.Severity, Is.EqualTo(ErrorSeverity.Error));
                Assert.That(error.References.Select(reference => reference.Object), Is.EquivalentTo(new Object[] { face, both }),
                    "The conflict identifies every conflicting component.");
            }
            Assert.That(EditorJsonUtility.ToJson(descriptor), Is.EqualTo(original),
                "Conflicts must leave descriptor fields and collections untouched.");
        }

        [TestCase(false, true, 3)]
        [TestCase(true, true, 2)]
        [TestCase(true, false, 1)]
        public void DuplicateSetNamesWarnWithOnlyTheContributingSources(bool clearBase, bool secondEnabled,
            int expectedSetCount)
        {
            var root = CreateAvatar(out var descriptor);
            descriptor.faceTrackingBlendshapesSetList = new List<VRCAvatarDescriptor.FaceTrackingBlendshapesSet>
            {
                NativeSet("unnamed1")
            };
            var first = CreateChild(root, "First").AddComponent<ModularAvatarNativeFT>();
            var second = CreateChild(root, "Second").AddComponent<ModularAvatarNativeFT>();
            first.ClearBaseConfiguration = clearBase;
            first.BlendshapeSets.Add(Set("unnamed1"));
            second.BlendshapeSets.Add(Set("unnamed1"));
            second.enabled = secondEnabled;

            var context = CreateContext(root, WellKnownPlatforms.VRChatAvatar30);
            using var scope = new ObjectRegistryScope(new ObjectRegistry(root.transform));
            var warnings = ErrorReport.CaptureErrors(() => NativeFacialTrackingConfigurationPass.Instance.TestExecute(context))
                .Select(e => e.TheError).OfType<SimpleError>()
                .Where(e => e.TitleKey == "error.native_facial_tracking.duplicate_set_name").ToArray();
            if (expectedSetCount == 1)
            {
                Assert.That(warnings, Is.Empty);
            }
            else
            {
                var warning = warnings.Single();
                Assert.That(warning.Severity, Is.EqualTo(ErrorSeverity.NonFatal));
                Assert.That(warning.TitleSubst[0], Is.EqualTo("unnamed1"));
                var expected = clearBase ? new Object[] { first, second } : new Object[] { descriptor, first, second };
                Assert.That(warning.References.Select(reference => reference.Object), Is.EquivalentTo(expected));
            }
            Assert.That(descriptor.faceTrackingBlendshapesSetList.Select(set => set.setName),
                Is.EqualTo(Enumerable.Repeat("unnamed1", expectedSetCount)));
        }

        [TestCase(16)]
        [TestCase(17)]
        public void MeshLimitWarnsOnlyForMoreThanSixteenDistinctRenderers(int count)
        {
            var root = CreateAvatar(out var descriptor);
            var baseMesh = AddRenderer(root, "Base");
            var destroyedMesh = AddRenderer(root, "Destroyed");
            descriptor.faceTrackingMeshes = new List<SkinnedMeshRenderer> { baseMesh, baseMesh, null!, destroyedMesh };
            var expected = new List<SkinnedMeshRenderer> { baseMesh };
            var first = CreateChild(root, "First").AddComponent<ModularAvatarNativeFT>();
            var second = CreateChild(root, "Second").AddComponent<ModularAvatarNativeFT>();
            for (var i = 1; i < count; i++)
            {
                var renderer = AddRenderer(root, $"Mesh {i}");
                expected.Add(renderer);
                (i < 9 ? first : second).FaceTrackingMeshes.Add(new AvatarObjectReference(renderer.gameObject));
            }

            var context = CreateContext(root, WellKnownPlatforms.VRChatAvatar30);
            using var scope = new ObjectRegistryScope(new ObjectRegistry(root.transform));
            var warnings = ErrorReport.CaptureErrors(() =>
                {
                    NativeFacialTrackingConfigurationPass.Instance.TestExecute(context);
                    Object.DestroyImmediate(destroyedMesh);
                    NativeFacialTrackingMeshDedupPass.Instance.TestExecute(context);
                })
                .Select(e => e.TheError).OfType<SimpleError>()
                .Where(e => e.TitleKey == "error.native_facial_tracking.mesh_limit_exceeded").ToArray();
            if (count == 16)
            {
                Assert.That(warnings, Is.Empty);
            }
            else
            {
                var warning = warnings.Single();
                Assert.That(warning.Severity, Is.EqualTo(ErrorSeverity.NonFatal));
                Assert.That(warning.TitleSubst[0], Is.EqualTo("17"));
                Assert.That(warning.References.Select(reference => reference.Object), Does.Contain(descriptor));
            }
            Assert.That(descriptor.faceTrackingMeshes, Is.EqualTo(expected));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void MeshCompactionRequiresAValidRendererContribution(bool validReference)
        {
            var root = CreateAvatar(out var descriptor);
            var baseMesh = AddRenderer(root, "Base");
            descriptor.faceTrackingMeshes = new List<SkinnedMeshRenderer> { baseMesh, null!, baseMesh };
            var binding = CreateChild(root, "Tracking").AddComponent<ModularAvatarNativeFT>();
            var target = validReference ? baseMesh.gameObject : CreateChild(root, "No Renderer");
            binding.FaceTrackingMeshes.Add(new AvatarObjectReference(target));

            var context = CreateContext(root, WellKnownPlatforms.VRChatAvatar30);
            NativeFacialTrackingConfigurationPass.Instance.TestExecute(context);
            NativeFacialTrackingMeshDedupPass.Instance.TestExecute(context);

            Assert.That(descriptor.faceTrackingMeshes, Is.EqualTo(validReference
                ? new[] { baseMesh }
                : new[] { baseMesh, null, baseMesh }));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void CompactsFinalMeshListAfterReplacementDestroysOnlyContributor(bool replacementHasRenderer)
        {
            var root = CreateAvatar(out var descriptor);
            var replaced = AddRenderer(root, "Replaced");
            var binding = replaced.gameObject.AddComponent<ModularAvatarNativeFT>();
            binding.FaceTrackingMeshes.Add(new AvatarObjectReference(replaced.gameObject));
            var replacement = CreateChild(root, "Replacement");
            replacement.AddComponent<ModularAvatarReplaceObject>().targetObject.Set(replaced.gameObject);
            var expected = replacementHasRenderer
                ? new[] { replacement.AddComponent<SkinnedMeshRenderer>() }
                : Array.Empty<SkinnedMeshRenderer>();
            if (replacementHasRenderer) expected[0].sharedMesh = replaced.sharedMesh;
            descriptor.faceTrackingMeshes = new List<SkinnedMeshRenderer>(expected);

            var context = CreateContext(root, WellKnownPlatforms.VRChatAvatar30);
            context.ActivateExtensionContextRecursive<nadena.dev.ndmf.animator.AnimatorServicesContext>();
            NativeFacialTrackingConfigurationPass.Instance.TestExecute(context);
            new ReplaceObjectPass(context).Process();
            Assert.That(binding == null, Is.True, "Replacement destroys the only contributing binding.");
            NativeFacialTrackingMeshDedupPass.Instance.TestExecute(context);

            Assert.That(descriptor.faceTrackingMeshes, Is.EqualTo(expected));
        }

        [Test]
        public void DescriptorImportReplacesSetsInDescriptorOrder()
        {
            var root = CreateAvatar(out var descriptor);
            var component = root.AddComponent<ModularAvatarNativeFT>();
            var first = Set("First");
            var second = Set("Second");
            component.BlendshapeSets.Add(first);
            component.BlendshapeSets.Add(second);
            descriptor.faceTrackingBlendshapesSetList = new List<VRCAvatarDescriptor.FaceTrackingBlendshapesSet>
            {
                NativeSet("Second"), NativeSet("First"), NativeSet("Second"),
            };
            descriptor.faceTrackingBlendshapesSetList[0].setWeight = .4f;

            Assert.That(NativeFacialTrackingConfigurationConverter.ImportFromDescriptor(descriptor, component, out var error),
                Is.True, error);
            var imported = component.BlendshapeSets;
            Assert.That(imported.Select(set => set!.Name), Is.EqualTo(new[] { "Second", "First", "Second" }));
            Assert.That(imported[0], Is.Not.SameAs(second).And.Not.SameAs(imported[2]));
            Assert.That(imported[1], Is.Not.SameAs(first));
            Assert.That(imported[0]!.DefaultWeight, Is.EqualTo(.4f));
            Assert.That(second.DefaultWeight, Is.EqualTo(1));
        }

        [Test]
        public void ImportingDescriptorDefaultsDoesNotEnableFaceTracking()
        {
            var root = CreateAvatar(out var descriptor);
            descriptor.enableFaceTracking = false;
            descriptor.enableEyeLook = false;
            descriptor.lipSync = VRC_AvatarDescriptor.LipSyncStyle.Default;
            descriptor.useAllTrackingKeys = false;
            descriptor.visemeDampenMode = VRCAvatarDescriptor.VisemeDampenMode.None;
            descriptor.faceTrackingMeshes = new List<SkinnedMeshRenderer>();
            descriptor.faceTrackingBlendshapesSetList = new List<VRCAvatarDescriptor.FaceTrackingBlendshapesSet>();
            descriptor.faceTrackingParameterBehaviors = new List<VRCAvatarDescriptor.FaceTrackingParameterBehavior>();
            var component = root.AddComponent<ModularAvatarNativeFT>();
            component.VisemeDampen = VisemeDampenOverride.DampenTracking;

            Assert.That(NativeFacialTrackingConfigurationConverter.ImportFromDescriptor(descriptor, component, out var error),
                Is.True, error);
            NativeFacialTrackingConfigurationPass.Instance.TestExecute(CreateContext(root, WellKnownPlatforms.VRChatAvatar30));
            Assert.That(descriptor.enableFaceTracking, Is.False);
            Assert.That(NativeFacialTrackingConfigurationConverter.ExportToDescriptor(component, descriptor, out error, out _),
                Is.True, error);
            Assert.That(descriptor.enableFaceTracking, Is.False);
        }

        [Test]
        public void ReorderingPrefabManagedReferenceListsKeepsInstanceOverridesWithTheirRecords()
        {
            const string prefabFolder = "Assets/ZZZ_Temp";
            if (!AssetDatabase.IsValidFolder(prefabFolder))
                AssetDatabase.CreateFolder("Assets", "ZZZ_Temp");
            var prefabPath = AssetDatabase.GenerateUniqueAssetPath($"{prefabFolder}/NativeFaceTrackingReorderOverrides.prefab");

            var source = CreateAvatar(out _);
            var sourceConfiguration = source.AddComponent<ModularAvatarNativeFT>();
            sourceConfiguration.BlendshapeSets.AddRange(new[]
            {
                SetWithJaw("First Set", "First Mapping"),
                SetWithJaw("Second Set", "Second Mapping"),
            });
            sourceConfiguration.ParameterBehaviors.AddRange(new[]
            {
                Behavior("First Behavior", BehaviorTarget.ForwardToAnimator),
                Behavior("Second Behavior", BehaviorTarget.ForwardToAnimator),
            });

            var prefab = PrefabUtility.SaveAsPrefabAsset(source, prefabPath);
            var instance = TrackObject((GameObject)PrefabUtility.InstantiatePrefab(prefab));
            var configuration = instance.GetComponent<ModularAvatarNativeFT>();
            using (var serialized = new SerializedObject(configuration))
            {
                serialized.FindProperty($"{nameof(ModularAvatarNativeFT.m_blendshapeSets)}.Array.data[1].{nameof(BlendshapeSet.m_mappings)}.Array.data[0].{nameof(BlendshapeMapping.m_blendshapeName)}").stringValue =
                    "Second Mapping Override";
                serialized.FindProperty($"{nameof(ModularAvatarNativeFT.m_parameterBehaviors)}.Array.data[1].{nameof(ParameterBehavior.m_animatorParameter)}").stringValue =
                    "Second Behavior Override";
                serialized.ApplyModifiedProperties();
            }

            try
            {
                var prefabContents = PrefabUtility.LoadPrefabContents(prefabPath);
                try
                {
                    var prefabConfiguration = prefabContents.GetComponent<ModularAvatarNativeFT>();
                    using var serialized = new SerializedObject(prefabConfiguration);
                    Assert.That(serialized.FindProperty(nameof(ModularAvatarNativeFT.m_blendshapeSets)).MoveArrayElement(1, 0), Is.True);
                    Assert.That(serialized.FindProperty(nameof(ModularAvatarNativeFT.m_parameterBehaviors)).MoveArrayElement(1, 0), Is.True);
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                    PrefabUtility.SaveAsPrefabAsset(prefabContents, prefabPath);
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(prefabContents);
                }

                Assert.That(configuration.BlendshapeSets.Select(set => set!.Name),
                    Is.EqualTo(new[] { "Second Set", "First Set" }));
                Assert.That(configuration.BlendshapeSets[0]!.Mappings[0]!.BlendshapeName,
                    Is.EqualTo("Second Mapping Override"));
                Assert.That(configuration.BlendshapeSets[1]!.Mappings[0]!.BlendshapeName,
                    Is.EqualTo("First Mapping"));
                Assert.That(configuration.ParameterBehaviors.Select(behavior => behavior!.AnimatorParameter),
                    Is.EqualTo(new[] { "Second Behavior Override", "First Behavior" }));
            }
            finally
            {
                Assert.That(AssetDatabase.DeleteAsset(prefabPath), Is.True);
                Assert.That(AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath), Is.Null,
                    "The temporary prefab must be cleaned up.");
            }
        }

        [Test]
        public void DescriptorCopyRoundTripsPayloadReplacesAndRejectsInvalidMeshesWithoutMutation()
        {
            var root = CreateAvatar(out var sourceDescriptor);
            var renderer = AddRenderer(root, "Face");
            const string tracking = "JawOpen";
            const string viseme = "Viseme_aa";
            var jaw = (int)VRCAvatarDescriptor.FaceTrackingKey.JawOpen;
            var aa = (int)VRC_AvatarDescriptor.Viseme.aa;
            var trackingNames = new string[jaw + 1];
            var trackingWeights = Enumerable.Repeat(1f, jaw + 1).ToArray();
            var visemeNames = new string[aa + 1];
            var visemeWeights = Enumerable.Repeat(1f, aa + 1).ToArray();
            trackingNames[jaw] = "Track";
            trackingWeights[jaw] = .6f;
            visemeNames[aa] = "Viseme";
            visemeWeights[aa] = .7f;
            sourceDescriptor.faceTrackingMeshes = new List<SkinnedMeshRenderer> { renderer };
            sourceDescriptor.faceTrackingBlendshapesSetList = new List<VRCAvatarDescriptor.FaceTrackingBlendshapesSet>
            {
                new()
                {
                    setName = "Native",
                    setWeight = .4f,
                    faceTrackingBlendshapeNames = trackingNames,
                    faceTrackingBlendshapeMultipliers = trackingWeights,
                    visemeBlendshapeNames = visemeNames,
                    visemeBlendshapeMultipliers = visemeWeights,
                },
            };
            sourceDescriptor.faceTrackingParameterBehaviors = new List<VRCAvatarDescriptor.FaceTrackingParameterBehavior>
            {
                new()
                {
                    targetMode = VRCAvatarDescriptor.ParameterBehaviorTargetMode.ForwardToAnimator,
                    outputParameterName = "RawForward",
                    inputTrackingKeys = new[]
                    {
                        (int)VRCAvatarDescriptor.FaceTrackingKey.Max,
                        VRCAvatarDescriptor.FaceTrackingVisemeInputStart + aa,
                    },
                    inputTrackingKeyNames = new[] { "Voice", viseme },
                    inputInverted = new[] { true, false },
                    combineMode = VRCAvatarDescriptor.ParameterBehaviorCombineMode.Custom,
                    customExpression = "Voice + Viseme_aa",
                },
                new()
                {
                    targetMode = VRCAvatarDescriptor.ParameterBehaviorTargetMode.LimitBlendshapeMax,
                    targetBlendSetName = "Set",
                    targetBlendshapeName = "Shape",
                    weightBlendSetName = "Weight",
                },
            };
            sourceDescriptor.lipSync = VRC_AvatarDescriptor.LipSyncStyle.VisemeBlendShapeFaceTracking;
            sourceDescriptor.enableEyeLook = true;
            sourceDescriptor.customEyeLookSettings.eyeGazeMode = VRCAvatarDescriptor.CustomEyeLookSettings.EyeGazeMode.FaceTracking;
            sourceDescriptor.useAllTrackingKeys = true;
            sourceDescriptor.visemeDampenMode = VRCAvatarDescriptor.VisemeDampenMode.DampenTracking;
            sourceDescriptor.visemeDampenAmount = .3f;

            var component = root.AddComponent<ModularAvatarNativeFT>();
            component.ClearBaseConfiguration = true;
            var mappingInputNames = NativeFacialTrackingConfigurationConverter.MappingInputNames;
            var trackingIndex = Array.IndexOf(mappingInputNames, tracking);
            var visemeIndex = Array.IndexOf(mappingInputNames, viseme);
            Assert.That(trackingIndex, Is.GreaterThanOrEqualTo(0));
            Assert.That(visemeIndex, Is.GreaterThanOrEqualTo(0));
            Assert.That(NativeFacialTrackingConfigurationConverter.ImportFromDescriptor(sourceDescriptor, component, out var importError),
                Is.True, importError);
            Assert.That(component.BlendshapeSets.Single()!.Mappings.Select(x => x!.InputName), Is.EqualTo(mappingInputNames));
            Assert.That(component.BlendshapeSets.Single()!.Mappings[trackingIndex]!.BlendshapeName, Is.EqualTo("Track"));
            Assert.That(component.BlendshapeSets.Single()!.Mappings[trackingIndex]!.Multiplier, Is.EqualTo(.6f));
            Assert.That(component.BlendshapeSets.Single()!.Mappings[visemeIndex]!.BlendshapeName, Is.EqualTo("Viseme"));
            Assert.That(component.BlendshapeSets.Single()!.Mappings[visemeIndex]!.Multiplier, Is.EqualTo(.7f));
            Assert.That(component.ParameterBehaviors[0]!.Inputs.Select(x => x!.InputName), Is.EqualTo(new[] { "Voice", viseme }));
            Assert.That(component.ParameterBehaviors[0]!.Inputs[0]!.Invert, Is.True);
            Assert.That(component.MoveLipSyncToViseme, Is.True);
            Assert.That(component.EyeGaze, Is.EqualTo(EyeGazeOverride.FaceTracking));
            Assert.That(component.UseAllTrackingKeys, Is.True);
            Assert.That(component.VisemeDampen, Is.EqualTo(VisemeDampenOverride.DampenTracking));
            Assert.That(component.VisemeDampenAmount, Is.EqualTo(.3f));
            Assert.That(component.ClearBaseConfiguration, Is.True, "Import preserves the component's build clear flag.");
            var sparseMappings = new List<BlendshapeMapping?>
            {
                new() { InputName = tracking, BlendshapeName = "Edited", Multiplier = .1f },
                new() { InputName = "UnknownKey", BlendshapeName = "Legacy", Multiplier = .2f },
                new() { InputName = "EyeClosedRight", BlendshapeName = "ExistingEye", Multiplier = .3f },
            };
            component.BlendshapeSets[0]!.Mappings = sparseMappings;
            Assert.That(sourceDescriptor.faceTrackingBlendshapesSetList[0].faceTrackingBlendshapeNames[jaw], Is.EqualTo("Track"));
            Assert.That(NativeFacialTrackingConfigurationConverter.ImportFromDescriptor(sourceDescriptor, component, out importError),
                Is.True, importError);
            var reimportedMappings = component.BlendshapeSets.Single()!.Mappings;
            Assert.That(reimportedMappings.Select(mapping => mapping!.InputName), Is.EqualTo(mappingInputNames));
            Assert.That(reimportedMappings[trackingIndex]!.BlendshapeName, Is.EqualTo("Track"));
            Assert.That(reimportedMappings[visemeIndex]!.BlendshapeName, Is.EqualTo("Viseme"));
            Assert.That(reimportedMappings.Count(mapping => !string.IsNullOrEmpty(mapping!.BlendshapeName)), Is.EqualTo(2));

            sourceDescriptor.faceTrackingBlendshapesSetList = new List<VRCAvatarDescriptor.FaceTrackingBlendshapesSet>
            {
                NativeSet("Old"),
            };
            sourceDescriptor.enableFaceTracking = false;
            sourceDescriptor.visemeDampenMode = VRCAvatarDescriptor.VisemeDampenMode.None;
            sourceDescriptor.visemeDampenAmount = 0;
            Assert.That(NativeFacialTrackingConfigurationConverter.ExportToDescriptor(component, sourceDescriptor,
                out var exportError, out _),
                Is.True, exportError);
            var exported = sourceDescriptor.faceTrackingParameterBehaviors[0];
            Assert.That(exported.targetMode, Is.EqualTo(VRCAvatarDescriptor.ParameterBehaviorTargetMode.ForwardToAnimator));
            Assert.That(exported.outputParameterName, Is.EqualTo("RawForward"));
            Assert.That(exported.inputTrackingKeys, Is.EqualTo(new[]
            {
                (int)VRCAvatarDescriptor.FaceTrackingKey.Max,
                VRCAvatarDescriptor.FaceTrackingVisemeInputStart + aa,
            }));
            Assert.That(exported.inputTrackingKeyNames, Is.EqualTo(new[] { "Voice", viseme }));
            Assert.That(exported.inputInverted, Is.EqualTo(new[] { true, false }));
            Assert.That(exported.combineMode, Is.EqualTo(VRCAvatarDescriptor.ParameterBehaviorCombineMode.Custom));
            Assert.That(exported.customExpression, Is.EqualTo("Voice + Viseme_aa"));
            var exportedSet = sourceDescriptor.faceTrackingBlendshapesSetList.Single();
            Assert.That(exportedSet.setName, Is.EqualTo("Native"));
            Assert.That(exportedSet.setWeight, Is.EqualTo(.4f));
            Assert.That(exportedSet.faceTrackingBlendshapeNames[jaw], Is.EqualTo("Track"));
            Assert.That(exportedSet.faceTrackingBlendshapeMultipliers[jaw], Is.EqualTo(.6f));
            Assert.That(exportedSet.visemeBlendshapeNames[aa], Is.EqualTo("Viseme"));
            Assert.That(exportedSet.visemeBlendshapeMultipliers[aa], Is.EqualTo(.7f));
            var limit = sourceDescriptor.faceTrackingParameterBehaviors[1];
            Assert.That(limit.targetMode, Is.EqualTo(VRCAvatarDescriptor.ParameterBehaviorTargetMode.LimitBlendshapeMax));
            Assert.That(limit.targetBlendSetName, Is.EqualTo("Set"));
            Assert.That(limit.targetBlendshapeName, Is.EqualTo("Shape"));
            Assert.That(limit.weightBlendSetName, Is.EqualTo("Weight"));
            Assert.That(sourceDescriptor.faceTrackingMeshes.Single(), Is.SameAs(renderer));
            Assert.That(sourceDescriptor.enableFaceTracking, Is.True);
            Assert.That(sourceDescriptor.visemeDampenMode, Is.EqualTo(VRCAvatarDescriptor.VisemeDampenMode.DampenTracking));
            Assert.That(sourceDescriptor.visemeDampenAmount, Is.EqualTo(.3f));

            component.BlendshapeSets.Clear();
            Assert.That(NativeFacialTrackingConfigurationConverter.ExportToDescriptor(component, sourceDescriptor, out exportError, out _),
                Is.True, exportError);
            Assert.That(sourceDescriptor.faceTrackingBlendshapesSetList, Is.Empty, "Export replaces rather than appends.");
            sourceDescriptor.faceTrackingParameterBehaviors[0].outputParameterName = "Changed";
            Assert.That(component.ParameterBehaviors[0]!.AnimatorParameter, Is.EqualTo("RawForward"), "Copies do not alias source rows.");

            var invalid = TrackObject(new GameObject("Outside"));
            component.FaceTrackingMeshes = new List<AvatarObjectReference?> { new(invalid) };
            var originalDescriptor = EditorJsonUtility.ToJson(sourceDescriptor);
            Assert.That(NativeFacialTrackingConfigurationConverter.ExportToDescriptor(component, sourceDescriptor,
                out exportError, out var overLimitInputCount), Is.False);
            Assert.That(exportError, Is.Not.Empty);
            Assert.That(overLimitInputCount, Is.Zero);
            Assert.That(EditorJsonUtility.ToJson(sourceDescriptor), Is.EqualTo(originalDescriptor),
                "Invalid mesh preflight must not mutate the descriptor.");
            sourceDescriptor.faceTrackingMeshes.Add(invalid.AddComponent<SkinnedMeshRenderer>());
            var retainedSet = Set("Still Here");
            retainedSet.DefaultWeight = .25f;
            component.BlendshapeSets.Add(retainedSet);
            var replacementSet = NativeSet("Still Here");
            replacementSet.setWeight = .9f;
            sourceDescriptor.faceTrackingBlendshapesSetList.Add(replacementSet);
            var originalBinding = EditorJsonUtility.ToJson(component);
            Assert.That(NativeFacialTrackingConfigurationConverter.ImportFromDescriptor(sourceDescriptor, component, out importError), Is.False);
            Assert.That(importError, Is.Not.Empty);
            Assert.That(EditorJsonUtility.ToJson(component), Is.EqualTo(originalBinding),
                "Unrepresentable native mesh preflight must not mutate the binding.");
        }

    }
}
#endif
