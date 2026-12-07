#if MA_VRCSDK3_AVATARS_3_10_6_OR_NEWER
#nullable enable

using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using nadena.dev.modular_avatar.core;
using nadena.dev.modular_avatar.core.editor;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using VRC.SDK3.Avatars.Components;
using VRC.SDKBase;
using static nadena.dev.modular_avatar.core.ModularAvatarNativeFT;
using static nadena.dev.modular_avatar.core.editor.NativeFacialTrackingEditor;
using Object = UnityEngine.Object;

namespace nadena.dev.modular_avatar.test.Tests
{
    public partial class NativeFacialTrackingInspectorTests : NativeFTTestBase
    {
        [Test]
        public void CopyFromDescriptorReplacesAnOverriddenPrefabSetAndCanBeUndone()
        {
            var source = CreateAvatar(out var descriptor);
            source.AddComponent<ModularAvatarNativeFT>().BlendshapeSets.Add(SetWithJaw("Face", "PrefabJaw"));
            descriptor.faceTrackingBlendshapesSetList = new List<VRCAvatarDescriptor.FaceTrackingBlendshapesSet>
            {
                NativeFacialTrackingConfigurationConverter.ToNativeSet(SetWithJaw("Face", "ImportedJaw")),
            };
            var path = StableRowsPrefabPath("ImportReplacement");
            var prefab = PrefabUtility.SaveAsPrefabAsset(source, path);
            var avatar = TrackObject((GameObject)PrefabUtility.InstantiatePrefab(prefab));
            var binding = avatar.GetComponent<ModularAvatarNativeFT>();
            var editor = Editor.CreateEditor(binding);
            try
            {
                using var serialized = new SerializedObject(binding);
                var sets = serialized.FindProperty(nameof(ModularAvatarNativeFT.m_blendshapeSets));
                var set = sets.GetArrayElementAtIndex(0);
                var oldId = set.managedReferenceId;
                set.FindPropertyRelative(nameof(BlendshapeSet.m_mappings)).GetArrayElementAtIndex(0)
                    .FindPropertyRelative(nameof(BlendshapeMapping.m_blendshapeName)).stringValue = "OverriddenJaw";
                serialized.ApplyModifiedPropertiesWithoutUndo();

                editor.CreateInspectorGUI();
                typeof(NativeFacialTrackingEditor).GetMethod("CopyConfiguration", BindingFlags.Instance | BindingFlags.NonPublic)
                    .Invoke(editor, new object[] { true, avatar.GetComponent<VRCAvatarDescriptor>(), "Import face tracking" });

                Assert.That(JawName(binding), Is.EqualTo("ImportedJaw"));
                serialized.Update();
                Assert.That(sets.GetArrayElementAtIndex(0).managedReferenceId, Is.Not.EqualTo(oldId));
                Assert.That(JawName(prefab.GetComponent<ModularAvatarNativeFT>()), Is.EqualTo("PrefabJaw"));

                Undo.FlushUndoRecordObjects();
                Undo.IncrementCurrentGroup();
                Undo.PerformUndo();
                Assert.That(JawName(binding), Is.EqualTo("OverriddenJaw"));
                Undo.PerformRedo();
                Assert.That(JawName(binding), Is.EqualTo("ImportedJaw"));
            }
            finally
            {
                Undo.ClearUndo(binding);
                Object.DestroyImmediate(editor);
                AssetDatabase.DeleteAsset(path);
            }

            static string JawName(ModularAvatarNativeFT component) => component.BlendshapeSets.Single()!.Mappings
                .Single(mapping => mapping!.InputName == "JawOpen")!.BlendshapeName;
        }

        [Test]
        public void AutoFillPreservesManualMappingsAndFindsCanonicalVisemes()
        {
            var root = CreateAvatar(out _);
            var renderer = AddRenderer(root, "Face", "JawOpen", "vrc.v_aa", "Unmatched");
            var component = root.AddComponent<ModularAvatarNativeFT>();
            component.BlendshapeSets.Add(new BlendshapeSet
            {
                Name = "Set",
                Mappings = new List<BlendshapeMapping?>
                {
                    new() { InputName = "JawOpen", BlendshapeName = "Manual", Multiplier = .6f },
                },
            });
            var serialized = new SerializedObject(component);
            var mappings = serialized.FindProperty(nameof(ModularAvatarNativeFT.m_blendshapeSets)).GetArrayElementAtIndex(0).FindPropertyRelative(nameof(BlendshapeSet.m_mappings));

            NativeFacialTrackingEditor.AutoFill(mappings, new[] { renderer }, "");
            serialized.ApplyModifiedPropertiesWithoutUndo();

            Assert.That(component.BlendshapeSets[0]!.Mappings.Select(mapping => mapping!.InputName),
                Is.EqualTo(new[] { "JawOpen", "Viseme_aa" }),
                "Autofill must append only mappings it authors, without backfilling sparse slots.");
            Assert.That(component.BlendshapeSets[0]!.Mappings.Single(m => m!.InputName == "JawOpen")!.BlendshapeName,
                Is.EqualTo("Manual"), "Autofill must preserve authored mappings.");
            Assert.That(component.BlendshapeSets[0]!.Mappings.Single(m => m!.InputName == "JawOpen")!.Multiplier,
                Is.EqualTo(.6f));
            Assert.That(component.BlendshapeSets[0]!.Mappings.Single(m => m!.InputName == "Viseme_aa")!.BlendshapeName,
                Is.EqualTo("vrc.v_aa"));
            Assert.That(component.BlendshapeSets[0]!.Mappings.Single(m => m!.InputName == "Viseme_aa")!.Multiplier,
                Is.EqualTo(1));
            Assert.That(component.BlendshapeSets[0]!.Mappings.Any(m => m!.BlendshapeName == "Unmatched"), Is.False);
        }

        [TestCase("")]
        [TestCase("First")]
        public void MappingProjectionAndEditsPreserveSparseAuthoredData(string firstDuplicateName)
        {
            var root = CreateAvatar(out _);
            var component = root.AddComponent<ModularAvatarNativeFT>();
            var set = new BlendshapeSet
            {
                Name = "Set",
                Mappings = new List<BlendshapeMapping?>
                {
                    new() { InputName = "JawOpen", BlendshapeName = "ManualJaw", Multiplier = .6f },
                    new() { InputName = "UnknownKey", BlendshapeName = "Legacy", Multiplier = .4f },
                    new() { InputName = "EyeClosedRight", BlendshapeName = firstDuplicateName, Multiplier = .2f },
                    new() { InputName = "EyeClosedRight", BlendshapeName = "Effective", Multiplier = .8f },
                    new() { InputName = "EyeClosedLeft", Multiplier = .5f },
                },
            };
            component.BlendshapeSets.Add(set);
            var mappingInputNames = NativeFacialTrackingConfigurationConverter.MappingInputNames;
            var sparseMappingCount = set.Mappings.Count;
            var original = EditorJsonUtility.ToJson(component);

            var roots = BuildMappingRoots(set, "");
            var canonical = MappingLeaves(roots).Where(row => row.Key != "UnknownKey").ToList();
            Assert.That(canonical.Select(row => row.Key).Distinct(), Is.EquivalentTo(
                mappingInputNames));
            var jaw = canonical.Single(row => row.Key == "JawOpen");
            Assert.That(jaw.Blendshape, Is.EqualTo("ManualJaw"));
            Assert.That(jaw.Multiplier, Is.EqualTo(.6f));
            var duplicates = MappingLeaves(roots).Where(row => row.Key == "EyeClosedRight").ToList();
            Assert.That(duplicates, Has.Count.EqualTo(2));
            Assert.That(duplicates.Select(row => row.Ordinal), Is.EqualTo(new[] { 2, 3 }));
            Assert.That(duplicates.Select(row => row.DuplicateLocked), Is.All.True);
            Assert.That(duplicates.Select(row => row.Blendshape), Is.EqualTo(new[] { firstDuplicateName, "Effective" }));
            var eyes = MappingLeaves(roots.Where(root => root.data.Category == ShapeCategory.Eyes)).ToList();
            Assert.That(eyes.FindIndex(row => row.Ordinal == 3),
                Is.EqualTo(eyes.FindIndex(row => row.Ordinal == 2) + 1),
                "Known duplicates remain adjacent in their normal category.");
            var unknown = MappingLeaves(roots).Single(row => row.Key == "UnknownKey");
            Assert.That(unknown.Category, Is.EqualTo(ShapeCategory.Other));
            Assert.That(unknown.Ordinal, Is.EqualTo(1));
            Assert.That(EditorJsonUtility.ToJson(component), Is.EqualTo(original), "Projection must not mutate data.");

            var search = BuildMappingRoots(set, "manualjaw");
            Assert.That(search.Select(root => root.data.Category), Is.EqualTo(new[] { ShapeCategory.Jaw }));
            Assert.That(MappingLeaves(search).Select(row => row.Key), Is.EqualTo(new[] { "JawOpen" }));
            Assert.That(roots.Select(root => root.data.Category), Does.Contain(ShapeCategory.Visemes));
            var configured = MappingLeaves(BuildMappingRoots(set, "", configuredOnly: true));
            Assert.That(configured.Select(row => row.Blendshape),
                Is.EquivalentTo(new[] { "ManualJaw", "Legacy", "Effective", firstDuplicateName }
                    .Where(name => name.Length > 0)));
            Assert.That(MappingLeaves(BuildMappingRoots(set, "manualjaw", configuredOnly: true)).Select(row => row.Key),
                Is.EqualTo(new[] { "JawOpen" }));
            Assert.That(BuildMappingRoots(set, "EyeClosedLeft", configuredOnly: true), Is.Empty);

            using var serialized = new SerializedObject(component);
            bool Edit(MappingTreeNode row, MappingEdit edit, string? name = null, float multiplier = 1)
            {
                serialized.Update();
                var mappings = serialized.FindProperty(nameof(ModularAvatarNativeFT.m_blendshapeSets)).GetArrayElementAtIndex(0)
                    .FindPropertyRelative(nameof(BlendshapeSet.m_mappings));
                if (!EditMapping(mappings, row, edit, name, multiplier)) return false;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                return true;
            }

            MappingTreeNode Slot(ShapeCategory category, string key) => MappingLeaves(
                BuildMappingRoots(component.BlendshapeSets.Single()!, key))
                .Single(row => row.Category == category && row.Key == key);
            BlendshapeMapping Viseme() => component.BlendshapeSets.Single()!.Mappings
                .Single(mapping => mapping!.InputName == "Viseme_aa")!;

            Assert.That(Edit(unknown, MappingEdit.Key, "EyeClosedLeft"), Is.True);
            Assert.That(component.BlendshapeSets.Single()!.Mappings[1]!.InputName, Is.Empty,
                "Reassigning an unknown row must tombstone its old slot.");
            Assert.That(component.BlendshapeSets.Single()!.Mappings[4]!.InputName, Is.EqualTo("EyeClosedLeft"));
            Assert.That(component.BlendshapeSets.Single()!.Mappings[4]!.BlendshapeName, Is.EqualTo("Legacy"));
            Assert.That(component.BlendshapeSets.Single()!.Mappings[4]!.Multiplier, Is.EqualTo(.4f));

            var viseme = Slot(ShapeCategory.Visemes, "Viseme_aa");
            Assert.That(Edit(viseme, MappingEdit.Name, ""), Is.False);
            Assert.That(Edit(viseme, MappingEdit.Name, "vrc.v_aa"), Is.True);
            Assert.That(component.BlendshapeSets.Single()!.Mappings, Has.Count.EqualTo(sparseMappingCount + 1));
            Assert.That(component.BlendshapeSets.Single()!.Mappings.Take(5).Select(mapping => mapping!.InputName),
                Is.EqualTo(new[] { "JawOpen", "", "EyeClosedRight", "EyeClosedRight", "EyeClosedLeft" }),
                "Adding a missing canonical mapping must not move sparse authored slots.");
            Assert.That(Viseme().BlendshapeName, Is.EqualTo("vrc.v_aa"));
            Assert.That(Viseme().Multiplier, Is.EqualTo(1));
            viseme = Slot(ShapeCategory.Visemes, "Viseme_aa");
            Assert.That(Edit(viseme, MappingEdit.Multiplier, multiplier: 12), Is.True);
            Assert.That(Edit(viseme, MappingEdit.Name, "CustomViseme"), Is.True);
            Assert.That(Viseme().BlendshapeName, Is.EqualTo("CustomViseme"));
            Assert.That(Edit(viseme, MappingEdit.Name, ""), Is.True);
            Assert.That(Viseme().BlendshapeName, Is.Empty);
            Assert.That(Viseme().Multiplier, Is.EqualTo(10));
            viseme = Slot(ShapeCategory.Visemes, "Viseme_aa");
            Assert.That(Edit(viseme, MappingEdit.Remove), Is.False,
                "Removing an already empty canonical mapping must not write.");
            Assert.That(Edit(viseme, MappingEdit.Name, "CustomViseme"), Is.True);
            viseme = Slot(ShapeCategory.Visemes, "Viseme_aa");
            Assert.That(Edit(viseme, MappingEdit.Remove), Is.True);
            Assert.That(Viseme().BlendshapeName, Is.Empty);
            Assert.That(Viseme().Multiplier, Is.EqualTo(10));
            Assert.That(Viseme().InputName, Is.EqualTo("Viseme_aa"),
                "Ordinary removal only clears the blendshape name.");
            Assert.That(Slot(ShapeCategory.Visemes, "Viseme_aa").Ordinal, Is.EqualTo(viseme.Ordinal),
                "Removing a canonical mapping must retain its stable slot.");
            Assert.That(MappingLeaves(BuildMappingRoots(component.BlendshapeSets.Single()!, "", configuredOnly: true))
                .Select(row => row.Key), Does.Not.Contain("Viseme_aa"));

            Assert.That(Edit(duplicates[0], MappingEdit.Name, "Blocked"), Is.False);
            Assert.That(Edit(duplicates[0], MappingEdit.Multiplier, multiplier: 1), Is.False);
            Assert.That(Edit(duplicates[0], MappingEdit.Key, "JawOpen"), Is.False);
            var mappingsBeforeDuplicateRemoval = component.BlendshapeSets.Single()!.Mappings.Count;
            Assert.That(Edit(duplicates[0], MappingEdit.Remove), Is.True);
            Assert.That(component.BlendshapeSets.Single()!.Mappings, Has.Count.EqualTo(mappingsBeforeDuplicateRemoval));
            Assert.That(component.BlendshapeSets.Single()!.Mappings[2]!.InputName, Is.Empty);
            Assert.That(component.BlendshapeSets.Single()!.Mappings[2]!.BlendshapeName, Is.Empty);
            Assert.That(component.BlendshapeSets.Single()!.Mappings[2]!.Multiplier, Is.EqualTo(.2f));
            Assert.That(component.BlendshapeSets.Single()!.Mappings[3]!.InputName, Is.EqualTo("EyeClosedRight"));
            Assert.That(component.BlendshapeSets.Single()!.Mappings[3]!.BlendshapeName, Is.EqualTo("Effective"));
            Assert.That(MappingLeaves(BuildMappingRoots(component.BlendshapeSets.Single()!, ""))
                .Any(row => row.Ordinal == 2), Is.False, "The cleared slot must not appear in the tree.");
            var unlocked = Slot(ShapeCategory.Eyes, "EyeClosedRight");
            Assert.That(unlocked.Ordinal, Is.EqualTo(3));
            Assert.That(unlocked.DuplicateLocked, Is.False);
            Assert.That(unlocked.Blendshape, Is.EqualTo("Effective"));
            Assert.That(Edit(unlocked, MappingEdit.Name, "Updated"), Is.True);
        }

