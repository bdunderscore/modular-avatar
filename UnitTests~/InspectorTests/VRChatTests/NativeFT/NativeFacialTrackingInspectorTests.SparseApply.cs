#if MA_VRCSDK3_AVATARS_3_10_6_OR_NEWER
#nullable enable
using System.Collections;
using System.Linq;
using nadena.dev.modular_avatar.core;
using nadena.dev.modular_avatar.core.editor;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using static nadena.dev.modular_avatar.core.ModularAvatarNativeFT;
using static nadena.dev.modular_avatar.core.editor.NativeFacialTrackingEditor;
using Object = UnityEngine.Object;

namespace nadena.dev.modular_avatar.test.Tests
{
    public partial class NativeFacialTrackingInspectorTests
    {
        [UnityTest]
        public IEnumerator EmptyNameFieldsShowPlaceholderWithoutWritingIt()
        {
            var component = CreateAvatar(out _).AddComponent<ModularAvatarNativeFT>();
            component.BlendshapeSets.Add(SetWithJaw("Set", ""));
            component.ParameterBehaviors.Add(Behavior("", BehaviorTarget.ForwardToAnimator));
            component.ParameterBehaviors.Add(Behavior("", BehaviorTarget.ApplyBlendSetWeight));
            component.ParameterBehaviors.Add(Behavior("", BehaviorTarget.ApplyToBlendshape));
            var original = EditorJsonUtility.ToJson(component);
            var editor = (NativeFacialTrackingEditor)Editor.CreateEditor(component);
            var window = EditorWindow.GetWindow<MappingInspectorTestWindow>();
            try
            {
                var inspector = editor.CreateInspectorGUI();
                inspector.style.width = 480;
                MountInspector(window, editor, inspector);
                inspector.Q<ToolbarSearchField>("mapping-search").value = "JawOpen";
                yield return null;

                var tree = inspector.Q<TreeView>("mapping-tree");
                var mapping = tree.GetRootElementForIndex(1).Q<TextField>("mapping-blendshape-name");
                AssertPlaceholder(mapping, visible: true);
                Assert.That(mapping.value, Is.Empty);
                Assert.That(mapping.text, Is.Empty);
                var input = TypeMappingNameDraft(mapping, "Jaw");
                yield return null;
                AssertPlaceholder(mapping, visible: false);
                Assert.That(mapping.value, Is.Empty, "The placeholder must follow the draft, not the committed value.");
                Assert.That(mapping.text, Is.EqualTo("Jaw"));
                mapping.SelectAll();
                using (var delete = ExecuteCommandEvent.GetPooled("Delete"))
                {
                    delete.target = input;
                    input.SendEvent(delete);
                }
                yield return null;
                Assert.That(mapping.text, Is.Empty);
                AssertPlaceholder(mapping, visible: true);

                var behaviors = CollectionList(inspector, "behavior-list");
                var details = inspector.Q("behavior-details");
                var fields = new[]
                {
                    new[] { "behavior-animator-parameter" },
                    new[] { "behavior-target-set" },
                    new[] { "behavior-target-shape", "behavior-weight-set" },
                };
                for (var index = 0; index < fields.Length; index++)
                {
                    SelectListRow(behaviors, index);
                    yield return null;
                    foreach (var name in fields[index])
                    {
                        var field = details.Q<TextField>(name) ?? details.Q(name).Q<TextField>();
                        AssertPlaceholder(field, visible: true);
                        Assert.That(field.value, Is.Empty);
                        field.value = "Assigned";
                        yield return null;
                        AssertPlaceholder(field, visible: false);
                        field.value = "";
                        yield return null;
                        AssertPlaceholder(field, visible: true);
                    }
                }

                Assert.That(EditorJsonUtility.ToJson(component), Is.EqualTo(original));
            }
            finally
            {
                window.Close();
                Undo.ClearUndo(component);
                Object.DestroyImmediate(editor);
            }

            static void AssertPlaceholder(TextField field, bool visible)
            {
                field.panel.Pick(Vector2.zero);
                var placeholder = field.Q<Label>(className: "nft-name-placeholder");
                Assert.That(placeholder.text, Is.EqualTo("- None -"));
                Assert.That(placeholder.resolvedStyle.display, Is.EqualTo(visible ? DisplayStyle.Flex : DisplayStyle.None));
                Assert.That(placeholder.resolvedStyle.opacity, Is.LessThan(1f));
                if (visible) Assert.That(placeholder.layout.width, Is.GreaterThan(0f));
            }
        }

