#nullable enable

#if MA_VRCSDK3_AVATARS_3_10_6_OR_NEWER
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UIElements;
using static nadena.dev.modular_avatar.core.ModularAvatarNativeFT;

namespace nadena.dev.modular_avatar.core.editor
{
    internal sealed partial class NativeFacialTrackingEditor
    {
        private const int TreeRowHeight = 22;
        private const string HiddenClass = "nft-hidden";

        // This event was added in a Unity 2022.3 patch; earlier patches only have prefabInstanceUpdated.
        private static readonly System.Reflection.EventInfo? PrefabInstanceReverted =
            typeof(PrefabUtility).GetEvent("prefabInstanceReverted");

        private sealed class SetViewState
        {
            internal string Search = "";
            internal bool ConfiguredOnly;
            internal string? Feedback;
            internal string Filter = "";
        }

        private readonly Dictionary<long, SetViewState> _setStates = new();
        private readonly HashSet<long> _inheritedSetIds = new();
        private ListView _setList = null!;
        private VisualElement _setListContainer = null!;
        private VisualElement _setDetails = null!;
        private (TreeView Tree, VisualElement Header, Label Empty, ScrollView Scroll)? _mappingView;
        private MappingRow? _focusedMappingRow;
        private readonly HashSet<int> _collapsedMappingGroups = new();
        private int _mappingGeneration;
        private int _selectedSet = -1;
        private long _selectedSetId = ManagedReferenceUtility.RefIdUnknown;
        private bool _selectedSetIsAdded;
        private SetViewState? _activeSetState;

        private void BindSetList(VisualElement root)
        {
            _setDetails = root.Q("set-details");
            _setListContainer = root.Q("set-list-container");
            _setListContainer.AddManipulator(new ContextualMenuManipulator(evt => PopulateSetListOverrideMenu(evt.menu)));
            _setList = CreateCollectionList(
                root,
                "set-list",
                nameof(ModularAvatarNativeFT.m_blendshapeSets),
                "blendshape_sets",
                SetLabel,
                InitializeSet,
                () => RefreshSetList(false),
                OnSetSelectionChanged,
                "set_empty",
                (label, set) => label.EnableInClassList("nft-set-title-overridden",
                    _inheritedSetIds.Contains(SetId(set)) && SetContentsHaveOverrides(set)),
                authoredSelection: OnSetSelectionChanged);
            // The native list can change selection or structure before the text input blurs.
            _setList.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (evt.button == 0) CommitFocusedMappingDraft();
            }, TrickleDown.TrickleDown);

            var container = _setListContainer;
            var refreshPrefab = container.schedule.Execute(() =>
            {
                if (target == null || _setListContainer != container) return;
                serializedObject.Update();
                RefreshListController(_setList);
                RefreshSetList(true);
            });
            refreshPrefab.Pause();
            Action<GameObject> onPrefabChanged = OnPrefabChanged;
            container.RegisterCallback<AttachToPanelEvent>(_ =>
            {
                PrefabUtility.prefabInstanceUpdated += OnPrefabChanged;
                PrefabInstanceReverted?.AddEventHandler(null, onPrefabChanged);
            });
            container.RegisterCallback<DetachFromPanelEvent>(_ =>
            {
                PrefabUtility.prefabInstanceUpdated -= OnPrefabChanged;
                PrefabInstanceReverted?.RemoveEventHandler(null, onPrefabChanged);
                refreshPrefab.Pause();
            });