        [TestCase(nameof(BlendshapeMapping.m_blendshapeName))]
        [TestCase(nameof(BlendshapeMapping.m_multiplier))]
        public void StaleMappingRemoveDoesNotClearANewerSlotEdit(string changedField)
        {
            var component = CreateAvatar(out _).AddComponent<ModularAvatarNativeFT>();
            component.BlendshapeSets.Add(SetWithJaw("Set", "DisplayedJaw"));
            MappingTreeNode DisplayedRow() => MappingLeaves(BuildMappingRoots(component.BlendshapeSets.Single()!, "JawOpen")).Single();
            var stale = DisplayedRow();

            using var firstInspector = new SerializedObject(component);
            using var secondInspector = new SerializedObject(component);
            SerializedProperty Mappings(SerializedObject obj) =>
                obj.FindProperty(nameof(ModularAvatarNativeFT.m_blendshapeSets)).GetArrayElementAtIndex(0)
                    .FindPropertyRelative(nameof(BlendshapeSet.m_mappings));
            var property = Mappings(secondInspector).GetArrayElementAtIndex(0).FindPropertyRelative(changedField);
            if (changedField == nameof(BlendshapeMapping.m_blendshapeName)) property.stringValue = "NewJaw";
            else property.floatValue = 4;
            secondInspector.ApplyModifiedPropertiesWithoutUndo();

            firstInspector.Update();
            Assert.That(EditMapping(Mappings(firstInspector), stale, MappingEdit.Remove), Is.False);
            var current = DisplayedRow();
            Assert.That(current.Blendshape, Is.EqualTo(changedField == nameof(BlendshapeMapping.m_blendshapeName) ? "NewJaw" : "DisplayedJaw"));
            Assert.That(current.Multiplier, Is.EqualTo(changedField == nameof(BlendshapeMapping.m_multiplier) ? 4 : 1));
            Assert.That(EditMapping(Mappings(firstInspector), current, MappingEdit.Remove), Is.True);
            firstInspector.ApplyModifiedPropertiesWithoutUndo();
            Assert.That(DisplayedRow().Blendshape, Is.Empty);
        }

        [UnityTest]
        public IEnumerator SwitchingSetsCommitsTheOutgoingMultiplierDraft()
        {
            var component = CreateAvatar(out _).AddComponent<ModularAvatarNativeFT>();
            component.BlendshapeSets.Add(SetWithJaw("First", "FirstJaw"));
            component.BlendshapeSets.Add(SetWithJaw("Second", "SecondJaw"));
            var editor = (NativeFacialTrackingEditor)Editor.CreateEditor(component);
            var window = EditorWindow.GetWindow<MappingInspectorTestWindow>();
            try
            {
                var inspector = editor.CreateInspectorGUI();
                inspector.style.width = 480;
                MountInspector(window, editor, inspector);
                inspector.Q<ToolbarSearchField>("mapping-search").value = "JawOpen";
                yield return null;

                void TypeDraft(string expression)
                {
                    inspector.panel.Pick(Vector2.zero);
                    var field = inspector.Q<TreeView>("mapping-tree").GetRootElementForIndex(1)
                        .Q<FloatField>("mapping-multiplier");
                    var input = field.Q<TextElement>();
                    input.Focus();
                    field.SelectAll();
                    foreach (var character in expression)
                    {
                        using var evt = KeyDownEvent.GetPooled(character, KeyCode.None, EventModifiers.None);
                        evt.target = input;
                        input.SendEvent(evt);
                    }
                }

                TypeDraft("12/2");
                Assert.That(component.BlendshapeSets[0]!.Mappings.Single()!.Multiplier, Is.EqualTo(1));
                var list = CollectionList(inspector, "set-list");
                SelectListRow(list, 1);
                Assert.That(component.BlendshapeSets[0]!.Mappings.Single()!.Multiplier, Is.EqualTo(6));
                Assert.That(component.BlendshapeSets[1]!.Mappings.Single()!.Multiplier, Is.EqualTo(1));

                SelectListRow(list, 0);
                yield return null;
                TypeDraft("4");
                Undo.FlushUndoRecordObjects();
                Undo.IncrementCurrentGroup();
                Undo.PerformUndo();
                Assert.That(component.BlendshapeSets[0]!.Mappings.Single()!.Multiplier, Is.EqualTo(1),
                    "Undo must discard the new draft, not commit it.");
                SelectListRow(list, 1);
                Assert.That(component.BlendshapeSets[0]!.Mappings.Single()!.Multiplier, Is.EqualTo(1));
            }
            finally
            {
                window.Close();
                Undo.ClearUndo(component);
                Object.DestroyImmediate(editor);
            }
        }

        [UnityTest]
        public IEnumerator MappingInspectorCommitsMultiplierOnlyAfterTypingTheFullExpression()
        {
            var component = CreateAvatar(out _).AddComponent<ModularAvatarNativeFT>();
            component.BlendshapeSets.Add(SetWithJaw("Set", "Jaw"));
            var editor = (NativeFacialTrackingEditor)Editor.CreateEditor(component);
            var window = EditorWindow.GetWindow<MappingInspectorTestWindow>();
            try
            {
                var inspector = editor.CreateInspectorGUI();
                inspector.style.width = 480;
                MountInspector(window, editor, inspector);
                inspector.Q<ToolbarSearchField>("mapping-search").value = "JawOpen";
                yield return null;

                inspector.panel.Pick(Vector2.zero);
                var field = inspector.Q<TreeView>("mapping-tree").GetRootElementForIndex(1)
                    .Q<FloatField>("mapping-multiplier");
                var input = field.Q<TextElement>();
                input.Focus();
                field.SelectAll();

                void Send(char character, KeyCode key = KeyCode.None)
                {
                    using var evt = KeyDownEvent.GetPooled(character, key, EventModifiers.None);
                    evt.target = input;
                    input.SendEvent(evt);
                }

                Send('1');
                Send('2');
                Assert.That(component.BlendshapeSets.Single()!.Mappings.Single()!.Multiplier, Is.EqualTo(1),
                    "Typing an intermediate 12 must neither clamp nor write the multiplier.");
                Send('/');
                Send('2');
                Send('\n', KeyCode.Return);
                Assert.That(component.BlendshapeSets.Single()!.Mappings.Single()!.Multiplier, Is.EqualTo(6));
            }
            finally
            {
                window.Close();
                Undo.ClearUndo(component);
                Object.DestroyImmediate(editor);
            }
        }

        [UnityTest]
        public IEnumerator MappingInspectorAuthorsVirtualSlotAndRestoresItOnUndo()
        {
            const string key = "Viseme_aa";
            var component = CreateAvatar(out _).AddComponent<ModularAvatarNativeFT>();
            component.BlendshapeSets.Add(SetWithJaw("Sparse", "ExistingJaw"));
            var editor = (NativeFacialTrackingEditor)Editor.CreateEditor(component);
            var window = EditorWindow.GetWindow<MappingInspectorTestWindow>();
            try
            {
                var inspector = editor.CreateInspectorGUI();
                inspector.style.width = 480;
                MountInspector(window, editor, inspector);
                var search = inspector.Q<ToolbarSearchField>("mapping-search");
                var tree = inspector.Q<TreeView>("mapping-tree");
                search.value = key;
                yield return null;

                TextField VisibleName()
                {
                    inspector.panel.Pick(Vector2.zero); // Resolve the virtualized rows after filtering.
                    var name = tree.GetRootElementForIndex(1)?.Q<TextField>("mapping-blendshape-name");
                    Assert.That(name, Is.Not.Null);
                    return name!;
                }

                void AssertVisemeName(string expected)
                {
                    var mappings = component.BlendshapeSets.Single()!.Mappings;
                    Assert.That(mappings.Select(mapping => mapping!.InputName), Is.EqualTo(new[] { "JawOpen", key }));
                    Assert.That(mappings[0]!.BlendshapeName, Is.EqualTo("ExistingJaw"));
                    Assert.That(mappings[1]!.BlendshapeName, Is.EqualTo(expected));
                }

                var field = VisibleName();
                Assert.That(field.value, Is.Empty);
                Assert.That(component.BlendshapeSets.Single()!.Mappings.Single()!.InputName, Is.EqualTo("JawOpen"));
                Undo.IncrementCurrentGroup();
                var undoGroup = Undo.GetCurrentGroup();

                field.value = "FirstShape";
                AssertVisemeName("FirstShape");
                Assert.That(VisibleName().value, Is.EqualTo("FirstShape"));

                VisibleName().value = "SecondShape";
                AssertVisemeName("SecondShape");

                tree.RefreshItems();
                Assert.That(VisibleName().value, Is.EqualTo("SecondShape"),
                    "Recycling without changing the filter must still bind the newly authored slot.");

                search.value = "ExistingJaw";
                Assert.That(VisibleName().value, Is.EqualTo("ExistingJaw"));
                search.value = key;
                Assert.That(VisibleName().value, Is.EqualTo("SecondShape"));
                AssertVisemeName("SecondShape");

                Undo.FlushUndoRecordObjects();
                Undo.CollapseUndoOperations(undoGroup);
                Undo.IncrementCurrentGroup();
                Undo.PerformUndo();
                yield return null;

                var remaining = component.BlendshapeSets.Single()!.Mappings.Single()!;
                Assert.That(remaining.InputName, Is.EqualTo("JawOpen"));
                Assert.That(remaining.BlendshapeName, Is.EqualTo("ExistingJaw"));
                Assert.That(VisibleName().value, Is.Empty);
            }
            finally
            {
                window.Close();
                Undo.ClearUndo(component);
                Object.DestroyImmediate(editor);
            }
        }