        [UnityTest]
        public IEnumerator CompletedMappingNameEditUpdatesLiveFilterThroughUndo(
            [ValueSource(nameof(MappingNameCommitMethods))] bool pressEnter)
        {
            var component = CreateAvatar(out _).AddComponent<ModularAvatarNativeFT>();
            component.BlendshapeSets.Add(SetWithJaw("Set", "MatchJaw"));
            var editor = (NativeFacialTrackingEditor)Editor.CreateEditor(component);
            var window = EditorWindow.GetWindow<MappingInspectorTestWindow>();
            try
            {
                var inspector = editor.CreateInspectorGUI();
                inspector.style.width = 480;
                MountInspector(window, editor, inspector);
                var search = inspector.Q<ToolbarSearchField>("mapping-search");
                search.value = "match";
                inspector.Q<Toggle>("mapping-configured-only").value = true;
                var tree = inspector.Q<TreeView>("mapping-tree");
                yield return null;

                inspector.panel.Pick(Vector2.zero);
                var field = tree.GetRootElementForIndex(1).Q<TextField>("mapping-blendshape-name");
                var input = TypeMappingNameDraft(field, "DifferentJaw");
                yield return null;
                Assert.That(component.BlendshapeSets.Single()!.Mappings.Single()!.BlendshapeName, Is.EqualTo("MatchJaw"));
                Assert.That(VisibleMappingNames(tree), Is.EqualTo(new[] { "MatchJaw" }),
                    "Typing a nonmatching draft must not recycle its editor before the edit completes.");

                if (pressEnter)
                    SendMappingKey(input, '\n', KeyCode.Return);
                else
                    search.Q<TextField>().Focus();
                Assert.That(component.BlendshapeSets.Single()!.Mappings.Single()!.BlendshapeName, Is.EqualTo("DifferentJaw"));
                if (!pressEnter)
                {
                    // Focus loss schedules the refilter on the editor panel, not the test runner's frame loop.
                    var deadline = EditorApplication.timeSinceStartup + 1;
                    while (tree.itemsSource.Count != 0 && EditorApplication.timeSinceStartup < deadline)
                    {
                        window.Repaint();
                        yield return null;
                    }
                }
                Assert.That(VisibleMappingNames(inspector.Q<TreeView>("mapping-tree")), Is.Empty);

                Undo.FlushUndoRecordObjects();
                Undo.IncrementCurrentGroup();
                if (!pressEnter) inspector.RemoveFromHierarchy();
                Undo.PerformUndo();
                if (!pressEnter) window.rootVisualElement.Add(inspector);
                yield return null;
                Assert.That(VisibleMappingNames(inspector.Q<TreeView>("mapping-tree")), Is.EqualTo(new[] { "MatchJaw" }));

                Undo.PerformRedo();
                yield return null;
                Assert.That(VisibleMappingNames(inspector.Q<TreeView>("mapping-tree")), Is.Empty);
            }
            finally
            {
                window.Close();
                Undo.ClearUndo(component);
                Object.DestroyImmediate(editor);
            }
        }

        private static readonly bool[] MappingNameCommitMethods = { true, false };

        [UnityTest]
        public IEnumerator SwitchingSetsCommitsTheOutgoingMappingNameDraft()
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
                inspector.Q<ToolbarSearchField>("mapping-search").value = "FirstJaw";
                yield return null;

                inspector.panel.Pick(Vector2.zero);
                var tree = inspector.Q<TreeView>("mapping-tree");
                TypeMappingNameDraft(tree.GetRootElementForIndex(1).Q<TextField>("mapping-blendshape-name"), "EditedJaw");
                var list = CollectionList(inspector, "set-list");
                SelectListRow(list, 1);
                yield return null;
                Assert.That(component.BlendshapeSets.Select(set => set!.Mappings.Single()!.BlendshapeName),
                    Is.EqualTo(new[] { "EditedJaw", "SecondJaw" }));