            void OnPrefabChanged(GameObject instanceRoot)
            {
                if (target is ModularAvatarNativeFT component && component != null
                    && component.transform.IsChildOf(instanceRoot.transform))
                    refreshPrefab.ExecuteLater(0);
            }
        }

        private static string SetLabel(SerializedProperty set, int index)
        {
            var nameProperty = set.FindPropertyRelative(nameof(BlendshapeSet.m_name));
            if (nameProperty == null) return Text("missing_entry");
            var name = nameProperty.stringValue;
            return string.IsNullOrEmpty(name) ? $"unnamed{index + 1}" : name;
        }

        private void OnSetSelectionChanged(int index)
        {
            var sets = serializedObject.FindProperty(nameof(ModularAvatarNativeFT.m_blendshapeSets));
            if (index < 0 || index >= sets.arraySize) return;
            if (_selectedSet != index) CommitFocusedMappingDraft();
            _selectedSet = index;
            _selectedSetId = SetId(sets.GetArrayElementAtIndex(index));
        }

        private void CommitFocusedMappingDraft()
        {
            if (_focusedMappingRow is { } row && _mappingView?.Tree.Contains(row) == true)
                row.CommitDraft();
        }

        private void ScheduleMappingRefresh()
        {
            // Finish dispatching the pointer-down and its compatibility mouse event before refiltering.
            var generation = _mappingGeneration;
            _mappingView?.Tree.schedule.Execute(() =>
            {
                if (generation == _mappingGeneration && target != null) RefreshMappingTree(expandRoots: false);
            });
        }

        private static long SetId(SerializedProperty? set) =>
            set?.managedReferenceId ?? ManagedReferenceUtility.RefIdUnknown;

        private static int FindSetIndex(SerializedProperty sets, long id)
        {
            if (id < 0) return -1; // Empty rows have no identity; keep their selected ordinal instead.
            for (var index = 0; index < sets.arraySize; index++)
                if (SetId(sets.GetArrayElementAtIndex(index)) == id) return index;
            return -1;
        }

        private static bool SetContentsHaveOverrides(SerializedProperty set)
        {
            // The set entry itself can be overridden just by moving it. Only inspect its contents.
            using var current = set.Copy();
            using var end = set.GetEndProperty(includeInvisible: true);
            while (current.Next(true) && !SerializedProperty.EqualContents(current, end))
                if (current.prefabOverride) return true;
            return false;
        }

        private SetViewState StateFor(SerializedProperty set)
        {
            var id = SetId(set);
            if (!_setStates.TryGetValue(id, out var state))
            {
                state = new SetViewState();
                _setStates.Add(id, state);
            }
            return state;
        }

        private void RefreshSetList(bool fromUndo)
        {
            var sets = serializedObject.FindProperty(nameof(ModularAvatarNativeFT.m_blendshapeSets));
            var source = PrefabUtility.GetCorrespondingObjectFromSource(target);
            using var sourceObject = source == null ? null : new SerializedObject(source);
            var sourceSets = sourceObject?.FindProperty(sets.propertyPath);
            _inheritedSetIds.Clear();
            if (sourceSets != null)
                for (var i = 0; i < sourceSets.arraySize; i++)
                    _inheritedSetIds.Add(SetId(sourceSets.GetArrayElementAtIndex(i)));
            _setList.RefreshItems();
            _setListContainer.EnableInClassList("nft-set-list-prefab-override",
                sourceSets != null && SetListDiffers(sets, sourceSets));
            var wasAdded = _selectedSetIsAdded;
            var previousSetIndex = _selectedSet;
            var previousSetId = _selectedSetId;
            // A refresh can clamp ListView.selectedIndex before we get here. Only explicit
            // selection and list edits may replace the saved identity before restoration.
            var restored = FindSetIndex(sets, previousSetId);
            _selectedSet = ClampListSelection(_setList, sets.arraySize,
                restored >= 0 ? restored : previousSetIndex);
            var set = _selectedSet >= 0 ? sets.GetArrayElementAtIndex(_selectedSet) : null;
            _selectedSetId = SetId(set);

            ((SerializedListController)_setList.viewController).PreferredSelection = _selectedSet;

            _selectedSetIsAdded = set != null && sourceSets != null && !_inheritedSetIds.Contains(_selectedSetId);
            // Older inline assets can deserialize to null managed references with no child fields.
            _activeSetState = set != null && set.FindPropertyRelative(nameof(BlendshapeSet.m_name)) != null
                ? StateFor(set)
                : null;

            if (fromUndo && previousSetIndex == _selectedSet && previousSetId == _selectedSetId
                && wasAdded == _selectedSetIsAdded && _mappingView.HasValue && FindMappings(_selectedSet) != null)
                RefreshMappingTree(expandRoots: false);
            else
                RenderSetDetails(sets);
        }

        private static bool SetListDiffers(SerializedProperty sets, SerializedProperty sourceSets)
        {
            if (sets.arraySize != sourceSets.arraySize) return true;
            for (var i = 0; i < sets.arraySize; i++)
                if (SetId(sets.GetArrayElementAtIndex(i)) != SetId(sourceSets.GetArrayElementAtIndex(i))) return true;
            return false;
        }

        private void PopulateSetListOverrideMenu(DropdownMenu menu)
        {
            serializedObject.UpdateIfRequiredOrScript();
            var sets = serializedObject.FindProperty(nameof(ModularAvatarNativeFT.m_blendshapeSets));
            var source = PrefabUtility.GetCorrespondingObjectFromSource(target);
            if (source == null || !HasSetListOverride(sets, source)) return;

            var path = GetSetListApplyPath(source);
            if (path != null)
            {
                var label = string.Format(Text("mapping_prefab_apply"), Path.GetFileNameWithoutExtension(path));
                menu.AppendAction(label, _ => ChangeSetListOverride(path), _ => AnimationMode.InAnimationMode()
                    ? DropdownMenuAction.Status.Disabled : DropdownMenuAction.Status.Normal);
            }
            menu.AppendAction(Text("mapping_prefab_revert"), _ => ChangeSetListOverride(null));
        }

        private string? GetSetListApplyPath(UnityEngine.Object source)
        {
            // Clearing the instance's list override is only safe against its immediate source.
            if (EditorUtility.IsPersistent(target) || PrefabUtility.IsPartOfImmutablePrefab(source)) return null;
            var path = AssetDatabase.GetAssetPath(source);
            return !string.IsNullOrEmpty(path) && AssetDatabase.IsOpenForEdit(path) ? path : null;
        }

        private static bool HasSetListOverride(SerializedProperty sets, UnityEngine.Object source)
        {
            using var sourceObject = new SerializedObject(source);
            return SetListDiffers(sets, sourceObject.FindProperty(sets.propertyPath));
        }

        private void ChangeSetListOverride(string? applyPath)
        {
            if (target == null || (applyPath != null && AnimationMode.InAnimationMode())) return;
            serializedObject.Update();
            var sets = serializedObject.FindProperty(nameof(ModularAvatarNativeFT.m_blendshapeSets));
            var source = PrefabUtility.GetCorrespondingObjectFromSource(target);
            if (source == null || (applyPath != null && applyPath != GetSetListApplyPath(source))) return;
            using var sourceObject = new SerializedObject(source);
            var sourceSets = sourceObject.FindProperty(sets.propertyPath);
            if (!SetListDiffers(sets, sourceSets)) return;

            if (applyPath == null)
                PrefabUtility.RevertPropertyOverride(sets, InteractionMode.UserAction);
            else
            {
                if (!CopySetListStructure(sets, sourceSets, out var addedSetPaths)) return;
                Undo.IncrementCurrentGroup();
                Undo.SetCurrentGroupName(Text("blendshape_sets"));
                var group = Undo.GetCurrentGroup();
                try
                {
                    if (sourceObject.ApplyModifiedProperties())
                    {
                        AssetDatabase.SaveAssetIfDirty(source);
                        ClearAppliedSetOverrides(sets.propertyPath, source, addedSetPaths);
                    }
                }
                finally
                {
                    Undo.CollapseUndoOperations(group);
                }
            }

            serializedObject.Update();
            RefreshListController(_setList);
            RefreshSetList(false);
        }

        private void ClearAppliedSetOverrides(string path, UnityEngine.Object source, List<string>? addedSetPaths)
        {
            var root = PrefabUtility.GetOutermostPrefabInstanceRoot(((ModularAvatarNativeFT)target).gameObject);
            var modifications = PrefabUtility.GetPropertyModifications(root);
            if (modifications == null) return;

            // Unlike clearing prefabOverride on a managed-reference slot, removing only its
            // serialized link leaves the inherited record's field overrides intact.
            var originalSource = PrefabUtility.GetCorrespondingObjectFromOriginalSource(target);
            var sizePath = path + ".Array.size";
            var slotPrefix = path + ".Array.data[";
            var retained = Array.FindAll(modifications, modification =>
            {
                if (modification.target != source && modification.target != originalSource) return true;
                var propertyPath = modification.propertyPath;
                if (propertyPath == sizePath ||
                    (propertyPath.StartsWith(slotPrefix, StringComparison.Ordinal)
                     && propertyPath.IndexOf(']', slotPrefix.Length) == propertyPath.Length - 1))
                    return false;
                if (addedSetPaths != null)
                    foreach (var recordPath in addedSetPaths)
                        if (propertyPath.StartsWith(recordPath, StringComparison.Ordinal)
                            && (propertyPath.Length == recordPath.Length || propertyPath[recordPath.Length] == '.'))
                            return false;
                return true;
            });
            if (retained.Length == modifications.Length) return;
            Undo.RegisterCompleteObjectUndo(PrefabUtility.GetPrefabInstanceHandle(root), Text("blendshape_sets"));
            PrefabUtility.SetPropertyModifications(root, retained);
        }

        private static bool CopySetListStructure(SerializedProperty instanceSets, SerializedProperty sourceSets,
            out List<string>? addedSetPaths)
        {
            addedSetPaths = null;
            var source = sourceSets.serializedObject.targetObject;
            var sourceValues = new Dictionary<long, object?>(sourceSets.arraySize);
            for (var i = 0; i < sourceSets.arraySize; i++)
            {
                var sourceSet = sourceSets.GetArrayElementAtIndex(i);
                sourceValues[SetId(sourceSet)] = sourceSet.managedReferenceValue;
            }

            // Keep the source's object (and field values) for every inherited ID, even if it moves.
            // Only synthesize a copy when the instance brings a set that the destination doesn't have.
            sourceSets.arraySize = instanceSets.arraySize;
            for (var i = 0; i < instanceSets.arraySize; i++)
            {
                var instanceSet = instanceSets.GetArrayElementAtIndex(i);
                var id = SetId(instanceSet);
                if (!sourceValues.TryGetValue(id, out var value))
                {
                    if (instanceSet.managedReferenceValue is BlendshapeSet added)
                    {
                        value = JsonUtility.FromJson<BlendshapeSet>(JsonUtility.ToJson(added));
                        if (!ManagedReferenceUtility.SetManagedReferenceIdForObject(source, value, id))
                        {
                            Debug.LogWarning($"Could not preserve blendshape set reference ID {id} when applying the list.", source);
                            return false;
                        }
                        (addedSetPaths ??= new List<string>()).Add($"managedReferences[{id}]");
                    }
                    sourceValues.Add(id, value);
                }

                var destination = sourceSets.GetArrayElementAtIndex(i);
                if (SetId(destination) != id)
                    destination.managedReferenceValue = value;
            }
            return true;
        }

        private void RenderSetDetails(SerializedProperty sets)
        {
            ++_mappingGeneration;
            _mappingView = null;
            _setDetails.Unbind();
            _setDetails.Clear();
            var hasSelection = _selectedSet >= 0 && _selectedSet < sets.arraySize;
            var set = hasSelection ? sets.GetArrayElementAtIndex(_selectedSet) : null;
            // Older inline assets can deserialize to null managed references with no child fields.
            var name = set?.FindPropertyRelative(nameof(BlendshapeSet.m_name));
            _setDetails.EnableInClassList(HiddenClass, name == null);
            if (set == null || name == null)
            {
                _activeSetState = null;
                return;
            }

            var state = _activeSetState ??= StateFor(set);
            var weight = set.FindPropertyRelative(nameof(BlendshapeSet.m_defaultWeight));
            if (_selectedSetIsAdded)
            {
                AddSetFieldWithoutOverride(new TextField(Text("set_name")) { name = "set-name" }, set, name,
                    property => property.stringValue, (property, value) => property.stringValue = value, _setList.RefreshItems);
                AddSetFieldWithoutOverride(new Slider(Text("default_weight"), 0, 1)
                    { name = "set-default-weight", showInputField = true }, set, weight,
                    property => property.floatValue, (property, value) => property.floatValue = value);
            }
            else
            {
                // The top-level set list tracker already refreshes the row label and override marker.
                _setDetails.Add(Bound(name, Text("set_name")));
                _setDetails.Add(Bound(weight, Text("default_weight")));
            }

            BindMappingTree(state);

            var autoFill = new VisualElement { name = "set-auto-fill" };
            autoFill.AddToClassList("nft-section");
            var heading = new Label(Text("auto_fill_section"));
            heading.AddToClassList("nft-section-title");
            autoFill.Add(heading);
            var filter = new TextField(Text("set_filter")) { value = state.Filter };
            filter.RegisterValueChangedCallback(change => state.Filter = change.newValue);
            autoFill.Add(filter);
            var setPath = set.propertyPath;
            autoFill.Add(new Button(() => AutoFillSet(setPath, state, state.Filter)) { text = Text("auto_fill") });
            if (state.Feedback != null) autoFill.Add(Help(Text(state.Feedback), HelpBoxMessageType.Info));
            _setDetails.Add(autoFill);
        }

        private void AddSetFieldWithoutOverride<T>(BaseField<T> field, SerializedProperty set, SerializedProperty property,
            Func<SerializedProperty, T> read, Action<SerializedProperty, T> write, Action? changed = null)
        {
            var setPath = set.propertyPath;
            var setId = SetId(set);
            var propertyName = property.name;
            SerializedProperty? FindCurrentProperty() =>
                FindManagedRow(setPath, setId)?.FindPropertyRelative(propertyName);
            field.AddToClassList("unity-base-field__aligned");
            field.SetValueWithoutNotify(read(property));
            field.RegisterValueChangedCallback(evt =>
            {
                if (_collectionRoot == null || this == null || target == null) return;
                serializedObject.UpdateIfRequiredOrScript();
                if (FindCurrentProperty() is not { } current) return;
                write(current, evt.newValue);
                serializedObject.ApplyModifiedProperties();
                changed?.Invoke();
            });
            // Unity 2022.3 can dereference a vanished managed-reference property while untracking it.
            // Track the object instead, and only read the field if this is still the same set.
            field.TrackSerializedObjectValue(serializedObject, _ =>
            {
                if (_collectionRoot != null && this != null && target != null && FindCurrentProperty() is { } current)
                    field.SetValueWithoutNotify(read(current));
            });
            _setDetails.Add(field);
        }

        private void BindMappingTree(SetViewState state)
        {
            var table = new VisualElement();
            table.AddToClassList("nft-mapping-table");
            _setDetails.Add(table);

            var header = new VisualElement();
            header.AddToClassList("nft-mapping-header");
            var keyHeader = Column(new Label(Text("tracking_key")), "key");
            var nameHeader = Column(new Label(Text("blendshape")), "shape");
            header.Add(keyHeader);
            header.Add(nameHeader);
            header.Add(Column(new Label(Text("multiplier")), "multiplier"));
            table.Add(header);
            var empty = new Label(Text("mapping_empty"));
            empty.AddToClassList("nft-note");

            var tree = new TreeView
            {
                name = "mapping-tree", fixedItemHeight = TreeRowHeight, selectionType = SelectionType.None,
                reorderable = false, showBorder = true
            };
            var scrollView = tree.Q<ScrollView>();
            _mappingView = (tree, header, empty, scrollView);
            // The editor theme uses the footer variants for the standard list background.
            tree.AddToClassList(BaseListView.listViewWithFooterUssClassName);
            scrollView.AddToClassList(BaseListView.scrollViewWithFooterUssClassName);
            tree.makeItem = () =>
            {
                var row = new MappingRow(this);
                row.AlignHeader(header, keyHeader, nameHeader);
                return row;
            };
            tree.bindItem = (element, index) =>
            {
                if (tree != _mappingView?.Tree) return;
                ((MappingRow)element).Bind(new MappingTarget(_selectedSet, _selectedSetId, _mappingGeneration,
                    tree.GetItemDataForIndex<MappingTreeNode>(index)));
            };
            tree.unbindItem = (element, _) => ((MappingRow)element).UnbindRow();
            table.Add(tree);

            var search = new ToolbarSearchField { name = "mapping-search", tooltip = Text("mapping_search") };
            search.SetValueWithoutNotify(state.Search);
            var configuredOnly = new Toggle { name = "mapping-configured-only", text = Text("mapping_configured_only") };
            configuredOnly.SetValueWithoutNotify(state.ConfiguredOnly);
            var filters = new VisualElement();
            filters.AddToClassList("nft-mapping-filters");
            filters.Add(search);
            filters.Add(configuredOnly);
            // Put the filters in the ScrollView chrome, not its scrolling content container.
            // They share the native list background without scrolling with the rows.
            scrollView.hierarchy.Insert(0, filters);
            scrollView.hierarchy.Insert(1, empty);

            search.RegisterValueChangedCallback(change =>
            {
                if (tree != _mappingView?.Tree) return;
                CommitFocusedMappingDraft();
                state.Search = change.newValue;
                RefreshMappingTree(expandRoots: true);
            });
            configuredOnly.RegisterValueChangedCallback(change =>
            {
                if (tree != _mappingView?.Tree) return;
                CommitFocusedMappingDraft();
                state.ConfiguredOnly = change.newValue;
                RefreshMappingTree(expandRoots: true);
            });
            RefreshMappingTree(expandRoots: true);
        }

        private void RefreshMappingTree(bool expandRoots)
        {
            serializedObject.UpdateIfRequiredOrScript();
            ++_mappingGeneration;
            if (_mappingView is not { } view || _activeSetState is not { } state) return;
            var (tree, header, empty, scrollView) = view;
            var blendshapeSets = Configuration.BlendshapeSets;
            if (_selectedSet < 0 || _selectedSet >= blendshapeSets.Count) return;
            var mappings = _inheritedSetIds.Contains(_selectedSetId) ? FindMappings(_selectedSet) : null;

            var roots = BuildMappingRoots(blendshapeSets[_selectedSet], state.Search, state.ConfiguredOnly,
                showEmptySlot: mappings == null ? null : ordinal => ordinal < mappings.arraySize
                    && MappingKey(mappings.GetArrayElementAtIndex(ordinal)).prefabOverride);
            var scroll = expandRoots ? Vector2.zero : scrollView.scrollOffset;

            if (expandRoots) _collapsedMappingGroups.Clear();
            else
            {
                foreach (var id in tree.GetRootIds())
                {
                    if (tree.IsExpanded(id)) _collapsedMappingGroups.Remove(id);
                    else _collapsedMappingGroups.Add(id);
                }
            }

            tree.SetRootItems(roots);
            if (expandRoots) tree.ExpandRootItems();
            else
            {
                foreach (var root in roots)
                    if (!_collapsedMappingGroups.Contains(root.id) && !tree.IsExpanded(root.id))
                        tree.ExpandItem(root.id);
            }
            scrollView.contentViewport.style.height = TreeRowHeight * Mathf.Min(tree.GetTreeCount(), 12);
            header.EnableInClassList(HiddenClass, roots.Count == 0);
            empty.EnableInClassList(HiddenClass, roots.Count != 0);
            scrollView.scrollOffset = scroll;
            // A slot can keep its tree item ID while its serialized value or override flag changes.
            tree.RefreshItems();
        }

        private readonly struct MappingTarget
        {
            internal readonly int SetIndex;
            internal readonly long SetId;
            internal readonly int Generation;
            internal readonly MappingTreeNode Row;

            internal MappingTarget(int setIndex, long setId, int generation, MappingTreeNode row)
            {
                SetIndex = setIndex;
                SetId = setId;
                Generation = generation;
                Row = row;
            }
        }

        private bool IsCurrentMappingView(MappingTarget edit) =>
            this != null && target != null && _mappingView?.Tree.panel != null
            && edit.SetIndex == _selectedSet && edit.SetId == _selectedSetId && edit.Generation == _mappingGeneration;

        private bool IsCurrent(MappingTarget edit)
        {
            if (!IsCurrentMappingView(edit)) return false;

            serializedObject.UpdateIfRequiredOrScript();
            var sets = serializedObject.FindProperty(nameof(ModularAvatarNativeFT.m_blendshapeSets));
            return edit.SetIndex >= 0 && edit.SetIndex < sets.arraySize
                   && SetId(sets.GetArrayElementAtIndex(edit.SetIndex)) == edit.SetId;
        }

        private SerializedProperty? FindMappings(int index)
        {
            if (this == null || target == null) return null;
            var sets = serializedObject.FindProperty(nameof(ModularAvatarNativeFT.m_blendshapeSets));
            return index >= 0 && index < sets.arraySize
                ? sets.GetArrayElementAtIndex(index).FindPropertyRelative(nameof(BlendshapeSet.m_mappings))
                : null;
        }

        private void PopulateMappingOverrideMenu(DropdownMenu menu, MappingTarget edit)
        {
            if (!IsCurrent(edit)) return;
            var slot = FindMappingSlot(edit);
            if (slot == null || !HasMappingOverride(slot) || !new MappingSlotValue(slot).Matches(edit.Row)) return;

            var source = GetAlignedMappingSource(edit, slot);
            if (source == null) return;
            var path = GetMappingApplyPath(source);
            if (path != null)
            {
                var label = string.Format(Text("mapping_prefab_apply"), Path.GetFileNameWithoutExtension(path));
                menu.AppendAction(label, _ => ChangeMappingOverride(edit, source, path), PreviewStatus);
            }
            menu.AppendAction(Text("mapping_prefab_revert"), _ => ChangeMappingOverride(edit, source, null), PreviewStatus);

            static DropdownMenuAction.Status PreviewStatus(DropdownMenuAction _) => AnimationMode.InAnimationMode()
                ? DropdownMenuAction.Status.Disabled : DropdownMenuAction.Status.Normal;
        }

        private SerializedProperty? FindMappingSlot(MappingTarget edit)
        {
            var mappings = FindMappings(edit.SetIndex);
            return mappings != null && edit.Row.Ordinal >= 0 && FindMappingOrdinal(mappings, edit.Row) == edit.Row.Ordinal
                ? mappings.GetArrayElementAtIndex(edit.Row.Ordinal)
                : null;
        }

        private static bool HasMappingOverride(SerializedProperty slot) =>
            MappingKey(slot).prefabOverride
            || slot.FindPropertyRelative(nameof(BlendshapeMapping.m_blendshapeName)).prefabOverride
            || slot.FindPropertyRelative(nameof(BlendshapeMapping.m_multiplier)).prefabOverride;

        private static SerializedProperty MappingKey(SerializedProperty slot) =>
            slot.FindPropertyRelative(nameof(BlendshapeMapping.m_inputName));

        private static UnityEngine.Object? GetAlignedMappingSource(MappingTarget edit, SerializedProperty slot)
        {
            var instance = slot.serializedObject.targetObject;
            if (EditorUtility.IsPersistent(instance) || edit.SetId < 0) return null;
            var source = PrefabUtility.GetCorrespondingObjectFromSource(instance);
            if (source == null) return null;

            using var sourceObject = new SerializedObject(source);
            var sets = sourceObject.FindProperty(nameof(ModularAvatarNativeFT.m_blendshapeSets));
            if (edit.SetIndex >= sets.arraySize) return null;
            var set = sets.GetArrayElementAtIndex(edit.SetIndex);
            if (SetId(set) != edit.SetId) return null;

            var mappings = set.FindPropertyRelative(nameof(BlendshapeSet.m_mappings));
            if (mappings == null || edit.Row.Ordinal >= mappings.arraySize) return null;
            var inherited = mappings.GetArrayElementAtIndex(edit.Row.Ordinal);
            if (inherited.propertyPath != slot.propertyPath) return null;

            var key = MappingKey(slot);
            var sourceKey = MappingKey(inherited).stringValue;
            // A cleared key can be a tombstone for an inherited slot, including a duplicate.
            // An explicit override of a nonempty key at this exact path verifies that case.
            return sourceKey == key.stringValue
                   || (key.stringValue.Length == 0 && key.prefabOverride && sourceKey.Length != 0)
                ? source : null;
        }

        private string? GetMappingApplyPath(UnityEngine.Object source)
        {
            if (PrefabUtility.IsPartOfImmutablePrefab(source)) return null;
            var path = AssetDatabase.GetAssetPath(source);
            return !string.IsNullOrEmpty(path) && AssetDatabase.IsOpenForEdit(path)
                       && PrefabUtility.GetCorrespondingObjectFromSourceAtPath(target, path) == source
                ? path : null;
        }

        private void ChangeMappingOverride(MappingTarget edit, UnityEngine.Object expectedSource, string? applyPath)
        {
            if (AnimationMode.InAnimationMode() || !IsCurrent(edit)) return;
            var slot = FindMappingSlot(edit);
            if (slot == null || !HasMappingOverride(slot) || !new MappingSlotValue(slot).Matches(edit.Row)) return;
            var source = GetAlignedMappingSource(edit, slot);
            if (source == null || source != expectedSource
                || (applyPath != null && applyPath != GetMappingApplyPath(source))) return;

            Undo.IncrementCurrentGroup();
            var group = Undo.GetCurrentGroup();
            try
            {
                ChangeMappingOverrideFields(edit, applyPath);
            }
            finally
            {
                Undo.CollapseUndoOperations(group);
            }

            if (IsCurrent(edit))
            {
                _setList.RefreshItems();
                RefreshMappingTree(expandRoots: false);
            }
        }

        private void ChangeMappingOverrideFields(MappingTarget edit, string? applyPath)
        {
            ChangeField(nameof(BlendshapeMapping.m_blendshapeName));
            ChangeField(nameof(BlendshapeMapping.m_multiplier));
            // Changing the key can make the lookup for this row fail, so do it last.
            ChangeField(nameof(BlendshapeMapping.m_inputName));

            void ChangeField(string field)
            {
                var property = FindMappingSlot(edit)?.FindPropertyRelative(field);
                if (property?.prefabOverride != true) return;
                if (applyPath == null)
                    PrefabUtility.RevertPropertyOverride(property, InteractionMode.UserAction);
                else
                    PrefabUtility.ApplyPropertyOverride(property, applyPath, InteractionMode.UserAction);
                serializedObject.Update();
            }
        }

        private bool CommitMapping(MappingTarget edit, MappingEdit kind, string? text = null, float multiplier = 1,
            bool refresh = true)
        {
            if (!IsCurrentMappingView(edit)) return false;
            serializedObject.ApplyModifiedProperties();
            if (!IsCurrent(edit)) return false;
            serializedObject.Update();
            if (!IsCurrent(edit)
                || !EditMapping(FindMappings(edit.SetIndex), edit.Row, kind, text, multiplier)) return false;

            Undo.IncrementCurrentGroup();
            Undo.SetCurrentGroupName(Text(kind switch
            {
                MappingEdit.Name => "blendshape",
                MappingEdit.Multiplier => "multiplier",
                MappingEdit.Key => "tracking_key",
                _ => "mapping_remove"
            }));
            serializedObject.ApplyModifiedProperties();
            // Read override flags from the committed instance, not from the edited property cache.
            serializedObject.Update();
            if (!_selectedSetIsAdded && _inheritedSetIds.Count != 0) _setList.RefreshItems();
            if (refresh) RefreshMappingTree(expandRoots: false);
            return true;
        }

        private void OpenBlendshapeMenu(MappingTarget edit, Button anchor, string? current)
        {
            if (!IsCurrentMappingView(edit)) return;
            serializedObject.ApplyModifiedProperties();
            if (!IsCurrent(edit)) return;
            ShowBlendshapePicker(anchor, current, candidate => CommitMapping(edit, MappingEdit.Name, candidate));
        }

        private void ShowBlendshapePicker(VisualElement anchor, string? current, Action<string?> select)
        {
            UnityEditor.PopupWindow.Show(anchor.worldBound,
                new SearchablePicker(GetBlendshapeCandidates(), current, select, Text("blendshape_search"),
                    "blendshape_search_empty", "auto_fill_no_candidates", false, 300));
        }

        private void ShowInputPicker(VisualElement anchor, string? current, Action<string?> select)
        {
            UnityEditor.PopupWindow.Show(anchor.worldBound,
                new SearchablePicker(NativeFacialTrackingConfigurationConverter.BehaviorInputNames, current, select,
                    Text("input_search"), "input_search_empty", null, true, 460));
        }

        private sealed class SearchablePicker : PopupWindowContent
        {
            private readonly List<PickerOption> _candidates;
            private readonly string? _current;
            private readonly Action<string?> _select;
            private readonly string _searchTooltip;
            private readonly string _emptySearchKey;
            private readonly string? _emptyCandidatesKey;
            private readonly bool _includeUnset;
            private readonly float _width;
            private List<PickerOption> _rows = null!;
            private ListView _list = null!;

            internal SearchablePicker(IEnumerable<string> candidates, string? current, Action<string?> select,
                string searchTooltip, string emptySearchKey, string? emptyCandidatesKey, bool includeUnset, float width)
            {
                _candidates = new List<PickerOption>();
                var seen = new HashSet<string>(StringComparer.Ordinal);
                foreach (var candidate in candidates)
                    if (!string.IsNullOrEmpty(candidate) && seen.Add(candidate))
                        _candidates.Add(new PickerOption(candidate, candidate));

                _current = string.IsNullOrEmpty(current) ? null : current;
                _select = select;
                _searchTooltip = searchTooltip;
                _emptySearchKey = emptySearchKey;
                _emptyCandidatesKey = emptyCandidatesKey;
                _includeUnset = includeUnset;
                _width = width;
            }

            public override Vector2 GetWindowSize() => new(_width, 260);

            public override void OnGUI(Rect rect) { }

            public override void OnOpen()
            {
                var root = editorWindow.rootVisualElement;
                root.styleSheets.Add(AssetDatabase.LoadAssetAtPath<StyleSheet>(AssetRoot + "NativeFacialTrackingEditor.uss"));
                root.AddToClassList("nft-search-picker");
                root.AddToClassList("unity-base-dropdown");

                var search = new ToolbarSearchField { tooltip = _searchTooltip };
                _rows = new List<PickerOption>(_candidates.Count + (_includeUnset ? 1 : 0));
                _list = new ListView
                {
                    itemsSource = _rows,
                    fixedItemHeight = TreeRowHeight,
                    selectionType = SelectionType.Single
                };
                _list.AddToClassList("nft-search-picker-list");
                _list.makeItem = MakeOption;
                _list.bindItem = BindOption;
                _list.itemsChosen += items =>
                {
                    if (_rows.Count == 0) return;
                    foreach (var item in items)
                    {
                        if (item is not PickerOption option) continue;
                        Choose(option.Value);
                        break;
                    }
                };

                var empty = new Label();
                empty.AddToClassList("nft-note");
                root.Add(search);
                root.Add(_list);
                root.Add(empty);

                var unsetLabel = Text("mapping_unset");
                void Refresh(string query)
                {
                    _rows.Clear();
                    if (_includeUnset && unsetLabel.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0)
                        _rows.Add(new PickerOption(unsetLabel, null));
                    foreach (var candidate in _candidates)
                    {
                        if (candidate.Display.IndexOf(query, StringComparison.OrdinalIgnoreCase) < 0) continue;
                        _rows.Add(candidate);
                    }
                    if (_current is { } current && _rows.TrueForAll(option => option.Value != current)
                                                && current.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        _rows.Add(new PickerOption(current, current));
                    }

                    var selectedIndex = _rows.FindIndex(option => option.Value == _current);
                    _list.SetSelectionWithoutNotify(selectedIndex < 0 ? Array.Empty<int>() : new[] { selectedIndex });
                    _list.RefreshItems();
                    _list.EnableInClassList(HiddenClass, _rows.Count == 0);
                    empty.text = Text(_candidates.Count == 0 && _emptyCandidatesKey != null
                        ? _emptyCandidatesKey
                        : _emptySearchKey);
                    empty.EnableInClassList(HiddenClass, _rows.Count != 0);
                    if (_rows.Count > 0) _list.ScrollToItem(Math.Max(selectedIndex, 0));
                }

                search.RegisterValueChangedCallback(change => Refresh(change.newValue));
                root.RegisterCallback<NavigationCancelEvent>(evt =>
                {
                    evt.StopPropagation();
                    editorWindow.Close();
                }, TrickleDown.TrickleDown);
                search.RegisterCallback<KeyDownEvent>(evt =>
                {
                    if (_rows.Count == 0)
                    {
                        if (evt.keyCode is KeyCode.Return or KeyCode.KeypadEnter) evt.StopPropagation();
                        return;
                    }
                    var selected = _list.selectedIndex;
                    if (evt.keyCode == KeyCode.DownArrow || evt.keyCode == KeyCode.UpArrow)
                    {
                        var next = Mathf.Clamp(selected + (evt.keyCode == KeyCode.DownArrow ? 1 : -1),
                            0, _rows.Count - 1);
                        _list.SetSelectionWithoutNotify(new[] { next });
                        _list.ScrollToItem(next);
                        evt.StopPropagation();
                    }
                    else if (evt.keyCode is KeyCode.Return or KeyCode.KeypadEnter)
                    {
                        Choose(_rows[Mathf.Max(selected, 0)].Value);
                        evt.StopPropagation();
                    }
                }, TrickleDown.TrickleDown);

                Refresh("");
                search.schedule.Execute(() => search.Q<TextField>().Focus());
            }

            private VisualElement MakeOption()
            {
                var option = new VisualElement();
                option.AddToClassList("unity-base-dropdown__item");
                option.AddToClassList("nft-search-picker-option");
                var checkmark = new VisualElement { pickingMode = PickingMode.Ignore };
                checkmark.AddToClassList("unity-base-dropdown__checkmark");
                var checkmarkIcon = new Label("✓") { pickingMode = PickingMode.Ignore };
                checkmarkIcon.AddToClassList("nft-search-picker-checkmark-icon");
                checkmark.Add(checkmarkIcon);
                option.Add(checkmark);
                var label = new Label { pickingMode = PickingMode.Ignore };
                label.AddToClassList("unity-base-dropdown__label");
                option.Add(label);
                option.RegisterCallback<PointerUpEvent>(evt =>
                {
                    if (evt.button != 0) return;
                    Choose(((PickerOption)option.userData).Value);
                    evt.StopPropagation();
                });
                return option;
            }

            private void BindOption(VisualElement element, int index)
            {
                var option = _rows[index];
                element.userData = option;
                element.tooltip = option.Display;
                element.Q<Label>(className: "unity-base-dropdown__label").text = option.Display;
                element.EnableInClassList("nft-search-picker-option-selected", option.Value == _current);
            }

            private void Choose(string? candidate)
            {
                editorWindow.Close();
                _select(candidate);
            }

            private readonly struct PickerOption
            {
                internal readonly string Display;
                internal readonly string? Value;

                internal PickerOption(string display, string? value)
                {
                    Display = display;
                    Value = value;
                }
            }
        }

        private void OpenMappingKeyMenu(MappingTarget edit, Button anchor)
        {
            if (!IsCurrentMappingView(edit)) return;
            serializedObject.ApplyModifiedProperties();
            if (!IsCurrent(edit)) return;
            serializedObject.Update();
            var mappings = FindMappings(edit.SetIndex);
            if (mappings == null) return;

            var used = OccupiedMappingKeys(mappings, edit.Row.Ordinal);
            var choices = MappingInputNames.Where(key => !used.Contains(key));
            UnityEditor.PopupWindow.Show(anchor.worldBound,
                new SearchablePicker(choices, edit.Row.Key, key => CommitMapping(edit, MappingEdit.Key, key),
                    Text("tracking_key"), "mapping_empty", null, true, 300));
        }

        private static T Column<T>(T control, string column) where T : VisualElement
        {
            control.AddToClassList("nft-mapping-" + column);
            return control;
        }

        private sealed class MappingMultiplierField : FloatField
        {
            internal bool TryReadDraft(out float draft)
            {
                // Do not round-trip untouched text: Unity displays fewer digits than it stores.
                draft = text == ValueToString(value) ? value : StringToValue(text);
                return !draft.Equals(value);
            }

            internal void ShowCommittedValue(float multiplier)
            {
                SetValueWithoutNotify(multiplier);
                text = ValueToString(multiplier);
            }
        }

        private sealed class MappingRow : VisualElement
        {
            private readonly Label _heading = new();
            private readonly VisualElement _cells = new();
            private readonly Label _key = new();
            private readonly Button _unrecognizedKey = new();
            private readonly TextField _name = new() { name = "mapping-blendshape-name", isDelayed = true };
            private readonly Button _picker = new() { text = "…" };
            private readonly MappingMultiplierField _multiplier = new() { name = "mapping-multiplier", isDelayed = true };
            private readonly Button _remove = new() { text = "×", tooltip = Text("mapping_remove") };
            private const string PrefabOverrideClass = "nft-mapping-prefab-override";
            private readonly NativeFacialTrackingEditor _editor;
            private MappingTarget? _bound;
            private int _bindingVersion;

            internal MappingRow(NativeFacialTrackingEditor editor)
            {
                _editor = editor;
                _heading.AddToClassList("nft-mapping-group");
                Add(_heading);
                _cells.AddToClassList("nft-mapping-columns");
                Add(_cells);
                _cells.Add(Column(_key, "key"));
                _cells.Add(Column(_unrecognizedKey, "key"));
                var shape = Column(new VisualElement(), "shape");
                var nameCell = Column(new VisualElement(), "name-cell");
                nameCell.Add(_name);
                shape.Add(nameCell);
                shape.Add(Column(_picker, "button"));
                _cells.Add(shape);
                _cells.Add(Column(_multiplier, "multiplier"));
                _cells.Add(Column(_remove, "button"));

                _key.AddManipulator(new ContextualMenuManipulator(PopulateOverrideMenu));
                _unrecognizedKey.AddManipulator(new ContextualMenuManipulator(PopulateOverrideMenu));

                void PopulateOverrideMenu(ContextualMenuPopulateEvent evt)
                {
                    if (_bound is { } edit) editor.PopulateMappingOverrideMenu(evt.menu, edit);
                }

                _name.RegisterValueChangedCallback(change =>
                {
                    if (change.newValue == _name.value) CommitName(change.newValue, refresh: true);
                });
                _multiplier.RegisterValueChangedCallback(change => CommitMultiplier(change.newValue));
                _name.RegisterCallback<FocusInEvent>(_ => editor._focusedMappingRow = this);
                _multiplier.RegisterCallback<FocusInEvent>(_ => editor._focusedMappingRow = this);
                // Commit before TextField's default FocusOut handler emits an immediate ChangeEvent.
                // Rebinding the tree there interrupts the outgoing input's blur and caret cleanup.
                _name.RegisterCallback<FocusOutEvent>(_ =>
                {
                    if (CommitNameDraft()) editor.ScheduleMappingRefresh();
                    ClearDraftFocus();
                }, TrickleDown.TrickleDown);
                _multiplier.RegisterCallback<FocusOutEvent>(_ => ClearDraftFocus());
                RegisterCallback<DetachFromPanelEvent>(_ => ClearDraftFocus());

                void ClearDraftFocus()
                {
                    if (editor._focusedMappingRow == this) editor._focusedMappingRow = null;
                }

                RegisterBoundClick(_remove, edit => editor.CommitMapping(edit, MappingEdit.Remove));
                RegisterBoundClick(_picker, edit => editor.OpenBlendshapeMenu(edit, _picker, _name.value));
                RegisterBoundClick(_unrecognizedKey, edit => editor.OpenMappingKeyMenu(edit, _unrecognizedKey));
            }

            private void RegisterBoundClick(Button button, Action<MappingTarget> action)
            {
                int? pressedVersion = null;
                // Focus loss during pointer-down can commit a draft and rebind the pressed button.
                button.RegisterCallback<PointerDownEvent>(evt =>
                {
                    if (evt.button == (int)MouseButton.LeftMouse) pressedVersion = _bindingVersion;
                }, TrickleDown.TrickleDown);
                button.clickable.clickedWithEventInfo += evt =>
                {
                    if (evt is not NavigationSubmitEvent)
                    {
                        var version = pressedVersion;
                        pressedVersion = null;
                        if (version != _bindingVersion) return;
                    }

                    if (_bound is { } edit) action(edit);
                };
            }

            internal void CommitDraft()
            {
                CommitNameDraft();
                if (_multiplier.TryReadDraft(out var value)) CommitMultiplier(value);
            }

            private bool CommitNameDraft()
            {
                var draft = _name.text;
                if (_bound == null || _name.value == draft) return false;

                // A ChangeEvent sent here could be queued until after this row is rebound.
                _name.SetValueWithoutNotify(draft);
                return CommitName(draft, refresh: false);
            }

            private bool CommitName(string value, bool refresh)
            {
                if (_bound is not { } edit || !_editor.CommitMapping(edit, MappingEdit.Name, value, refresh: refresh))
                    return false;
                if (refresh) return true;

                if (edit.Row.Ordinal < 0)
                {
                    if (_editor.FindMappings(edit.SetIndex) is not { } mappings) return true;
                    var ordinal = mappings.arraySize - 1;
                    BindSlot(edit, mappings.GetArrayElementAtIndex(ordinal), ordinal);
                }
                else if (_editor.FindMappingSlot(edit) is { } slot)
                {
                    UpdateDisplayedSnapshot();
                    UpdateOverrideMarker(slot);
                }
                return true;
            }

            private void CommitMultiplier(float draft)
            {
                if (_bound is not { } edit) return;
                var value = Mathf.Clamp(draft, 0, 10);
                var changed = !float.IsNaN(value)
                    && _editor.CommitMapping(edit, MappingEdit.Multiplier, multiplier: value, refresh: false);
                if (_editor.FindMappingSlot(edit) is not { } slot) return;
                _multiplier.ShowCommittedValue(slot.FindPropertyRelative(nameof(BlendshapeMapping.m_multiplier)).floatValue);
                if (!changed) return;
                UpdateDisplayedSnapshot();
                UpdateOverrideMarker(slot);
            }

            internal void AlignHeader(VisualElement header, Label keyHeader, Label nameHeader)
            {
                void UpdateColumns(GeometryChangedEvent _)
                {
                    if (_bound == null) return; // Group headings have no mapping fields.
                    var keyX = _cells.ChangeCoordinatesTo(header, _cells.contentRect.position).x;
                    var nameX = _name.ChangeCoordinatesTo(header, _name.contentRect.position).x;
                    var multiplierX = _multiplier.ChangeCoordinatesTo(header, _multiplier.contentRect.position).x;
                    if (!(keyX >= 0 && nameX > keyX && multiplierX > nameX)) return;

                    header.style.paddingLeft = keyX;
                    keyHeader.style.width = nameX - keyX;
                    nameHeader.style.flexGrow = 0;
                    nameHeader.style.width = multiplierX - nameX;
                }

                _cells.RegisterCallback<GeometryChangedEvent>(UpdateColumns);
                _multiplier.RegisterCallback<GeometryChangedEvent>(UpdateColumns);
            }

            internal void Bind(MappingTarget binding)
            {
                UnbindRow();
                var row = binding.Row;
                _heading.EnableInClassList(HiddenClass, !row.IsHeading);
                _cells.EnableInClassList(HiddenClass, row.IsHeading);
                if (row.IsHeading)
                {
                    _heading.text = Text("mapping_group." + row.Category);
                    return;
                }

                _bound = binding;
                var unrecognized = !MappingInputIndices.ContainsKey(row.Key);
                _cells.EnableInClassList("nft-mapping-duplicate", row.DuplicateLocked);
                _key.EnableInClassList(HiddenClass, unrecognized);
                _unrecognizedKey.EnableInClassList(HiddenClass, !unrecognized);
                _key.text = _key.tooltip = row.Key;
                _unrecognizedKey.text = _unrecognizedKey.tooltip =
                    string.IsNullOrEmpty(row.Key) ? Text("mapping_unset") : row.Key;
                _cells.tooltip = row.DuplicateLocked ? Text("mapping_duplicate") : null;
                _name.SetValueWithoutNotify(row.Blendshape ?? "");
                _multiplier.ShowCommittedValue(row.Multiplier);
                _name.SetEnabled(!row.DuplicateLocked);
                _picker.SetEnabled(!row.DuplicateLocked);
                _multiplier.SetEnabled(false);
                UpdateRemoveButton();
                // Tree data can predate an in-place edit or promotion when the row is recycled.
                if (_editor.FindMappings(binding.SetIndex) is not { } mappings) return;
                var ordinal = FindMappingOrdinal(mappings, row);
                if (ordinal >= 0) BindSlot(binding, mappings.GetArrayElementAtIndex(ordinal), ordinal);
            }

            internal void UnbindRow()
            {
                ++_bindingVersion;
                _bound = null;
                _name.Unbind();
                _multiplier.Unbind();
                _cells.RemoveFromClassList(PrefabOverrideClass);
            }

            private void BindSlot(MappingTarget edit, SerializedProperty slot, int ordinal)
            {
                var name = slot.FindPropertyRelative(nameof(BlendshapeMapping.m_blendshapeName));
                var multiplier = slot.FindPropertyRelative(nameof(BlendshapeMapping.m_multiplier));
                var row = new MappingTreeNode(edit.Row.Category, false, edit.Row.Key, name.stringValue,
                    multiplier.floatValue, ordinal, edit.Row.DuplicateLocked);
                _bound = new MappingTarget(edit.SetIndex, edit.SetId, edit.Generation, row);
                if (_name.value != row.Blendshape) _name.SetValueWithoutNotify(row.Blendshape);
                _multiplier.ShowCommittedValue(row.Multiplier);
                _multiplier.SetEnabled(!row.DuplicateLocked);
                UpdateRemoveButton();
                UpdateOverrideMarker(slot);

                // Track scalar values without adding Unity's generic prefab menu and markers.
                _name.TrackPropertyValue(name, property =>
                {
                    if (_bound is not { } current || _editor.FindMappingSlot(current) is not { } updated) return;
                    if (_name.value != property.stringValue) _name.SetValueWithoutNotify(property.stringValue);
                    UpdateDisplayedSnapshot();
                    UpdateOverrideMarker(updated);
                });
                _multiplier.TrackPropertyValue(multiplier, property =>
                {
                    if (_bound is not { } current || _editor.FindMappingSlot(current) is not { } updated) return;
                    if (!_multiplier.value.Equals(property.floatValue)) _multiplier.ShowCommittedValue(property.floatValue);
                    UpdateDisplayedSnapshot();
                    UpdateOverrideMarker(updated);
                });
            }

            private void UpdateDisplayedSnapshot()
            {
                if (_bound is not { } edit) return;
                var row = new MappingTreeNode(edit.Row.Category, false, edit.Row.Key, _name.value, _multiplier.value,
                    edit.Row.Ordinal, edit.Row.DuplicateLocked);
                _bound = new MappingTarget(edit.SetIndex, edit.SetId, edit.Generation, row);
                UpdateRemoveButton();
            }

            private void UpdateRemoveButton()
            {
                _remove.SetEnabled(_bound is { } edit && edit.Row.Ordinal >= 0
                    && (edit.Row.DuplicateLocked || !string.IsNullOrEmpty(edit.Row.Blendshape)
                        || (edit.Row.Key.Length != 0 && !MappingInputIndices.ContainsKey(edit.Row.Key))));
            }

            private void UpdateOverrideMarker(SerializedProperty slot) =>
                _cells.EnableInClassList(PrefabOverrideClass, !_editor._selectedSetIsAdded && HasMappingOverride(slot));
        }
    }
}
#endif