        [UnityTest]
        public IEnumerator MappingInspectorDoesNotRetargetRemoveWhenNameDraftRefilters()
        {
            var component = CreateAvatar(out _).AddComponent<ModularAvatarNativeFT>();
            component.BlendshapeSets.Add(new BlendshapeSet
            {
                Name = "Visemes",
                Mappings = new List<BlendshapeMapping?>
                {
                    new() { InputName = "Viseme_aa", BlendshapeName = "MatchFirst", Multiplier = 1 },
                    new() { InputName = "Viseme_ih", BlendshapeName = "MatchSecond", Multiplier = 1 },
                    new() { InputName = "Viseme_ou", BlendshapeName = "MatchThird", Multiplier = 1 },
                },
            });
            var editor = (NativeFacialTrackingEditor)Editor.CreateEditor(component);
            var window = EditorWindow.GetWindow<MappingInspectorTestWindow>();
            try
            {
                window.position = new Rect(0, 0, 640, 800);
                var inspector = editor.CreateInspectorGUI();
                inspector.style.width = 480;
                inspector.style.flexShrink = 0;
                MountInspector(window, editor, inspector);
                inspector.Q<ToolbarSearchField>("mapping-search").value = "Match";
                var tree = inspector.Q<TreeView>("mapping-tree");
                // Keep the hit area stable while the filter recycles rows under the held pointer.
                var viewport = tree.Q<ScrollView>().contentViewport;
                viewport.style.minHeight = viewport.style.maxHeight = 4 * tree.fixedItemHeight;
                yield return null;

                VisualElement FirstRow()
                {
                    inspector.panel.Pick(Vector2.zero); // Resolve the layout of the virtualized rows.
                    return tree.GetRootElementForIndex(1);
                }

                Button RemoveButton(VisualElement row) => row.Query<Button>().ToList().Single(button => button.text == "×");

                void SendPointer(EventType type, Vector2 position)
                {
                    var mouse = new Event
                    {
                        type = type, mousePosition = position, button = (int)MouseButton.LeftMouse, clickCount = 1,
                    };
                    // Leave the target unset so the dispatcher hit-tests and honors pointer capture.
                    using EventBase evt = type == EventType.MouseDown
                        ? PointerDownEvent.GetPooled(mouse)
                        : PointerUpEvent.GetPooled(mouse);
                    inspector.SendEvent(evt);
                }

                Vector2 PressRemove(VisualElement row)
                {
                    var button = RemoveButton(row);
                    var position = button.worldBound.center;
                    var picked = inspector.panel.Pick(position);
                    Assert.That(picked != null && (picked == button || button.Contains(picked)), Is.True,
                        "The pointer must hit the Remove button.");
                    SendPointer(EventType.MouseDown, position);
                    return position;
                }

                string MappingName(int index) => component.BlendshapeSets[0]!.Mappings[index]!.BlendshapeName;

                var row = FirstRow();
                var name = row.Q<TextField>("mapping-blendshape-name");
                Assert.That(name.value, Is.EqualTo("MatchFirst"));
                var input = name.Q<TextElement>();
                input.Focus();
                name.SelectAll();
                foreach (var character in "Renamed")
                {
                    using var key = KeyDownEvent.GetPooled(character, KeyCode.None, EventModifiers.None);
                    key.target = input;
                    input.SendEvent(key);
                }
                Assert.That(MappingName(0), Is.EqualTo("MatchFirst"), "The name edit should still be a draft.");

                var position = PressRemove(row);
                var nameOnPress = MappingName(0);
                try
                {
                    // Keep the button held while the focus-loss refilter recycles the row.
                    string? VisibleName() => tree.GetRootElementForIndex(1)?.Q<TextField>("mapping-blendshape-name")?.value;
                    Assert.That(nameOnPress, Is.EqualTo("Renamed"), "Pointer-down should commit the draft on focus loss.");
                    for (var update = 0; update < 10 && VisibleName() != "MatchSecond"; ++update) yield return null;
                    Assert.That(VisibleName(), Is.EqualTo("MatchSecond"), "Refiltering should show the next matching row.");
                    yield return null; // Let layout settle after the virtualized rows rebind.
                }
                finally
                {
                    SendPointer(EventType.MouseUp, position);
                }

                Assert.That(MappingName(0), Is.EqualTo("Renamed"));
                Assert.That(MappingName(1), Is.EqualTo("MatchSecond"), "The release must not remove the next row.");

                position = PressRemove(FirstRow());
                SendPointer(EventType.MouseUp, position);
                Assert.That(MappingName(1), Is.Empty, "A fresh click must still remove the row.");

                var keyboardButton = RemoveButton(FirstRow());
                keyboardButton.Focus();
                using var submit = NavigationSubmitEvent.GetPooled();
                submit.target = keyboardButton;
                keyboardButton.SendEvent(submit);
                Assert.That(MappingName(2), Is.Empty, "Keyboard submit must not require a pointer-down.");
            }
            finally
            {
                window.Close();
                Undo.ClearUndo(component);
                Object.DestroyImmediate(editor);
            }
        }

        private sealed class MappingInspectorTestWindow : EditorWindow
        {
        }

        private MappingInspectorTestWindow? _mountedWindow;
        private Editor? _mountedEditor;

        private void MountInspector(MappingInspectorTestWindow window, Editor editor, VisualElement inspector)
        {
            _mountedWindow = window;
            _mountedEditor = editor;
            window.rootVisualElement.Add(inspector);
        }

        [TearDown]
        public void CloseMountedInspector()
        {
            // A nested Unity test iterator can fail without running the outer iterator's finally.
            // Unmount before TestBase destroys the serialized target.
            if (_mountedWindow != null)
            {
                _mountedWindow.rootVisualElement.Clear();
                _mountedWindow.Close();
            }
            if (_mountedEditor != null) Object.DestroyImmediate(_mountedEditor);
            _mountedWindow = null;
            _mountedEditor = null;
        }

        [UnityTest]
        public IEnumerator InspectorCollectionListsSelectDetailsAndPreserveStateAcrossNativeCallbacks()
        {
            var root = CreateAvatar(out _);
            var component = root.AddComponent<ModularAvatarNativeFT>();
            component.BlendshapeSets.AddRange(new[]
            {
                SetWithJaw("First", "FirstJaw"),
                SetWithJaw("Second", "SecondJaw"),
                SetWithJaw("Third", "ThirdJaw"),
                SetWithJaw("Fourth", "FourthJaw"),
            });
            const float exactMultiplier = 0.12345678f;
            component.BlendshapeSets[1]!.Mappings[0]!.Multiplier = exactMultiplier;
            component.FaceTrackingMeshes.AddRange(new[]
            {
                new AvatarObjectReference { referencePath = "FirstMesh" },
                new AvatarObjectReference { referencePath = "SecondMesh" },
            });
            component.ParameterBehaviors.AddRange(new[]
            {
                Behavior("FirstBehavior", BehaviorTarget.ForwardToAnimator),
                Behavior("SecondBehavior", BehaviorTarget.ForwardToAnimator),
            });
            component.ParameterBehaviors[0]!.Inputs.Add(new BehaviorInput { InputName = "Voice" });

            component.ParameterBehaviors[0]!.Inputs.Add(new BehaviorInput { InputName = "Viseme_aa", Invert = true });

            var window = EditorWindow.GetWindow<MappingInspectorTestWindow>();
            window.position = new Rect(0, 0, 760, 800);
            var editor = (NativeFacialTrackingEditor)Editor.CreateEditor(component);
            var inspector = editor.CreateInspectorGUI();
            try
            {
                MountInspector(window, editor, inspector);
                yield return null;
                var setList = CollectionList(inspector, "set-list");
                var meshList = CollectionList(inspector, "mesh-list");
                var behaviorList = CollectionList(inspector, "behavior-list");
                var details = inspector.Q<VisualElement>("set-details");
                var original = EditorJsonUtility.ToJson(component);
                Assert.That(ProjectedJaw(inspector), Is.EqualTo("FirstJaw"));

                SelectListRow(setList, 1);
                Assert.That(SetDetailPath(details), Does.Contain("Array.data[1]"));
                Assert.That(ProjectedJaw(inspector), Is.EqualTo("SecondJaw"));

                var search = details.Q<ToolbarSearchField>("mapping-search");
                search.value = "secondjaw";
                Assert.That(details.Q<TreeView>("mapping-tree").GetTreeCount(), Is.EqualTo(2));
                inspector.style.width = 480;
                inspector.panel.Pick(Vector2.zero);
                Assert.That(details.Q<FloatField>("mapping-multiplier"), Is.Not.Null);
                search.value = "no-match";
                Assert.That(details.Q<TreeView>("mapping-tree").GetRootIds(), Is.Empty);
                Assert.That(component.BlendshapeSets[1]!.Mappings[0]!.Multiplier, Is.EqualTo(exactMultiplier),
                    "Recycling an untouched row must not write back the FloatField's rounded display text.");
                search.value = "";
                var configuredOnly = details.Q<Toggle>("mapping-configured-only");
                var unfilteredCount = details.Q<TreeView>("mapping-tree").GetTreeCount();
                configuredOnly.value = true;
                Assert.That(details.Q<TreeView>("mapping-tree").GetTreeCount(), Is.EqualTo(2));
                configuredOnly.value = false;
                Assert.That(details.Q<TreeView>("mapping-tree").GetTreeCount(), Is.EqualTo(unfilteredCount));
                Assert.That(EditorJsonUtility.ToJson(component), Is.EqualTo(original));

                // Force layout in the headless panel before setting the virtualized list's scroll offset.
                inspector.panel.Pick(Vector2.zero);
                var mappingTree = details.Q<TreeView>("mapping-tree");
                var scrollView = mappingTree.Q<ScrollView>();
                scrollView.scrollOffset = new Vector2(0, 88);
                Assert.That(scrollView.scrollOffset.y, Is.EqualTo(88));

                Undo.IncrementCurrentGroup();
                using (var serialized = new SerializedObject(component))
                {
                    serialized.FindProperty($"{nameof(ModularAvatarNativeFT.m_blendshapeSets)}.Array.data[1].{nameof(BlendshapeSet.m_mappings)}.Array.data[0].{nameof(BlendshapeMapping.m_blendshapeName)}")
                        .stringValue = "EditedJaw";
                    serialized.ApplyModifiedProperties();
                }
                Assert.That(component.BlendshapeSets[1]!.Mappings[0]!.BlendshapeName, Is.EqualTo("EditedJaw"));
                Undo.FlushUndoRecordObjects();
                Undo.IncrementCurrentGroup();
                Undo.PerformUndo();
                yield return null;
                Assert.That(ProjectedJaw(inspector), Is.EqualTo("SecondJaw"));
                Assert.That(details.Q<TreeView>("mapping-tree").Q<ScrollView>().scrollOffset.y, Is.EqualTo(88));
                Undo.PerformRedo();
                yield return null;
                Assert.That(component.BlendshapeSets[1]!.Mappings[0]!.BlendshapeName, Is.EqualTo("EditedJaw"));
                Assert.That(ProjectedJaw(inspector), Is.EqualTo("EditedJaw"));
                Assert.That(details.Q<TreeView>("mapping-tree").Q<ScrollView>().scrollOffset.y, Is.EqualTo(88));

                search.value = "editedjaw";
                configuredOnly.value = true;
                SelectListRow(behaviorList, 0);
                var behaviorDetails = inspector.Q<VisualElement>("behavior-details");
                var inputs = CollectionList(behaviorDetails, "behavior-inputs");
                inspector.panel.Pick(Vector2.zero);
                Assert.That(inputs.Q<Button>(), Is.Not.Null);
                var inputToggle = inputs.Q<Toggle>();
                Assert.That(inputToggle, Is.Not.Null);
                inputToggle.value = true;
                Assert.That(component.ParameterBehaviors[0]!.Inputs[0]!.Invert, Is.True);
                inputToggle.value = false;

                NativeReorder(inputs, 0, 1);
                Assert.That(component.ParameterBehaviors[0]!.Inputs.Select(input => input!.InputName),
                    Is.EqualTo(new[] { "Viseme_aa", "Voice" }));
                Assert.That(component.ParameterBehaviors[0]!.Inputs.Select(input => input!.Invert),
                    Is.EqualTo(new[] { true, false }));
                InvokeAdd(inputs);
                Assert.That(component.ParameterBehaviors[0]!.Inputs[2]!.InputName, Is.Empty);
                Assert.That(component.ParameterBehaviors[0]!.Inputs[2]!.Invert, Is.False);
                InvokeRemove(inputs, 2);


                // The ListView controller updates the serialized element and selection synchronously.
                NativeReorder(setList, 1, 3);
                Assert.That(component.BlendshapeSets.Select(set => set!.Name),
                    Is.EqualTo(new[] { "First", "Third", "Fourth", "Second" }));
                Assert.That(setList.selectedIndex, Is.EqualTo(3));
                Assert.That(ProjectedJaw(inspector), Is.EqualTo("EditedJaw"));
                Assert.That(details.Q<ToolbarSearchField>("mapping-search").value, Is.EqualTo("editedjaw"),
                    "The selected set's filter state must move with the serialized set.");
                Assert.That(details.Q<Toggle>("mapping-configured-only").value, Is.True);

                InvokeAdd(setList);
                Assert.That(component.BlendshapeSets, Has.Count.EqualTo(5));
                Assert.That(setList.selectedIndex, Is.EqualTo(4));
                Assert.That(component.BlendshapeSets[4]!.DefaultWeight, Is.EqualTo(1));
                Assert.That(component.BlendshapeSets[4]!.Mappings.Select(mapping => mapping!.InputName),
                    Is.EqualTo(NativeFacialTrackingConfigurationConverter.MappingInputNames));
                Assert.That(component.BlendshapeSets[4]!.Mappings.Select(mapping => mapping!.BlendshapeName), Is.All.Empty,
                    "Adding a set must initialize stable mapping slots instead of cloning the prior set.");
                InvokeRemove(setList, 4);
                Assert.That(component.BlendshapeSets.Select(set => set!.Name),
                    Is.EqualTo(new[] { "First", "Third", "Fourth", "Second" }));
                Assert.That(setList.selectedIndex, Is.EqualTo(3));

                NativeReorder(meshList, 0, 1);
                Assert.That(component.FaceTrackingMeshes.Select(mesh => mesh!.referencePath),
                    Is.EqualTo(new[] { "SecondMesh", "FirstMesh" }));
                InvokeAdd(meshList);
                Assert.That(component.FaceTrackingMeshes[2]!.referencePath, Is.Empty);
                Assert.That(component.FaceTrackingMeshes[2]!.targetObject, Is.Null);
                InvokeRemove(meshList, 1);
                Assert.That(component.FaceTrackingMeshes.Select(mesh => mesh!.referencePath),
                    Is.EqualTo(new[] { "SecondMesh", "" }));

                NativeReorder(behaviorList, 0, 1);
                Assert.That(component.ParameterBehaviors.Select(behavior => behavior!.AnimatorParameter),
                    Is.EqualTo(new[] { "SecondBehavior", "FirstBehavior" }));
                InvokeAdd(behaviorList);
                var addedBehavior = component.ParameterBehaviors[2]!;
                Assert.That(addedBehavior.AnimatorParameter, Is.Empty);
                Assert.That(addedBehavior.Inputs, Is.Empty,
                    "Adding a behavior must initialize a fresh entry instead of cloning the prior behavior.");
                InvokeRemove(behaviorList, 1);
                Assert.That(component.ParameterBehaviors.Select(behavior => behavior!.AnimatorParameter),
                    Is.EqualTo(new[] { "SecondBehavior", "" }));
                while (setList.itemsSource.Count > 0) InvokeRemove(setList, setList.itemsSource.Count - 1);
                Assert.That(details.ClassListContains("nft-hidden"), Is.True);
                Assert.That(details.childCount, Is.Zero);
            }
            finally
            {
                window.Close();
                Undo.ClearUndo(component);
                Object.DestroyImmediate(editor);
            }
        }