                SelectListRow(list, 0);
                yield return null;
                Assert.That(inspector.Q<ToolbarSearchField>("mapping-search").value, Is.EqualTo("FirstJaw"));
                Assert.That(VisibleMappingNames(inspector.Q<TreeView>("mapping-tree")), Is.Empty);
            }
            finally
            {
                window.Close();
                Undo.ClearUndo(component);
                Object.DestroyImmediate(editor);
            }
        }

        [UnityTest]
        public IEnumerator PrefabMappingNameFocusHandoffFinishesBeforeRefreshingRows()
        {
            const string folder = "Assets/ZZZ_Temp";
            if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder("Assets", "ZZZ_Temp");
            var path = AssetDatabase.GenerateUniqueAssetPath($"{folder}/NativeFTMappingFocus.prefab");
            var source = CreateAvatar(out _);
            var sourceComponent = source.AddComponent<ModularAvatarNativeFT>();
            sourceComponent.BlendshapeSets.Add(new BlendshapeSet { Name = "Visemes" });
            var mappings = sourceComponent.BlendshapeSets[0]!.Mappings;
            mappings.Add(new BlendshapeMapping { InputName = "Viseme_aa", BlendshapeName = "FirstShape", Multiplier = 1 });
            mappings.Add(new BlendshapeMapping { InputName = "Viseme_ih", BlendshapeName = "SecondShape", Multiplier = 1 });
            var prefab = PrefabUtility.SaveAsPrefabAsset(source, path);
            var instance = TrackObject((GameObject)PrefabUtility.InstantiatePrefab(prefab))
                .GetComponent<ModularAvatarNativeFT>();
            var editor = (NativeFacialTrackingEditor)Editor.CreateEditor(instance);
            var window = EditorWindow.GetWindow<MappingInspectorTestWindow>();
            try
            {
                var inspector = new InspectorElement(editor);
                inspector.style.width = 480;
                MountInspector(window, editor, inspector);
                inspector.Q<Toggle>("mapping-configured-only").value = true;
                var tree = inspector.Q<TreeView>("mapping-tree");
                yield return null;

                inspector.panel.Pick(Vector2.zero);
                var fields = tree.Query<TextField>("mapping-blendshape-name").ToList();
                var first = fields.Single(field => field.value == "FirstShape");
                var second = fields.Single(field => field.value == "SecondShape").Q<TextElement>();
                var firstInput = TypeMappingNameDraft(first, "EditedShape");
                string[]? namesAtBlur = null;
                firstInput.RegisterCallback<BlurEvent>(_ => namesAtBlur = VisibleMappingNames(tree));
                second.Focus();

                Assert.That(namesAtBlur, Is.EquivalentTo(new[] { "FirstShape", "SecondShape" }),
                    "The outgoing input must finish blurring before the tree is rebound.");
                var editedMappings = instance.BlendshapeSets[0]!.Mappings;
                Assert.That(editedMappings[0]!.BlendshapeName, Is.EqualTo("EditedShape"));
                Assert.That(editedMappings[1]!.BlendshapeName, Is.EqualTo("SecondShape"));
                Assert.That(prefab.GetComponent<ModularAvatarNativeFT>().BlendshapeSets[0]!.Mappings[0]!.BlendshapeName,
                    Is.EqualTo("FirstShape"));

                var deadline = EditorApplication.timeSinceStartup + 1;
                while (!VisibleMappingNames(tree).Contains("EditedShape") && EditorApplication.timeSinceStartup < deadline)
                {
                    window.Repaint();
                    yield return null;
                }
                Assert.That(VisibleMappingNames(tree), Is.EquivalentTo(new[] { "EditedShape", "SecondShape" }));
                var currentSecond = tree.Query<TextField>("mapping-blendshape-name").ToList()
                    .Single(field => field.value == "SecondShape");
                currentSecond.SelectAll();
                SendMappingKey(currentSecond.Q<TextElement>(), 'X');
                Assert.That(currentSecond.text, Is.EqualTo("X"), "Typing must reach the newly focused row.");
                inspector.Q<Toggle>("mapping-configured-only").Focus();
                Assert.That(instance.BlendshapeSets[0]!.Mappings[1]!.BlendshapeName, Is.EqualTo("X"));
            }
            finally
            {
                window.Close();
                Undo.ClearUndo(instance);
                Undo.ClearUndo(PrefabUtility.GetPrefabInstanceHandle(instance.gameObject));
                Object.DestroyImmediate(editor);
                AssetDatabase.DeleteAsset(path);
            }
        }

        [UnityTest]
        public IEnumerator UnalignedMappingRowsDoNotOfferPrefabActions(
            [ValueSource(nameof(UnalignedMappingCases))] string mismatch)
        {
            const string selectedKey = "Viseme_aa";
            const string folder = "Assets/ZZZ_Temp";
            if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder("Assets", "ZZZ_Temp");
            var path = AssetDatabase.GenerateUniqueAssetPath($"{folder}/NativeFaceTrackingUnaligned.prefab");
            var source = CreateAvatar(out _);
            var sourceSets = source.AddComponent<ModularAvatarNativeFT>().BlendshapeSets;
            var differentSlot = mismatch == "different slot";
            const string otherKey = "EyeClosedRight";
            var set = SetWithJaw("Selected", "BaseJaw");
            sourceSets.Add(set);
            if (mismatch != "missing slot")
                set.Mappings.Add(new BlendshapeMapping { InputName = selectedKey, BlendshapeName = "BaseViseme" });
            if (differentSlot)
                set.Mappings.Add(new BlendshapeMapping { InputName = otherKey, BlendshapeName = "BaseEye" });
            if (mismatch == "different set index")
                sourceSets.Add(SetWithJaw("Other Set", "OtherJaw"));
            var prefab = PrefabUtility.SaveAsPrefabAsset(source, path);
            var instance = TrackObject((GameObject)PrefabUtility.InstantiatePrefab(prefab)).GetComponent<ModularAvatarNativeFT>();
            var editor = (NativeFacialTrackingEditor)Editor.CreateEditor(instance);
            var window = EditorWindow.GetWindow<MappingInspectorTestWindow>();
            window.position = new Rect(0, 0, 640, 800);
            try
            {
                var setIndex = mismatch == "different set index" ? 1 : 0;
                var ordinal = differentSlot ? 2 : 1;
                using (var serialized = new SerializedObject(instance))
                {
                    var sets = serialized.FindProperty(nameof(ModularAvatarNativeFT.m_blendshapeSets));
                    if (setIndex != 0) Assert.That(sets.MoveArrayElement(0, setIndex), Is.True);
                    var mappings = sets.GetArrayElementAtIndex(setIndex).FindPropertyRelative(nameof(BlendshapeSet.m_mappings));
                    if (mismatch == "missing slot") mappings.arraySize++;
                    // Swap the inline keys without a structural array edit: the selected key is
                    // now at the existing source slot for otherKey, with a real scalar override.
                    if (differentSlot)
                        mappings.GetArrayElementAtIndex(1).FindPropertyRelative(nameof(BlendshapeMapping.m_inputName))
                            .stringValue = otherKey;
                    var slot = mappings.GetArrayElementAtIndex(ordinal);
                    slot.FindPropertyRelative(nameof(BlendshapeMapping.m_inputName)).stringValue = selectedKey;
                    slot.FindPropertyRelative(nameof(BlendshapeMapping.m_blendshapeName)).stringValue = "InstanceViseme";
                    Assert.That(serialized.ApplyModifiedProperties(), Is.True);
                }

                var sourceMappings = prefab.GetComponent<ModularAvatarNativeFT>().BlendshapeSets[0]!.Mappings;
                if (mismatch == "missing slot")
                {
                    // Unity need not mark individual fields of an appended slot as overrides.
                    Assert.That(sourceMappings.Count, Is.EqualTo(ordinal));
                    Assert.That(instance.BlendshapeSets[setIndex]!.Mappings.Count, Is.EqualTo(ordinal + 1));
                }
                else
                {
                    if (differentSlot)
                    {
                        Assert.That(sourceMappings[1]!.InputName, Is.EqualTo(selectedKey));
                        Assert.That(sourceMappings[ordinal]!.InputName, Is.EqualTo(otherKey));
                    }

                    using var serialized = new SerializedObject(instance);
                    var name = serialized.FindProperty(nameof(ModularAvatarNativeFT.m_blendshapeSets))
                        .GetArrayElementAtIndex(setIndex).FindPropertyRelative(nameof(BlendshapeSet.m_mappings))
                        .GetArrayElementAtIndex(ordinal).FindPropertyRelative(nameof(BlendshapeMapping.m_blendshapeName));
                    Assert.That(name.prefabOverride, Is.True);
                }

                var inspector = editor.CreateInspectorGUI();
                inspector.style.width = 480;
                MountInspector(window, editor, inspector);
                if (setIndex != 0) SelectListRow(CollectionList(inspector, "set-list"), setIndex);
                inspector.Q<ToolbarSearchField>("mapping-search").value = selectedKey;
                yield return null;
                inspector.panel.Pick(Vector2.zero);
                var tree = inspector.Q<TreeView>("mapping-tree");
                Assert.That(VisibleMappingNames(tree), Is.EqualTo(new[] { "InstanceViseme" }));
                var key = tree.GetRootElementForIndex(1).Q<Label>(className: "nft-mapping-key");
                var menu = new DropdownMenu();
                using (var evt = ContextualMenuPopulateEvent.GetPooled(null, menu, key, null))
                {
                    key.SendEvent(evt);
                    menu.PrepareForDisplay(evt);
                }
                Assert.That(menu.MenuItems().OfType<DropdownMenuAction>().Select(action => action.name), Is.Empty,
                    "A row that doesn't identify the same slot in the immediate source must not offer Apply or Revert.");
            }
            finally
            {
                window.Close();
                Undo.ClearUndo(instance);
                Undo.ClearUndo(PrefabUtility.GetPrefabInstanceHandle(instance.gameObject));
                Object.DestroyImmediate(editor);
                Assert.That(AssetDatabase.DeleteAsset(path), Is.True);
            }
        }

        private static readonly string[] UnalignedMappingCases = { "missing slot", "different slot", "different set index" };

        [UnityTest]
        public IEnumerator AlignedVariantMappingAppliesOnlyToItsImmediateSource()
        {
            const string folder = "Assets/ZZZ_Temp";
            if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder("Assets", "ZZZ_Temp");
            var basePath = AssetDatabase.GenerateUniqueAssetPath($"{folder}/NativeFaceTrackingBase.prefab");
            var variantPath = AssetDatabase.GenerateUniqueAssetPath($"{folder}/NativeFaceTrackingVariant.prefab");
            var source = CreateAvatar(out _);
            source.AddComponent<ModularAvatarNativeFT>().BlendshapeSets.Add(SetWithJaw("Set", "BaseJaw"));
            var baseAsset = PrefabUtility.SaveAsPrefabAsset(source, basePath).GetComponent<ModularAvatarNativeFT>();
            var variantSeed = TrackObject((GameObject)PrefabUtility.InstantiatePrefab(baseAsset.gameObject));
            var variantAsset = PrefabUtility.SaveAsPrefabAsset(variantSeed, variantPath).GetComponent<ModularAvatarNativeFT>();
            var instance = TrackObject((GameObject)PrefabUtility.InstantiatePrefab(variantAsset.gameObject))
                .GetComponent<ModularAvatarNativeFT>();
            var editor = (NativeFacialTrackingEditor)Editor.CreateEditor(instance);
            var window = EditorWindow.GetWindow<MappingInspectorTestWindow>();
            var previewStarted = false;
            try
            {
                var inspector = editor.CreateInspectorGUI();
                inspector.style.width = 480;
                MountInspector(window, editor, inspector);
                inspector.Q<ToolbarSearchField>("mapping-search").value = "JawOpen";
                yield return null;
                var tree = inspector.Q<TreeView>("mapping-tree");
                var apply = ApplyPrefabMenuItem(variantPath);

                VisualElement JawRow()
                {
                    inspector.panel.Pick(Vector2.zero);
                    return tree.GetRootElementForIndex(1);
                }

                DropdownMenuAction[] MenuActions()
                {
                    var key = JawRow().Q<Label>(className: "nft-mapping-key");
                    var menu = new DropdownMenu();
                    using var evt = ContextualMenuPopulateEvent.GetPooled(null, menu, key, null);
                    key.SendEvent(evt);
                    menu.PrepareForDisplay(evt);
                    var items = menu.MenuItems().OfType<DropdownMenuAction>().ToArray();
                    Assert.That(items.Select(action => action.name),
                        Is.EquivalentTo(new[] { apply, RevertMappingOverrideMenuItem }));
                    return items;
                }

                JawRow().Q<TextField>("mapping-blendshape-name").value = "FirstOverride";
                var staleActions = MenuActions();
                Assert.That(staleActions.Select(action => action.status), Is.All.EqualTo(DropdownMenuAction.Status.Normal));

                AnimationMode.StartAnimationMode();
                previewStarted = true;
                Assert.That(MenuActions().Select(action => action.status), Is.All.EqualTo(DropdownMenuAction.Status.Disabled));
                foreach (var action in staleActions) action.Execute();
                Assert.That(instance.BlendshapeSets.Single()!.Mappings.Single()!.BlendshapeName, Is.EqualTo("FirstOverride"));
                Assert.That(variantAsset.BlendshapeSets.Single()!.Mappings.Single()!.BlendshapeName, Is.EqualTo("BaseJaw"));
                AnimationMode.StopAnimationMode();
                previewStarted = false;

                JawRow().Q<TextField>("mapping-blendshape-name").value = "SecondOverride";
                foreach (var action in staleActions) action.Execute();
                Assert.That(instance.BlendshapeSets.Single()!.Mappings.Single()!.BlendshapeName, Is.EqualTo("SecondOverride"));
                Assert.That(variantAsset.BlendshapeSets.Single()!.Mappings.Single()!.BlendshapeName, Is.EqualTo("BaseJaw"));
                yield return null;

                MenuActions().Single(action => action.name == apply).Execute();
                Assert.That(variantAsset.BlendshapeSets.Single()!.Mappings.Single()!.BlendshapeName, Is.EqualTo("SecondOverride"));
                Assert.That(baseAsset.BlendshapeSets.Single()!.Mappings.Single()!.BlendshapeName, Is.EqualTo("BaseJaw"));
            }
            finally
            {
                if (previewStarted) AnimationMode.StopAnimationMode();
                window.Close();
                Undo.ClearUndo(instance);
                Undo.ClearUndo(PrefabUtility.GetPrefabInstanceHandle(instance.gameObject));
                Undo.ClearUndo(variantAsset);
                Undo.ClearUndo(baseAsset);
                Object.DestroyImmediate(editor);
                Assert.That(AssetDatabase.DeleteAsset(variantPath), Is.True);
                Assert.That(AssetDatabase.DeleteAsset(basePath), Is.True);
            }
        }

        private static TextElement TypeMappingNameDraft(TextField field, string draft)
        {
            var input = field.Q<TextElement>();
            input.Focus();
            field.SelectAll();
            foreach (var character in draft) SendMappingKey(input, character);
            return input;
        }

        private static void SendMappingKey(TextElement input, char character, KeyCode key = KeyCode.None)
        {
            using var evt = KeyDownEvent.GetPooled(character, key, EventModifiers.None);
            evt.target = input;
            input.SendEvent(evt);
        }

        private static string[] VisibleMappingNames(TreeView tree) => Enumerable.Range(0, tree.itemsSource.Count)
            .Select(i => tree.GetItemDataForIndex<MappingTreeNode>(i))
            .Where(row => !row.IsHeading)
            .Select(row => row.Blendshape)
            .ToArray();
    }
}
#endif