        [Test]
        public void MeshPickerDoesNotWriteToAnotherRowAfterUndo()
        {
            const BindingFlags instance = BindingFlags.Instance | BindingFlags.NonPublic;
            var root = CreateAvatar(out _);
            var component = root.AddComponent<ModularAvatarNativeFT>();
            var first = AddRenderer(root, "First");
            var second = AddRenderer(root, "Second");
            var replacement = AddRenderer(root, "Replacement");
            component.FaceTrackingMeshes.Add(new AvatarObjectReference(first.gameObject));
            component.FaceTrackingMeshes.Add(new AvatarObjectReference(second.gameObject));
            var document = CreateRoot("Inspector host").AddComponent<UIDocument>();
            document.panelSettings = TrackObject(ScriptableObject.CreateInstance<PanelSettings>());
            var editor = (NativeFacialTrackingEditor)Editor.CreateEditor(component);
            var inspector = editor.CreateInspectorGUI();
            try
            {
                document.rootVisualElement.Add(inspector);
                inspector.style.width = 480;
                var list = CollectionList(inspector, "mesh-list");
                NativeReorder(list, 1, 0);
                inspector.panel.Pick(Vector2.zero);
                var field = list.Query<ObjectField>().ToList().Single(row => row.value == second);
                // A picker opened before Undo still sends its result to the original field.
                Undo.FlushUndoRecordObjects();
                Undo.PerformUndo();
                inspector.panel.Pick(Vector2.zero);
                Assert.That(component.FaceTrackingMeshes.Select(reference => reference!.Get(component)),
                    Is.EqualTo(new[] { first.gameObject, second.gameObject }));

                typeof(ObjectField).GetMethod("OnObjectChanged", instance)!.Invoke(field, new object[] { replacement });
                Assert.That(component.FaceTrackingMeshes.Select(reference => reference!.Get(component)),
                    Is.EqualTo(new[] { first.gameObject, second.gameObject }));

                var current = list.Query<ObjectField>().ToList().Single(row => row.value == first);
                current.value = replacement;
                Assert.That(component.FaceTrackingMeshes[0]!.Get(component), Is.SameAs(replacement.gameObject));
                list.Query<ObjectField>().ToList().Single(row => row.value == replacement).value = null;
                Assert.That(component.FaceTrackingMeshes[0]!.Get(component), Is.Null);
            }
            finally
            {
                inspector.RemoveFromHierarchy();
                document.panelSettings = null;
                Undo.ClearUndo(component);
                Object.DestroyImmediate(editor);
            }
        }

        [Test]
        public void SetPickerIgnoresDescriptorSetsWhenAnEnabledBindingClearsBase()
        {
            var root = CreateAvatar(out var descriptor);
            descriptor.faceTrackingBlendshapesSetList = new List<VRCAvatarDescriptor.FaceTrackingBlendshapesSet>
            {
                NativeSet("Base"),
            };
            var component = root.AddComponent<ModularAvatarNativeFT>();
            component.BlendshapeSets.Add(Set("Module"));
            var sibling = CreateChild(root, "Clear").AddComponent<ModularAvatarNativeFT>();
            sibling.ClearBaseConfiguration = true;
            sibling.gameObject.SetActive(false);
            var editor = (NativeFacialTrackingEditor)Editor.CreateEditor(component);
            try
            {
                var getNames = typeof(NativeFacialTrackingEditor).GetMethod("GetSetNames",
                    BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                IEnumerable<string> Choices() => (IEnumerable<string>)getNames!.Invoke(editor, null);

                Assert.That(Choices(), Is.EqualTo(new[] { "Module" }));
                sibling.enabled = false;
                Assert.That(Choices(), Is.EqualTo(new[] { "Module", "Base" }));
            }
            finally
            {
                Object.DestroyImmediate(editor);
            }
        }

        [Test]
        public void InspectorMissingManagedEntriesCanBeRemovedWithoutLosingSiblingDetails()
        {
            var root = CreateAvatar(out _);
            var component = root.AddComponent<ModularAvatarNativeFT>();
            component.BlendshapeSets.Add(null);
            component.BlendshapeSets.Add(SetWithJaw("Valid Set", "Valid Jaw"));
            component.ParameterBehaviors.Add(null);
            component.ParameterBehaviors.Add(Behavior("Valid Behavior", BehaviorTarget.ForwardToAnimator));

            var document = CreateRoot("Inspector host").AddComponent<UIDocument>();
            document.panelSettings = TrackObject(ScriptableObject.CreateInstance<PanelSettings>());
            var editor = (NativeFacialTrackingEditor)Editor.CreateEditor(component);
            var inspector = editor.CreateInspectorGUI();
            try
            {
                document.rootVisualElement.Add(inspector);
                var setList = CollectionList(inspector, "set-list");
                var behaviorList = CollectionList(inspector, "behavior-list");
                var setDetails = inspector.Q<VisualElement>("set-details");
                var behaviorDetails = inspector.Q<VisualElement>("behavior-details");

                SelectListRow(setList, 0);
                InvokeRemove(setList, 0);
                Assert.That(component.BlendshapeSets, Has.Count.EqualTo(1));
                Assert.That(component.BlendshapeSets[0]!.Name, Is.EqualTo("Valid Set"));
                SelectListRow(setList, 0);
                Assert.That(ProjectedJaw(inspector), Is.EqualTo("Valid Jaw"));
                Assert.That(SetDetailPath(setDetails), Does.Contain("Array.data[0]"));

                SelectListRow(behaviorList, 0);
                InvokeRemove(behaviorList, 0);
                Assert.That(component.ParameterBehaviors, Has.Count.EqualTo(1));
                Assert.That(component.ParameterBehaviors[0]!.AnimatorParameter, Is.EqualTo("Valid Behavior"));
                SelectListRow(behaviorList, 0);
                var animatorField = behaviorDetails.Q<PropertyField>("behavior-animator-parameter");
                Assert.That(animatorField.bindingPath, Is.EqualTo($"{nameof(ModularAvatarNativeFT.m_parameterBehaviors)}.Array.data[0].{nameof(ParameterBehavior.m_animatorParameter)}"));
            }
            finally
            {
                inspector.RemoveFromHierarchy();
                document.panelSettings = null;
                Object.DestroyImmediate(editor);
            }
        }

        private static string ApplyPrefabMenuItem(string prefabPath) =>
            string.Format(Localization.L.GetLocalizedString("native_facial_tracking.mapping_prefab_apply"),
                Path.GetFileNameWithoutExtension(prefabPath));

        private static string RevertMappingOverrideMenuItem =>
            Localization.L.GetLocalizedString("native_facial_tracking.mapping_prefab_revert");

        [UnityTest]
        public IEnumerator MappingPrefabDeletionKeepsStableSlotsAndCanRevert()
        {
            if (!AssetDatabase.IsValidFolder("Assets/ZZZ_Temp"))
                AssetDatabase.CreateFolder("Assets", "ZZZ_Temp");

            var mappingInputNames = NativeFacialTrackingConfigurationConverter.MappingInputNames;
            var jawIndex = Array.IndexOf(mappingInputNames, "JawOpen");
            Assert.That(jawIndex, Is.GreaterThanOrEqualTo(0));
            var neighborIndex = jawIndex + 1;
            Assert.That(neighborIndex, Is.LessThan(mappingInputNames.Length));

            var source = CreateAvatar(out _);
            var sourceConfiguration = source.AddComponent<ModularAvatarNativeFT>();
            sourceConfiguration.BlendshapeSets.Add(new BlendshapeSet
            {
                Name = "Overrides",
                Mappings = mappingInputNames.Select<string, BlendshapeMapping?>((inputName, index) => new BlendshapeMapping
                {
                    InputName = inputName,
                    BlendshapeName = index == jawIndex ? "BaseJaw" : index == neighborIndex ? "BaseNeighbor" : "",
                    Multiplier = 1,
                }).ToList(),
            });
            const string prefabPath = "Assets/ZZZ_Temp/NativeFaceTrackingOverrides.prefab";
            var prefab = PrefabUtility.SaveAsPrefabAsset(source, prefabPath);
            var apply = ApplyPrefabMenuItem(prefabPath);
            var instance = TrackObject((GameObject)PrefabUtility.InstantiatePrefab(prefab));
            var configuration = instance.GetComponent<ModularAvatarNativeFT>();
            var mappingsPath = $"{nameof(ModularAvatarNativeFT.m_blendshapeSets)}.Array.data[0].{nameof(BlendshapeSet.m_mappings)}";
            using (var serialized = new SerializedObject(configuration))
            {
                var mappings = serialized.FindProperty(mappingsPath);
                serialized.FindProperty(nameof(ModularAvatarNativeFT.m_blendshapeSets)).GetArrayElementAtIndex(0)
                    .FindPropertyRelative(nameof(BlendshapeSet.m_defaultWeight)).floatValue = .5f;
                mappings.GetArrayElementAtIndex(neighborIndex).FindPropertyRelative(nameof(BlendshapeMapping.m_multiplier)).floatValue = 2;
                serialized.ApplyModifiedProperties();
            }

            var window = EditorWindow.GetWindow<MappingInspectorTestWindow>();
            var editor = (NativeFacialTrackingEditor)Editor.CreateEditor(configuration);
            var inspector = new InspectorElement(editor);
            try
            {
                MountInspector(window, editor, inspector);
                inspector.style.width = 480;
                inspector.style.flexShrink = 0;
                yield return null;

                var details = inspector.Q<VisualElement>("set-details");
                Assert.That(configuration.BlendshapeSets[0]!.DefaultWeight, Is.EqualTo(.5f));
                Assert.That(inspector.Q("set-list-container").ClassListContains("nft-set-list-prefab-override"), Is.False,
                    "Scalar overrides must not mark the list as structurally overridden.");
                var search = details.Q<ToolbarSearchField>("mapping-search");
                var tree = details.Q<TreeView>("mapping-tree");

                search.value = "JawOpen";
                var configuredOnly = details.Q<Toggle>("mapping-configured-only");
                configuredOnly.value = true;
                VisualElement VisibleMappingRow()
                {
                    inspector.panel.Pick(Vector2.zero); // Resolve styles and virtualized layout.
                    return tree.GetRootElementForIndex(1); // First mapping follows its group heading.
                }
                void AssertRowOverride(VisualElement mappingRow, bool expected)
                {
                    var columns = mappingRow.Q<VisualElement>(className: "nft-mapping-columns");
                    var key = columns.Q<Label>(className: "nft-mapping-key");
                    var barColor = new Color32(0x3a, 0x72, 0xb0, 0xff);
                    var bars = mappingRow.Query<VisualElement>().ToList().Where(element =>
                        element.resolvedStyle.borderLeftWidth > 0
                        && ((Color32)element.resolvedStyle.borderLeftColor).Equals(barColor));
                    if (expected)
                    {
                        Assert.That(bars, Is.EqualTo(new[] { columns }), "Only the whole mapping row should have a blue bar.");
                    }
                    else
                    {
                        Assert.That(bars, Is.Empty, "No override bar should remain anywhere on the mapping row.");
                        Assert.That(columns.resolvedStyle.borderLeftColor.a, Is.Zero);
                    }

                    Assert.That(key.resolvedStyle.unityFontStyleAndWeight, Is.EqualTo(expected ? FontStyle.Bold : FontStyle.Normal),
                        "The mapping input label should be bold only while the row has an override.");
                }

                void AssertFieldOverrides(bool name, bool multiplier)
                {
                    using var serialized = new SerializedObject(configuration);
                    var mappings = serialized.FindProperty(mappingsPath);
                    var jaw = mappings.GetArrayElementAtIndex(jawIndex);
                    Assert.That(jaw.FindPropertyRelative(nameof(BlendshapeMapping.m_blendshapeName)).prefabOverride,
                        Is.EqualTo(name), "Unexpected prefab override state for the JawOpen name.");
                    Assert.That(jaw.FindPropertyRelative(nameof(BlendshapeMapping.m_multiplier)).prefabOverride,
                        Is.EqualTo(multiplier), "Unexpected prefab override state for the JawOpen multiplier.");
                    Assert.That(mappings.GetArrayElementAtIndex(neighborIndex)
                        .FindPropertyRelative(nameof(BlendshapeMapping.m_multiplier)).prefabOverride, Is.True,
                        "The neighboring multiplier must remain a prefab override.");
                }

                var row = VisibleMappingRow();
                AssertRowOverride(row, false);
                var remove = row.Query<Button>().ToList().Single(button => button.text == "×");
                using (var click = NavigationSubmitEvent.GetPooled())
                {
                    click.target = remove;
                    remove.SendEvent(click);
                }

                Assert.That(configuration.BlendshapeSets[0]!.Mappings, Has.Count.EqualTo(mappingInputNames.Length));
                Assert.That(configuration.BlendshapeSets[0]!.Mappings[jawIndex]!.InputName, Is.EqualTo("JawOpen"));
                Assert.That(configuration.BlendshapeSets[0]!.Mappings[jawIndex]!.BlendshapeName, Is.Empty);
                Assert.That(configuration.BlendshapeSets[0]!.Mappings[neighborIndex]!.InputName,
                    Is.EqualTo(mappingInputNames[neighborIndex]));
                Assert.That(configuration.BlendshapeSets[0]!.Mappings[neighborIndex]!.Multiplier, Is.EqualTo(2),
                    "Deleting a mapping must not shift or discard a neighboring override.");
                Assert.That(prefab.GetComponent<ModularAvatarNativeFT>()
                    .BlendshapeSets[0]!.Mappings[jawIndex]!.BlendshapeName, Is.EqualTo("BaseJaw"));
                AssertFieldOverrides(name: true, multiplier: false);

                Assert.That(tree.GetRootIds(), Is.Empty, "Clearing a mapping must immediately hide it under Show Configured Only.");
                configuredOnly.value = false;
                row = VisibleMappingRow();
                AssertRowOverride(row, true);
                row.Q<FloatField>("mapping-multiplier").value = 3;
                AssertFieldOverrides(name: true, multiplier: true);
                row = VisibleMappingRow();
                AssertRowOverride(row, true);
                void AssertReverted()
                {
                    Assert.That(configuration.BlendshapeSets[0]!.Mappings[jawIndex]!.BlendshapeName, Is.EqualTo("BaseJaw"));
                    Assert.That(configuration.BlendshapeSets[0]!.Mappings[jawIndex]!.Multiplier, Is.EqualTo(1));
                    Assert.That(configuration.BlendshapeSets[0]!.Mappings[neighborIndex]!.Multiplier, Is.EqualTo(2),
                        "Reverting the mapping must not revert its neighbor.");
                    AssertFieldOverrides(name: false, multiplier: false);
                    AssertRowOverride(VisibleMappingRow(), false);
                }

                Undo.FlushUndoRecordObjects();
                Undo.IncrementCurrentGroup();
                yield return RightClickMenuAction(row.Q<Label>(className: "nft-mapping-key"), RevertMappingOverrideMenuItem, apply);
                AssertReverted();

                Undo.FlushUndoRecordObjects();
                Undo.IncrementCurrentGroup();
                Undo.PerformUndo();
                yield return null;
                Assert.That(configuration.BlendshapeSets[0]!.Mappings[jawIndex]!.BlendshapeName, Is.Empty,
                    "One undo must restore the cleared name.");
                Assert.That(configuration.BlendshapeSets[0]!.Mappings[jawIndex]!.Multiplier, Is.EqualTo(3),
                    "The same undo must restore the overridden multiplier.");
                AssertFieldOverrides(name: true, multiplier: true);
                row = VisibleMappingRow();
                AssertRowOverride(row, true);

                yield return RightClickMenuAction(row.Q<Label>(className: "nft-mapping-key"), RevertMappingOverrideMenuItem, apply);
                AssertReverted();
                row = VisibleMappingRow();

                row.Q<FloatField>("mapping-multiplier").value = 4;
                AssertFieldOverrides(name: false, multiplier: true);
                yield return null;
                row = VisibleMappingRow();
                AssertRowOverride(row, true);

                row.Q<TextField>("mapping-blendshape-name").value = "AppliedJaw";
                AssertFieldOverrides(name: true, multiplier: true);
                row = VisibleMappingRow();
                AssertRowOverride(row, true);
                var textInput = row.Q<TextField>("mapping-blendshape-name").Q<TextElement>();
                var textMenu = new DropdownMenu();
                using (var populate = ContextualMenuPopulateEvent.GetPooled(null, textMenu, textInput, null))
                    textInput.SendEvent(populate);
                var textActions = textMenu.MenuItems().OfType<DropdownMenuAction>().Select(item => item.name).ToArray();
                Assert.That(textActions, Does.Contain("Copy").And.Contain("Paste"));
                Assert.That(textActions, Does.Not.Contain(RevertMappingOverrideMenuItem));
                yield return RightClickMenuAction(row.Q<Label>(className: "nft-mapping-key"), apply, apply);
                var prefabMappings = prefab.GetComponent<ModularAvatarNativeFT>().BlendshapeSets[0]!.Mappings;
                Assert.That(prefabMappings[jawIndex]!.BlendshapeName, Is.EqualTo("AppliedJaw"));
                Assert.That(prefabMappings[jawIndex]!.Multiplier, Is.EqualTo(4));
                Assert.That(prefabMappings[neighborIndex]!.Multiplier, Is.EqualTo(1),
                    "Applying the mapping must not apply a neighboring override.");
                Assert.That(configuration.BlendshapeSets[0]!.Mappings[jawIndex]!.BlendshapeName, Is.EqualTo("AppliedJaw"));
                Assert.That(configuration.BlendshapeSets[0]!.Mappings[jawIndex]!.Multiplier, Is.EqualTo(4));
                Assert.That(configuration.BlendshapeSets[0]!.Mappings[neighborIndex]!.Multiplier, Is.EqualTo(2));
                AssertFieldOverrides(name: false, multiplier: false);
                AssertRowOverride(VisibleMappingRow(), false);

                search.value = mappingInputNames[neighborIndex];
                AssertRowOverride(VisibleMappingRow(), true);
            }
            finally
            {
                window.Close();
                Object.DestroyImmediate(editor);
                Assert.That(AssetDatabase.DeleteAsset(prefabPath), Is.True);
                Assert.That(AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath),
                    Is.Null, "The temporary prefab must be cleaned up.");
            }
        }

        [UnityTest]
        public IEnumerator ClearingAlignedInheritedDuplicateKeepsItsKeyApplyAndRevertActions()
        {
            const string key = "EyeClosedRight";
            const string folder = "Assets/ZZZ_Temp";
            if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder("Assets", "ZZZ_Temp");
            var path = AssetDatabase.GenerateUniqueAssetPath($"{folder}/NativeFaceTrackingDuplicateOverride.prefab");
            var set = SetWithJaw("Set", "Jaw");
            set.Mappings.Add(new BlendshapeMapping { InputName = key, BlendshapeName = "FirstEye", Multiplier = 2 });
            set.Mappings.Add(new BlendshapeMapping { InputName = key, BlendshapeName = "SecondEye", Multiplier = 3 });
            var source = CreateAvatar(out _);
            var sourceSets = source.AddComponent<ModularAvatarNativeFT>().BlendshapeSets;
            sourceSets.Add(set);
            var prefab = PrefabUtility.SaveAsPrefabAsset(source, path);
            var instance = TrackObject((GameObject)PrefabUtility.InstantiatePrefab(prefab)).GetComponent<ModularAvatarNativeFT>();
            var editor = (NativeFacialTrackingEditor)Editor.CreateEditor(instance);
            var window = EditorWindow.GetWindow<MappingInspectorTestWindow>();
            window.position = new Rect(0, 0, 640, 800);
            try
            {
                const int setIndex = 0;
                using (var instanceObject = new SerializedObject(instance))
                {
                    var sets = instanceObject.FindProperty(nameof(ModularAvatarNativeFT.m_blendshapeSets));
                    var jaw = sets.GetArrayElementAtIndex(setIndex).FindPropertyRelative(nameof(BlendshapeSet.m_mappings))
                        .GetArrayElementAtIndex(0);
                    jaw.FindPropertyRelative(nameof(BlendshapeMapping.m_blendshapeName)).stringValue = "InstanceJaw";
                    instanceObject.ApplyModifiedProperties();
                }

                var inspector = new InspectorElement(editor);
                inspector.style.width = 480;
                MountInspector(window, editor, inspector);
                yield return null;
                var tree = inspector.Q<TreeView>("mapping-tree");
                var search = inspector.Q<ToolbarSearchField>("mapping-search");
                var apply = ApplyPrefabMenuItem(path);

                void RemoveFirstEye()
                {
                    search.value = key;
                    inspector.panel.Pick(Vector2.zero);
                    var remove = tree.GetRootElementForIndex(1).Query<Button>().ToList().Single(button => button.text == "×");
                    using var click = NavigationSubmitEvent.GetPooled();
                    click.target = remove;
                    remove.SendEvent(click);
                    Assert.That(instance.BlendshapeSets[setIndex]!.Mappings[1]!.InputName, Is.Empty);
                    Assert.That(instance.BlendshapeSets[setIndex]!.Mappings[1]!.BlendshapeName, Is.Empty);
                    search.value = "";
                }

                IEnumerator ChooseOnClearedRow(string action)
                {
                    var index = Enumerable.Range(0, tree.itemsSource.Count).Single(i =>
                    {
                        var row = tree.GetItemDataForIndex<MappingTreeNode>(i);
                        return row.Ordinal == 1 && row.Key.Length == 0;
                    });
                    inspector.panel.Pick(Vector2.zero);
                    tree.ScrollToItem(index);
                    yield return null;
                    inspector.panel.Pick(Vector2.zero);
                    var unsetKey = tree.GetRootElementForIndex(index).Q<Button>(className: "nft-mapping-key");
                    var menu = new DropdownMenu();
                    using (var populate = ContextualMenuPopulateEvent.GetPooled(null, menu, unsetKey, null))
                    {
                        unsetKey.SendEvent(populate);
                        menu.PrepareForDisplay(populate);
                    }
                    var actions = menu.MenuItems().OfType<DropdownMenuAction>().ToArray();
                    Assert.That(actions.Where(item => item.status == DropdownMenuAction.Status.Normal).Select(item => item.name),
                        Is.EquivalentTo(new[] { apply, RevertMappingOverrideMenuItem }));
                    actions.Single(item => item.name == action).Execute();
                }

                RemoveFirstEye();
                yield return ChooseOnClearedRow(RevertMappingOverrideMenuItem);
                var reverted = instance.BlendshapeSets[setIndex]!.Mappings[1]!;
                Assert.That(reverted.InputName, Is.EqualTo(key));
                Assert.That(reverted.BlendshapeName, Is.EqualTo("FirstEye"));
                Assert.That(reverted.Multiplier, Is.EqualTo(2));
                Assert.That(instance.BlendshapeSets[setIndex]!.Mappings[0]!.BlendshapeName, Is.EqualTo("InstanceJaw"));

                RemoveFirstEye();
                yield return ChooseOnClearedRow(apply);
                var mappings = AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponent<ModularAvatarNativeFT>()
                    .BlendshapeSets[0]!.Mappings;
                Assert.That(mappings.Select(mapping => mapping!.InputName), Is.EqualTo(new[] { "JawOpen", "", key }));
                Assert.That(mappings.Select(mapping => mapping!.BlendshapeName), Is.EqualTo(new[] { "Jaw", "", "SecondEye" }));
                Assert.That(instance.BlendshapeSets[setIndex]!.Mappings.Select(mapping => mapping!.InputName),
                    Is.EqualTo(new[] { "JawOpen", "", key }));
                Assert.That(instance.BlendshapeSets[setIndex]!.Mappings[0]!.BlendshapeName, Is.EqualTo("InstanceJaw"));
                using var serialized = new SerializedObject(instance);
                var slot = serialized.FindProperty(nameof(ModularAvatarNativeFT.m_blendshapeSets)).GetArrayElementAtIndex(setIndex)
                    .FindPropertyRelative(nameof(BlendshapeSet.m_mappings)).GetArrayElementAtIndex(1);
                Assert.That(slot.FindPropertyRelative(nameof(BlendshapeMapping.m_inputName)).prefabOverride, Is.False);
                Assert.That(slot.FindPropertyRelative(nameof(BlendshapeMapping.m_blendshapeName)).prefabOverride, Is.False);
            }
            finally
            {
                window.Close();
                Undo.ClearUndo(instance);
                Object.DestroyImmediate(editor);
                Assert.That(AssetDatabase.DeleteAsset(path), Is.True);
            }
        }

        private static readonly bool[] SetStructureChanges = { false, true };

        [UnityTest]
        public IEnumerator BlendshapeSetStructureOverrideAppliesFromListOnly(
            [ValueSource(nameof(SetStructureChanges))] bool replaceInheritedSet)
        {
            const string prefabFolder = "Assets/ZZZ_Temp";
            if (!AssetDatabase.IsValidFolder(prefabFolder))
                AssetDatabase.CreateFolder("Assets", "ZZZ_Temp");
            var prefabPath = AssetDatabase.GenerateUniqueAssetPath($"{prefabFolder}/NativeFaceTrackingSetStructure.prefab");

            var source = CreateAvatar(out _);
            var sourceSets = source.AddComponent<ModularAvatarNativeFT>().BlendshapeSets;
            var inheritedSet = SetWithJaw("Inherited", "BaseJaw");
            inheritedSet.DefaultWeight = .25f;
            sourceSets.Add(inheritedSet);
            if (!replaceInheritedSet)
            {
                sourceSets.Add(SetWithJaw("Retained", "RetainedJaw"));
                sourceSets.Add(SetWithJaw("Removed", "RemovedJaw"));
            }
            var prefab = PrefabUtility.SaveAsPrefabAsset(source, prefabPath);
            var instance = TrackObject((GameObject)PrefabUtility.InstantiatePrefab(prefab));
            var configuration = instance.GetComponent<ModularAvatarNativeFT>();

            long[] SetIds(ModularAvatarNativeFT component)
            {
                using var serialized = new SerializedObject(component);
                var sets = serialized.FindProperty(nameof(ModularAvatarNativeFT.m_blendshapeSets));
                return Enumerable.Range(0, sets.arraySize).Select(i => sets.GetArrayElementAtIndex(i).managedReferenceId)
                    .ToArray();
            }

            var originalIds = SetIds(prefab.GetComponent<ModularAvatarNativeFT>());
            Assert.That(SetIds(configuration), Is.EqualTo(originalIds));

            var editor = (NativeFacialTrackingEditor)Editor.CreateEditor(configuration);
            var window = EditorWindow.GetWindow<MappingInspectorTestWindow>();
            window.position = new Rect(0, 0, 640, 800);
            try
            {
                using (var serialized = new SerializedObject(configuration))
                {
                    var sets = serialized.FindProperty(nameof(ModularAvatarNativeFT.m_blendshapeSets));
                    var inherited = sets.GetArrayElementAtIndex(0);
                    if (replaceInheritedSet)
                    {
                        // Identical contents must not hide the fact that this is a different managed reference.
                        var replacement = SetWithJaw("Inherited", "BaseJaw");
                        replacement.DefaultWeight = .25f;
                        inherited.managedReferenceValue = replacement;
                    }
                    else
                    {
                        inherited.FindPropertyRelative(nameof(BlendshapeSet.m_name)).stringValue = "Instance Inherited";
                        inherited.FindPropertyRelative(nameof(BlendshapeSet.m_defaultWeight)).floatValue = .5f;
                        var inheritedMapping = inherited.FindPropertyRelative(nameof(BlendshapeSet.m_mappings))
                            .GetArrayElementAtIndex(0);
                        inheritedMapping.FindPropertyRelative(nameof(BlendshapeMapping.m_blendshapeName)).stringValue = "InstanceJaw";
                        inheritedMapping.FindPropertyRelative(nameof(BlendshapeMapping.m_multiplier)).floatValue = 2;
                        sets.DeleteArrayElementAtIndex(2);
                        Assert.That(sets.MoveArrayElement(1, 0), Is.True);
                        sets.arraySize = 3;
                        sets.GetArrayElementAtIndex(2).managedReferenceValue = SetWithJaw("Added", "AddedJaw");
                        Assert.That(sets.MoveArrayElement(2, 0), Is.True);
                    }
                    serialized.ApplyModifiedProperties();
                }

                var instanceIds = SetIds(configuration);
                Assert.That(originalIds, Has.No.Member(instanceIds[0]));
                if (!replaceInheritedSet)
                {
                    Assert.That(instanceIds.Skip(1), Is.EqualTo(new[] { originalIds[1], originalIds[0] }));
                }

                var inspector = new InspectorElement(editor);
                inspector.style.width = 480;
                inspector.style.flexShrink = 0;
                MountInspector(window, editor, inspector);
                yield return null;
                var list = CollectionList(inspector, "set-list");
                var listContainer = inspector.Q("set-list-container");
                var listHeading = listContainer.Q<Label>("set-list-label");
                var details = inspector.Q("set-details");

                void AssertTitleStyle(string title, FontStyle expected)
                {
                    inspector.panel.Pick(Vector2.zero);
                    var label = list.Query<Label>().ToList().Single(item => item.text == title);
                    Assert.That(label.resolvedStyle.unityFontStyleAndWeight, Is.EqualTo(expected), title);
                }

                Assert.That(listHeading, Is.Not.Null);
                Assert.That(listContainer.ClassListContains("nft-set-list-prefab-override"), Is.True);
                inspector.panel.Pick(Vector2.zero); // Resolve the wrapper's marker style.
                Assert.That(listContainer.resolvedStyle.borderLeftWidth, Is.GreaterThan(0));
                Assert.That((Color32)listContainer.resolvedStyle.borderLeftColor,
                    Is.EqualTo(new Color32(0x3a, 0x72, 0xb0, 0xff)));

                if (!replaceInheritedSet)
                {
                    AssertTitleStyle("Instance Inherited", FontStyle.Bold);
                    AssertTitleStyle("Retained", FontStyle.Normal);
                    SelectListRow(list, 2);
                    Assert.That(SetDetailPath(details), Does.Contain("Array.data[2]"),
                        "The inherited set should keep its native property field after moving to a different index.");
                }
                AssertTitleStyle(replaceInheritedSet ? "Inherited" : "Added", FontStyle.Normal);
                SelectListRow(list, 0);
                Assert.That(details.Query<PropertyField>().ToList().Any(field =>
                    field.bindingPath == $"{nameof(ModularAvatarNativeFT.m_blendshapeSets)}.Array.data[0].{nameof(BlendshapeSet.m_name)}"
                    || field.bindingPath == $"{nameof(ModularAvatarNativeFT.m_blendshapeSets)}.Array.data[0].{nameof(BlendshapeSet.m_defaultWeight)}"),
                    Is.False, "The new set's scalar fields must not expose independent prefab overrides.");
                var nameField = details.Q<TextField>("set-name");
                var weightField = details.Q<Slider>("set-default-weight");
                Assert.That(nameField, Is.Not.Null);
                Assert.That(weightField, Is.Not.Null);
                Assert.That(nameField.value, Is.EqualTo(replaceInheritedSet ? "Inherited" : "Added"));
                nameField.value = "Applied Set";
                weightField.value = .75f;
                Assert.That(configuration.BlendshapeSets[0]!.Name, Is.EqualTo("Applied Set"));
                Assert.That(configuration.BlendshapeSets[0]!.DefaultWeight, Is.EqualTo(.75f));

                details.Q<ToolbarSearchField>("mapping-search").value = "JawOpen";
                yield return null;
                inspector.panel.Pick(Vector2.zero); // Resolve the filtered virtualized row.
                var row = details.Q<TreeView>("mapping-tree").GetRootElementForIndex(1);
                var mappingField = row?.Q<TextField>("mapping-blendshape-name");
                Assert.That(mappingField?.value, Is.EqualTo(replaceInheritedSet ? "BaseJaw" : "AddedJaw"));
                var columns = row.Q(className: "nft-mapping-columns");
                Assert.That(columns.ClassListContains("nft-mapping-prefab-override"), Is.False);
                Assert.That(columns.resolvedStyle.borderLeftColor.a, Is.Zero);
                var key = columns.Q<Label>(className: "nft-mapping-key");
                var rowMenu = new DropdownMenu();
                using (var populate = ContextualMenuPopulateEvent.GetPooled(null, rowMenu, key, null))
                    key.SendEvent(populate);
                Assert.That(rowMenu.MenuItems().OfType<DropdownMenuAction>(), Is.Empty,
                    "A mapping in a new set must not offer separate prefab actions.");
                mappingField!.value = "AppliedJaw";
                row.Q<FloatField>("mapping-multiplier").value = 3;
                yield return null;
                AssertTitleStyle("Applied Set", FontStyle.Normal);

                var applySets = ApplyPrefabMenuItem(prefabPath);
                yield return CaptureRightClickMenu(listContainer, actions =>
                {
                    Assert.That(actions.Select(item => item.name),
                        Is.EquivalentTo(new[] { applySets, RevertMappingOverrideMenuItem }));
                    Assert.That(actions.Select(item => item.status),
                        Is.All.EqualTo(DropdownMenuAction.Status.Normal));
                    Assert.That(SetIds(prefab.GetComponent<ModularAvatarNativeFT>()), Is.EqualTo(originalIds),
                        "Opening the menu must not apply the list.");
                    actions.Single(item => item.name == applySets).Execute();
                }, listHeading);
                yield return null;

                var appliedConfiguration = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath)
                    .GetComponent<ModularAvatarNativeFT>();
                var applied = appliedConfiguration.BlendshapeSets;
                Assert.That(SetIds(appliedConfiguration), Is.EqualTo(instanceIds));
                Assert.That(SetIds(configuration), Is.EqualTo(instanceIds));
                Assert.That(applied.Select(set => set!.Name), Is.EqualTo(replaceInheritedSet
                    ? new[] { "Applied Set" }
                    : new[] { "Applied Set", "Retained", "Inherited" }));
                Assert.That(applied.Select(set => set!.Mappings.Single()!.BlendshapeName), Is.EqualTo(replaceInheritedSet
                    ? new[] { "AppliedJaw" }
                    : new[] { "AppliedJaw", "RetainedJaw", "BaseJaw" }));
                Assert.That(applied[0]!.DefaultWeight, Is.EqualTo(.75f));
                Assert.That(applied[0]!.Mappings.Single()!.InputName, Is.EqualTo("JawOpen"));
                Assert.That(applied[0]!.Mappings.Single()!.Multiplier, Is.EqualTo(3));
                var appliedInstanceSet = configuration.BlendshapeSets[0]!;
                Assert.That(appliedInstanceSet.Name, Is.EqualTo("Applied Set"));
                Assert.That(appliedInstanceSet.DefaultWeight, Is.EqualTo(.75f));
                Assert.That(appliedInstanceSet.Mappings.Single()!.BlendshapeName, Is.EqualTo("AppliedJaw"));
                Assert.That(appliedInstanceSet.Mappings.Single()!.Multiplier, Is.EqualTo(3));
                if (!replaceInheritedSet)
                {
                    Assert.That(applied[2]!.DefaultWeight, Is.EqualTo(.25f));
                    Assert.That(applied[2]!.Mappings.Single()!.Multiplier, Is.EqualTo(1));
                    var instanceSet = configuration.BlendshapeSets[2]!;
                    Assert.That(instanceSet.Name, Is.EqualTo("Instance Inherited"));
                    Assert.That(instanceSet.DefaultWeight, Is.EqualTo(.5f));
                    Assert.That(instanceSet.Mappings.Single()!.BlendshapeName, Is.EqualTo("InstanceJaw"));
                    Assert.That(instanceSet.Mappings.Single()!.Multiplier, Is.EqualTo(2));
                    AssertTitleStyle("Instance Inherited", FontStyle.Bold);
                    AssertTitleStyle("Applied Set", FontStyle.Normal);
                }
                Assert.That(listContainer.ClassListContains("nft-set-list-prefab-override"), Is.False,
                    "Applying the list must clear the structural override marker.");
                inspector.panel.Pick(Vector2.zero);
                Assert.That(listContainer.resolvedStyle.borderLeftColor.a, Is.Zero);

                if (!replaceInheritedSet)
                {
                    SelectListRow(list, 2);
                    using (var serialized = new SerializedObject(configuration))
                    {
                        var path = $"{nameof(ModularAvatarNativeFT.m_blendshapeSets)}.Array.data[2]";
                        PrefabUtility.RevertPropertyOverride(serialized.FindProperty($"{path}.{nameof(BlendshapeSet.m_name)}"),
                            InteractionMode.AutomatedAction);
                        serialized.Update();
                        PrefabUtility.RevertPropertyOverride(serialized.FindProperty($"{path}.{nameof(BlendshapeSet.m_defaultWeight)}"),
                            InteractionMode.AutomatedAction);
                    }
                    yield return null;
                    Assert.That(configuration.BlendshapeSets[2]!.Name, Is.EqualTo("Inherited"));
                    Assert.That(configuration.BlendshapeSets[2]!.DefaultWeight, Is.EqualTo(.25f));
                    details.Q<ToolbarSearchField>("mapping-search").value = "JawOpen";
                    yield return null;
                    AssertTitleStyle("Inherited", FontStyle.Bold);
                    var inheritedRow = details.Q<TreeView>("mapping-tree").GetRootElementForIndex(1);
                    yield return RightClickMenuAction(inheritedRow.Q<Label>(className: "nft-mapping-key"),
                        RevertMappingOverrideMenuItem, applyLabel: applySets);
                    Assert.That(configuration.BlendshapeSets[2]!.Mappings.Single()!.BlendshapeName, Is.EqualTo("BaseJaw"));
                    Assert.That(configuration.BlendshapeSets[2]!.Mappings.Single()!.Multiplier, Is.EqualTo(1));
                    AssertTitleStyle("Inherited", FontStyle.Normal);
                }

                var appliedNames = applied.Select(set => set!.Name).ToArray();
                list.viewController.AddItems(1);
                Assert.That(configuration.BlendshapeSets, Has.Count.EqualTo(appliedNames.Length + 1));
                Assert.That(listContainer.ClassListContains("nft-set-list-prefab-override"), Is.True);
                yield return CaptureRightClickMenu(listContainer, actions =>
                {
                    var revert = actions.Single(item => item.name == RevertMappingOverrideMenuItem);
                    Assert.That(revert.status, Is.EqualTo(DropdownMenuAction.Status.Normal));
                    revert.Execute();
                }, listHeading);
                Assert.That(configuration.BlendshapeSets.Select(set => set!.Name), Is.EqualTo(appliedNames));
                Assert.That(listContainer.ClassListContains("nft-set-list-prefab-override"), Is.False);
            }
            finally
            {
                window.Close();
                Undo.ClearUndo(configuration);
                Object.DestroyImmediate(editor);
                Assert.That(AssetDatabase.DeleteAsset(prefabPath), Is.True);
            }
        }

        [UnityTest]
        public IEnumerator SetListApplyDoesNotWriteDuringAnimationPreview()
        {
            const string folder = "Assets/ZZZ_Temp";
            if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder("Assets", "ZZZ_Temp");
            var prefabPath = AssetDatabase.GenerateUniqueAssetPath($"{folder}/NativeFTPreviewApply.prefab");
            var source = CreateAvatar(out _);
            source.AddComponent<ModularAvatarNativeFT>().BlendshapeSets.Add(SetWithJaw("Inherited", "OriginalJaw"));
            var prefab = PrefabUtility.SaveAsPrefabAsset(source, prefabPath);
            var instance = TrackObject((GameObject)PrefabUtility.InstantiatePrefab(prefab));
            var configuration = instance.GetComponent<ModularAvatarNativeFT>();
            var editor = Editor.CreateEditor(configuration);
            var window = EditorWindow.GetWindow<MappingInspectorTestWindow>();
            window.position = new Rect(0, 0, 640, 800);
            var inspector = new InspectorElement(editor);
            var previewStarted = false;
            try
            {
                MountInspector(window, editor, inspector);
                yield return null;
                InvokeAdd(CollectionList(inspector, "set-list"));
                var list = inspector.Q("set-list-container");
                var heading = list.Q<Label>("set-list-label");
                var applyLabel = ApplyPrefabMenuItem(prefabPath);
                DropdownMenuAction? cachedApply = null;
                yield return CaptureRightClickMenu(list, actions =>
                {
                    cachedApply = actions.Single(action => action.name == applyLabel);
                    Assert.That(cachedApply.status, Is.EqualTo(DropdownMenuAction.Status.Normal));
                }, heading);

                AnimationMode.StartAnimationMode();
                previewStarted = true;
                cachedApply!.Execute();
                yield return CaptureRightClickMenu(list, actions =>
                    Assert.That(actions.Single(action => action.name == applyLabel).status,
                        Is.EqualTo(DropdownMenuAction.Status.Disabled)), heading);
                Assert.That(prefab.GetComponent<ModularAvatarNativeFT>().BlendshapeSets.Select(set => set!.Name),
                    Is.EqualTo(new[] { "Inherited" }));
                Assert.That(configuration.BlendshapeSets, Has.Count.EqualTo(2));
            }
            finally
            {
                if (previewStarted) AnimationMode.StopAnimationMode();
                window.Close();
                Undo.ClearUndo(configuration);
                Object.DestroyImmediate(editor);
                AssetDatabase.DeleteAsset(prefabPath);
            }
        }

        [UnityTest]
        public IEnumerator SetSelectionFollowsUndoAndClampsOnImport()
        {
            var component = CreateAvatar(out var descriptor).AddComponent<ModularAvatarNativeFT>();
            component.BlendshapeSets.AddRange(new[] { Set("First"), SetWithJaw("Keep", "KeptJaw"), Set("Last"), null, null });
            var editor = Editor.CreateEditor(component);
            var window = EditorWindow.GetWindow<MappingInspectorTestWindow>();
            window.position = new Rect(0, 0, 640, 800);
            var inspector = new InspectorElement(editor);
            try
            {
                MountInspector(window, editor, inspector);
                yield return null;
                var list = CollectionList(inspector, "set-list");
                const string path = nameof(ModularAvatarNativeFT.m_blendshapeSets);
                Undo.IncrementCurrentGroup();
                using (var serialized = new SerializedObject(component))
                {
                    var sets = serialized.FindProperty(path);
                    for (var i = 0; i < 5; i++)
                    {
                        var index = sets.arraySize++;
                        sets.GetArrayElementAtIndex(index).managedReferenceValue = Set("Inserted");
                        sets.MoveArrayElement(index, 0);
                    }
                    serialized.ApplyModifiedProperties();
                }
                // Flush the inspector refresh for setup without depending on the UI Toolkit binding interval.
                typeof(NativeFacialTrackingEditor).GetMethod("RefreshCollections", BindingFlags.Instance | BindingFlags.NonPublic)
                    .Invoke(editor, new object[] { false });
                SelectListRow(list, 6);
                Assert.That(ProjectedJaw(inspector), Is.EqualTo("KeptJaw"));
                Undo.FlushUndoRecordObjects();
                Undo.PerformUndo();
                Assert.That(list.selectedIndex, Is.EqualTo(1));
                Assert.That(ProjectedJaw(inspector), Is.EqualTo("KeptJaw"));

                SelectListRow(list, 4);
                Assert.That(list.selectedIndex, Is.EqualTo(4));
                Assert.That(inspector.Q("set-details").ClassListContains("nft-hidden"), Is.True);

                SelectListRow(list, 2);
                descriptor.faceTrackingBlendshapesSetList = new List<VRCAvatarDescriptor.FaceTrackingBlendshapesSet>
                {
                    NativeSet("Last"), NativeSet("First"),
                };
                // Exercise the import refresh without opening the confirmation dialog.
                typeof(NativeFacialTrackingEditor).GetMethod("CopyConfiguration", BindingFlags.Instance | BindingFlags.NonPublic)
                    .Invoke(editor, new object[] { true, descriptor, "Import face tracking" });
                Assert.That(component.BlendshapeSets.Select(set => set!.Name), Is.EqualTo(new[] { "Last", "First" }));
                Assert.That(list.selectedIndex, Is.EqualTo(1), "Replacement clamps the old index rather than following an old row.");
                Assert.That(SetDetailPath(inspector.Q("set-details")), Does.Contain("Array.data[1]"));
            }
            finally
            {
                window.Close();
                Undo.ClearUndo(component);
                Object.DestroyImmediate(editor);
            }
        }

        public enum SetListApplyCase
        {
            Delete,
            Reorder,
            ReorderVariant,
        }

        private static readonly SetListApplyCase[] SetListApplyCases =
            (SetListApplyCase[])Enum.GetValues(typeof(SetListApplyCase));

        [UnityTest]
        public IEnumerator ApplyingSetListRestoresStructuralInheritance(
            [ValueSource(nameof(SetListApplyCases))] SetListApplyCase change)
        {
            const string path = nameof(ModularAvatarNativeFT.m_blendshapeSets);
            const string folder = "Assets/ZZZ_Temp";
            if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder("Assets", "ZZZ_Temp");
            var prefabPath = AssetDatabase.GenerateUniqueAssetPath($"{folder}/NativeFTSetList.prefab");
            var variantPath = AssetDatabase.GenerateUniqueAssetPath($"{folder}/NativeFTSetListVariant.prefab");
            var source = CreateAvatar(out _);
            source.AddComponent<ModularAvatarNativeFT>().BlendshapeSets.AddRange(new[]
            {
                SetWithJaw("A", "BaseJaw"), SetWithJaw("B", "OtherJaw"),
            });
            var prefab = PrefabUtility.SaveAsPrefabAsset(source, prefabPath);
            var instance = TrackObject((GameObject)PrefabUtility.InstantiatePrefab(prefab));
            var window = EditorWindow.GetWindow<MappingInspectorTestWindow>();
            window.position = new Rect(0, 0, 640, 800);
            Editor? editor = null;
            try
            {
                if (change == SetListApplyCase.ReorderVariant)
                {
                    prefab = PrefabUtility.SaveAsPrefabAsset(instance, variantPath);
                    instance = TrackObject((GameObject)PrefabUtility.InstantiatePrefab(prefab));
                }
                using (var serialized = new SerializedObject(instance.GetComponent<ModularAvatarNativeFT>()))
                {
                    var sets = serialized.FindProperty(path);
                    if (change == SetListApplyCase.Delete)
                        sets.DeleteArrayElementAtIndex(1);
                    else
                        sets.MoveArrayElement(0, 1);
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                }

                var configuration = instance.GetComponent<ModularAvatarNativeFT>();
                using (var serialized = new SerializedObject(configuration))
                {
                    var sets = serialized.FindProperty(path);
                    var last = sets.GetArrayElementAtIndex(sets.arraySize - 1);
                    last.FindPropertyRelative(nameof(BlendshapeSet.m_defaultWeight)).floatValue = .25f;
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                }

                editor = Editor.CreateEditor(configuration);
                var inspector = new InspectorElement(editor);
                MountInspector(window, editor, inspector);
                yield return null;
                var list = inspector.Q("set-list-container");
                var apply = ApplyPrefabMenuItem(change == SetListApplyCase.ReorderVariant ? variantPath : prefabPath);
                if (change == SetListApplyCase.ReorderVariant)
                {
                    // A stale action targeting the base must not bypass the immediate variant.
                    typeof(NativeFacialTrackingEditor).GetMethod("ChangeSetListOverride",
                            BindingFlags.Instance | BindingFlags.NonPublic)
                        .Invoke(editor, new object[] { prefabPath });
                    Assert.That(AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath)
                            .GetComponent<ModularAvatarNativeFT>().BlendshapeSets.Select(set => set!.Name),
                        Is.EqualTo(new[] { "A", "B" }));
                    Assert.That(configuration.BlendshapeSets.Select(set => set!.Name), Is.EqualTo(new[] { "B", "A" }));
                }
                yield return CaptureRightClickMenu(list, actions =>
                    actions.Single(item => item.name == apply).Execute(), list.Q<Label>("set-list-label"));

                var prefabConfiguration = prefab.GetComponent<ModularAvatarNativeFT>();
                Assert.That(prefabConfiguration.BlendshapeSets.Select(set => set!.Name), Is.EqualTo(
                    change == SetListApplyCase.Delete ? new[] { "A" } : new[] { "B", "A" }));
                Assert.That(prefabConfiguration.BlendshapeSets.Single(set => set!.Name == "A")!.DefaultWeight,
                    Is.EqualTo(1));

                using (var serialized = new SerializedObject(prefabConfiguration))
                {
                    var sets = serialized.FindProperty(path);
                    var index = sets.arraySize;
                    sets.arraySize++;
                    sets.GetArrayElementAtIndex(index).managedReferenceValue = SetWithJaw("C", "NewJaw");
                    sets.MoveArrayElement(index, 0);
                    if (change != SetListApplyCase.Delete) sets.MoveArrayElement(2, 1);
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                    AssetDatabase.SaveAssetIfDirty(prefabConfiguration);
                }

                Assert.That(configuration.BlendshapeSets.Select(set => set!.Name), Is.EqualTo(
                    change == SetListApplyCase.Delete ? new[] { "C", "A" } : new[] { "C", "A", "B" }),
                    "Neither a stale array size nor a stale slot override may mask later prefab edits.");
                Assert.That(configuration.BlendshapeSets[1]!.DefaultWeight, Is.EqualTo(.25f),
                    "The inherited field override must follow its managed reference.");
            }
            finally
            {
                window.Close();
                if (editor != null)
                {
                    Undo.ClearUndo(editor.target);
                    Object.DestroyImmediate(editor);
                }
                if (change == SetListApplyCase.ReorderVariant) AssetDatabase.DeleteAsset(variantPath);
                AssetDatabase.DeleteAsset(prefabPath);
            }
        }

        [Test]
        public void BehaviorTargetsShowOnlyTheirRelevantFieldsAndLabels()
        {
            var root = CreateAvatar(out _);
            var component = root.AddComponent<ModularAvatarNativeFT>();
            component.ParameterBehaviors.AddRange(new[]
            {
                Behavior("Animator", BehaviorTarget.ForwardToAnimator, "Stale Set", "Stale Shape", "Stale Weight"),
                Behavior("Stale Animator", BehaviorTarget.ApplyBlendSetWeight, "Target Set", "Stale Shape", "Stale Weight"),
                Behavior("Stale Animator", BehaviorTarget.ApplyToBlendshape, "Stale Set", "Shape", "Weight Set"),
                Behavior("Stale Animator", BehaviorTarget.ApplyToBlendshape, "Stale Set", "", "Weight Only"),
                Behavior("Stale Animator", BehaviorTarget.LimitBlendshapeMax, "Stale Set", "Max Shape"),
                Behavior("Stale Animator", BehaviorTarget.LimitBlendshapeMin, "Stale Set"),
            });
            var expectedLabels = new[]
            {
                "Forward to Animator: Animator",
                "Apply Blendshape Set Weight: Target Set",
                "Apply to Blendshape: Weight Set/Shape",
                "Apply to Blendshape: Weight Only/",
                "Limit Max: Max Shape",
                "Limit Min",
            };

            using (var serialized = new SerializedObject(component))
            {
                var behaviors = serialized.FindProperty(nameof(ModularAvatarNativeFT.m_parameterBehaviors));
                for (var index = 0; index < behaviors.arraySize; index++)
                    Assert.That(BehaviorLabel(behaviors.GetArrayElementAtIndex(index)), Is.EqualTo(expectedLabels[index]));
            }

            var original = EditorJsonUtility.ToJson(component);
            var document = CreateRoot("Inspector host").AddComponent<UIDocument>();
            document.panelSettings = TrackObject(ScriptableObject.CreateInstance<PanelSettings>());
            var editor = (NativeFacialTrackingEditor)Editor.CreateEditor(component);
            var inspector = editor.CreateInspectorGUI();
            try
            {
                document.rootVisualElement.Add(inspector);
                var list = CollectionList(inspector, "behavior-list");
                var details = inspector.Q<VisualElement>("behavior-details");

                for (var index = 0; index < component.ParameterBehaviors.Count; index++)
                {
                    SelectListRow(list, index);
                    var mode = component.ParameterBehaviors[index]!.Target;
                    Assert.That(details.Q<VisualElement>("behavior-animator-parameter").ClassListContains("nft-hidden"),
                        Is.EqualTo(mode != BehaviorTarget.ForwardToAnimator));
                    Assert.That(details.Q<VisualElement>("behavior-target-set").ClassListContains("nft-hidden"),
                        Is.EqualTo(mode != BehaviorTarget.ApplyBlendSetWeight));
                    var shapeMode = mode is BehaviorTarget.ApplyToBlendshape or BehaviorTarget.LimitBlendshapeMax
                        or BehaviorTarget.LimitBlendshapeMin;
                    Assert.That(details.Q<VisualElement>("behavior-target-shape").ClassListContains("nft-hidden"),
                        Is.EqualTo(!shapeMode));
                    Assert.That(details.Q<VisualElement>("behavior-weight-set").ClassListContains("nft-hidden"),
                        Is.EqualTo(!shapeMode));
                }

                Assert.That(EditorJsonUtility.ToJson(component), Is.EqualTo(original),
                    "Inspecting target-specific rows must preserve inactive serialized fields.");
            }
            finally
            {
                inspector.RemoveFromHierarchy();
                document.panelSettings = null;
                Object.DestroyImmediate(editor);
            }
        }

        [Test]
        public void VisemeDampenPrerequisitesWarnOnlyForActiveIneffectiveModes()
        {
            void AssertInitialState(ModularAvatarNativeFT configuration, bool amountVisible,
                bool prerequisitesVisible)
            {
                var original = EditorJsonUtility.ToJson(configuration);
                var editor = (NativeFacialTrackingEditor)Editor.CreateEditor(configuration);
                var inspector = editor.CreateInspectorGUI();
                try
                {
                    var amount = inspector.Q<VisualElement>("viseme-dampen-amount");
                    var prerequisites = inspector.Q<HelpBox>("viseme-dampen-prerequisites");
                    Assert.That(amount, Is.Not.Null);
                    Assert.That(prerequisites, Is.Not.Null);
                    Assert.That(amount.ClassListContains("nft-hidden"), Is.EqualTo(!amountVisible));
                    Assert.That(prerequisites.ClassListContains("nft-hidden"), Is.EqualTo(!prerequisitesVisible));
                    Assert.That(EditorJsonUtility.ToJson(configuration), Is.EqualTo(original),
                        "Creating the inspector must not change its configuration.");
                }
                finally
                {
                    inspector.RemoveFromHierarchy();
                    Object.DestroyImmediate(editor);
                }
            }

            var root = CreateAvatar(out var descriptor);
            var component = root.AddComponent<ModularAvatarNativeFT>();

            // Both prerequisite sources can be mixed between the descriptor and this reusable component.
            descriptor.lipSync = VRC_AvatarDescriptor.LipSyncStyle.VisemeBlendShapeFaceTracking;
            descriptor.useAllTrackingKeys = false;
            component.MoveLipSyncToViseme = false;
            component.UseAllTrackingKeys = true;
            component.VisemeDampen = VisemeDampenOverride.DampenVisemes;
            AssertInitialState(component, amountVisible: true, prerequisitesVisible: false);

            descriptor.lipSync = VRC_AvatarDescriptor.LipSyncStyle.Default;
            descriptor.useAllTrackingKeys = true;
            component.MoveLipSyncToViseme = true;
            component.UseAllTrackingKeys = false;
            component.VisemeDampen = VisemeDampenOverride.DampenTracking;
            AssertInitialState(component, amountVisible: true, prerequisitesVisible: false);

            // Each unmet prerequisite independently makes dampening ineffective.
            descriptor.lipSync = VRC_AvatarDescriptor.LipSyncStyle.Default;
            descriptor.useAllTrackingKeys = true;
            component.MoveLipSyncToViseme = false;
            component.UseAllTrackingKeys = false;
            AssertInitialState(component, amountVisible: true, prerequisitesVisible: true);

            descriptor.lipSync = VRC_AvatarDescriptor.LipSyncStyle.VisemeBlendShapeFaceTracking;
            descriptor.useAllTrackingKeys = false;
            AssertInitialState(component, amountVisible: true, prerequisitesVisible: true);

            component.VisemeDampen = VisemeDampenOverride.None;
            AssertInitialState(component, amountVisible: false, prerequisitesVisible: false);
            component.VisemeDampen = VisemeDampenOverride.Unset;
            AssertInitialState(component, amountVisible: false, prerequisitesVisible: false);

            var module = TrackObject(new GameObject("Module")).AddComponent<ModularAvatarNativeFT>();
            module.VisemeDampen = VisemeDampenOverride.DampenVisemes;
            AssertInitialState(module, amountVisible: true, prerequisitesVisible: false);
        }


        private static IEnumerator RightClickMenuAction(Label input, string action, string applyLabel)
        {
            return CaptureRightClickMenu(input, actions =>
            {
                Assert.That(actions.Select(item => item.name),
                    Is.EquivalentTo(new[] { applyLabel, RevertMappingOverrideMenuItem }));

                var selected = actions.Single(item => item.name == action);
                Assert.That(selected.status, Is.EqualTo(DropdownMenuAction.Status.Normal), $"Menu action '{action}' must be enabled.");
                selected.Execute();
            });
        }

        private static IEnumerator CaptureRightClickMenu(VisualElement menuTarget, Action<DropdownMenuAction[]> inspect,
            VisualElement? hitTarget = null)
        {
            Assert.That(menuTarget, Is.Not.Null);
            hitTarget ??= menuTarget;
            var panel = menuTarget.panel;
            var root = panel.visualTree;
            var position = hitTarget.worldBound.center;
            var picked = panel.Pick(position);
            Assert.That(picked != null && (picked == hitTarget || hitTarget.Contains(picked)), Is.True,
                $"The menu trigger must be hit-testable at {position}; picked {picked}.");

            DropdownMenuAction[]? actions = null;
            void CaptureMenu(ContextualMenuPopulateEvent evt)
            {
                if (evt.target != menuTarget) return;
                evt.menu.PrepareForDisplay(evt);
                actions = evt.menu.MenuItems().OfType<DropdownMenuAction>().ToArray();
                evt.menu.MenuItems().Clear(); // Do not open the editor's native popup.
            }

            root.RegisterCallback<ContextualMenuPopulateEvent>(CaptureMenu);
            try
            {
                var mouse = new Event
                {
                    type = EventType.MouseDown, mousePosition = position, button = (int)MouseButton.RightMouse, clickCount = 1,
                };
                // Dispatch to the hit-tested element; synthetic events do not update Unity's cached mouse target.
#if UNITY_6000_0_OR_NEWER
                using (var down = PointerDownEvent.GetPooled(mouse))
                {
                    down.target = picked;
                    picked!.SendEvent(down);
                }
                mouse.type = EventType.MouseUp;
                using (var up = PointerUpEvent.GetPooled(mouse))
                {
                    up.target = picked;
                    picked!.SendEvent(up);
                }
#else
                using (var down = MouseDownEvent.GetPooled(mouse))
                {
                    down.target = picked;
                    picked!.SendEvent(down);
                }
                mouse.type = EventType.MouseUp;
                using (var up = MouseUpEvent.GetPooled(mouse))
                {
                    up.target = picked;
                    picked!.SendEvent(up);
                }
#endif
                yield return null;
            }
            finally
            {
                root.UnregisterCallback<ContextualMenuPopulateEvent>(CaptureMenu);
            }

            Assert.That(actions, Is.Not.Null, "Right-clicking the menu trigger must populate the menu.");
            inspect(actions!);
        }

        private static IEnumerable<NativeFacialTrackingEditor.MappingTreeNode> MappingLeaves(
            IEnumerable<TreeViewItemData<NativeFacialTrackingEditor.MappingTreeNode>> roots)
        {
            foreach (var root in roots)
            {
                if (root.data.IsHeading)
                {
                    foreach (var child in MappingLeaves(root.children)) yield return child;
                }
                else
                {
                    yield return root.data;
                }
            }
        }

        private static string? ProjectedJaw(VisualElement inspector)
        {
            var tree = inspector.Q<TreeView>("mapping-tree");
            for (var index = 0; index < tree.itemsSource.Count; index++)
            {
                var row = tree.GetItemDataForIndex<MappingTreeNode>(index);
                if (row.Key == "JawOpen") return row.Blendshape;
            }
            return null;
        }

        private static ListView CollectionList(VisualElement root, string listName)
        {
            var list = root.Q<ListView>(listName);
            Assert.That(list, Is.Not.Null, $"Collection list {listName} was not initialized.");
            Assert.That(list.viewController, Is.Not.Null, $"Collection list {listName} has no controller.");
            return list;
        }

        private static void SelectListRow(ListView list, int index)
        {
            list.selectedIndex = index;
        }

        private static void InvokeAdd(ListView list)
        {
            list.viewController.AddItems(1);
        }

        private static void InvokeRemove(ListView list, int index)
        {
            list.selectedIndex = index;
            list.viewController.RemoveItem(index);
        }

        private static void NativeReorder(ListView list, int source, int destination)
        {
            list.viewController.Move(source, destination);
        }

        private static string SetDetailPath(VisualElement details)
        {
            return details.Query<PropertyField>().ToList()
                .Single(field => field.bindingPath != null && field.bindingPath.EndsWith("." + nameof(BlendshapeSet.m_name), StringComparison.Ordinal))
                .bindingPath;
        }

    }
}
#endif
