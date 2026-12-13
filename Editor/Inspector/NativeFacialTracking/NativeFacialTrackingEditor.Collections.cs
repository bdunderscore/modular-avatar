#nullable enable

#if MA_VRCSDK3_AVATARS_3_10_6_OR_NEWER
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;
using VRC.SDK3.Avatars.Components;
using static nadena.dev.modular_avatar.core.ModularAvatarNativeFT;
using Converter = nadena.dev.modular_avatar.core.editor.NativeFacialTrackingConfigurationConverter;

namespace nadena.dev.modular_avatar.core.editor
{
    internal sealed partial class NativeFacialTrackingEditor
    {
        private ListView _meshList = null!;
        private ListView _behaviorList = null!;
        private VisualElement _meshDetails = null!;
        private VisualElement _behaviorDetails = null!;
        private VisualElement? _collectionRoot;
        private bool _collectionsNeedUndoRefresh;

        private const string MissingClass = "native-facial-tracking-missing";
        private const string PickerClass = "native-facial-tracking-picker";

        private void BindCollections(VisualElement root)
        {
            _meshDetails = root.Q("mesh-details");
            _behaviorDetails = root.Q("behavior-details");
            BindMeshList(root);
            BindSetList(root);
            _behaviorList = CreateCollectionList(root, "behavior-list", nameof(ModularAvatarNativeFT.m_parameterBehaviors), "parameter_behaviors",
                (behavior, _) => BehaviorLabel(behavior), InitializeBehavior, RefreshSelectedBehavior);
            _collectionRoot = root;
            root.RegisterCallback<AttachToPanelEvent>(_ =>
            {
                if (_collectionRoot == root && _collectionsNeedUndoRefresh && target != null)
                    RefreshUndoCollections();
            });
            RefreshCollections();
            _collectionsNeedUndoRefresh = false;
        }

        private void RefreshAfterUndo(in UndoRedoInfo undo)
        {
            if (this == null || target == null) return;
            if (_collectionRoot?.panel != null)
                RefreshUndoCollections();
            else if (_collectionRoot != null)
                _collectionsNeedUndoRefresh = true;
        }

        private void RefreshUndoCollections()
        {
            _collectionsNeedUndoRefresh = false;
            RefreshCollections(fromUndo: true);
        }

        private void RefreshCollections(bool fromUndo = false)
        {
            if (_meshList == null || _behaviorList == null) return;
            serializedObject.Update();
            RefreshListController(_meshList);
            RefreshListController(_setList);
            RefreshListController(_behaviorList);
            RefreshSelectedMesh();
            RefreshSetList(fromUndo);
            RefreshSelectedBehavior();
        }

        private static void RefreshListController(ListView list)
        {
            var controller = (SerializedListController)list.viewController;
            controller.Refresh();
            controller.SyncStructuralSignature();
        }

        private ListView CreateCollectionList(VisualElement root, string name, string propertyName,
            string section, Func<SerializedProperty, int, string> label, Action<SerializedProperty> initialize,
            Action refresh, Action<int>? selectionChanged = null, string? empty = null,
            Action<Label, SerializedProperty>? styleLabel = null, Action<int>? authoredSelection = null)
        {
            var list = root.Q<ListView>(name);
            var array = serializedObject.FindProperty(propertyName);
            list.makeItem = () => new Label();
            list.bindItem = (element, index) =>
            {
                if (index >= array.arraySize) return;
                var entry = array.GetArrayElementAtIndex(index);
                var rowLabel = (Label)element;
                rowLabel.text = label(entry, index);
                styleLabel?.Invoke(rowLabel, entry);
            };
            ConfigureList(list, array, Text(section), initialize, refresh, selectionChanged,
                authoredSelection: authoredSelection);
            if (empty != null)
            {
                var emptyLabel = new Label(Text(empty));
                emptyLabel.AddToClassList("nft-note");
                list.parent.Insert(list.parent.IndexOf(list) + 1, emptyLabel);
                void UpdateEmpty() => emptyLabel.EnableInClassList(HiddenClass, array.arraySize != 0);
                list.viewController.itemsSourceSizeChanged += UpdateEmpty;
                list.TrackPropertyValue(array, _ => UpdateEmpty());
                UpdateEmpty();
            }
            return list;
        }

        private static void ConfigureList(ListView list, SerializedProperty array, string undoName,
            Action<SerializedProperty> initialize, Action? refresh = null, Action<int>? selectionChanged = null,
            bool refreshUnchangedRows = true, Action<int>? authoredSelection = null, int maxItems = int.MaxValue)
        {
            list.fixedItemHeight = TreeRowHeight;
            list.reorderMode = ListViewReorderMode.Animated;
            list.reorderable = true;
            list.showAddRemoveFooter = true;
            list.showBorder = true;

            var scroll = list.Q<ScrollView>();
            scroll.verticalScrollerVisibility = ScrollerVisibility.Hidden;
            // Hiding the scrollbar alone does not stop a ScrollView from consuming wheel input.
            scroll.mouseWheelScrollSize = 0;
            scroll.nestedInteractionKind = ScrollView.NestedInteractionKind.ForwardScrolling;
            scroll.style.flexBasis = StyleKeyword.Auto;
            scroll.style.flexGrow = 0;
            scroll.style.flexShrink = 0;
            list.style.flexShrink = 0;

            var controller = new SerializedListController(list, array, undoName, initialize,
                scroll.contentViewport, authoredSelection, maxItems);
            list.SetViewController(controller);
            controller.SyncStructuralSignature();
            list.TrackPropertyValue(array, current =>
            {
                current.serializedObject.UpdateIfRequiredOrScript();
                var changed = controller.ConsumeStructuralChange(current);
                if (changed || refreshUnchangedRows) controller.Refresh();
                if (changed) refresh?.Invoke();
            });
            controller.Refresh();
            list.selectionChanged += _ =>
            {
                if (controller.IsRefreshing) return;
                var userIndex = list.selectedIndex;
                // The footer clears selection after RemoveItems. Keep the adjacent row selected instead.
                if (userIndex < 0)
                    ClampListSelection(list, array.arraySize, controller.PreferredSelection);
                controller.PreferredSelection = list.selectedIndex;
                if (userIndex >= 0 && userIndex < array.arraySize) selectionChanged?.Invoke(userIndex);
                refresh?.Invoke();
            };
            controller.itemsSourceSizeChanged += () => refresh?.Invoke();
            list.itemIndexChanged += (_, _) => refresh?.Invoke();
        }

        private static int ClampListSelection(ListView list, int count, int? preferred = null)
        {
            var index = count == 0 ? -1 : Mathf.Clamp(preferred ?? list.selectedIndex, 0, count - 1);
            if (index != list.selectedIndex)
                list.SetSelectionWithoutNotify(index < 0 ? Array.Empty<int>() : new[] { index });
            return index;
        }

        // The ListView only stores row indices. Structural changes go directly through the
        // serialized array so adding and initializing a row are one undoable edit.
        private sealed class SerializedListController : ListViewController
        {
            private readonly ListView _list;
            private readonly SerializedProperty _array;
            private readonly string _undoName;
            private readonly Action<SerializedProperty> _initialize;
            private readonly VisualElement _expandedViewport;
            private readonly Action<int>? _authoredSelection;
            private readonly Button? _limitedAddButton;
            private readonly int _maxItems;
            private readonly List<int> _rows = new();
            private string _structuralSignature = "";

            internal int PreferredSelection { get; set; } = -1;
            internal bool IsRefreshing { get; private set; }

            internal SerializedListController(ListView list, SerializedProperty array, string undoName,
                Action<SerializedProperty> initialize, VisualElement expandedViewport, Action<int>? authoredSelection,
                int maxItems)
            {
                _list = list;
                _array = array;
                _undoName = undoName;
                _initialize = initialize;
                _expandedViewport = expandedViewport;
                _authoredSelection = authoredSelection;
                _maxItems = maxItems;
                if (maxItems != int.MaxValue) _limitedAddButton = list.Q<Button>(BaseListView.footerAddButtonName);
            }

            internal void SyncStructuralSignature()
            {
                _structuralSignature = ComputeStructuralSignature(_array);
            }

            internal bool ConsumeStructuralChange(SerializedProperty current)
            {
                var signature = ComputeStructuralSignature(current);
                if (signature == _structuralSignature) return false;
                _structuralSignature = signature;
                return true;
            }

            private static string ComputeStructuralSignature(SerializedProperty array)
            {
                var signature = new StringBuilder();
                signature.Append(array.arraySize);
                for (var index = 0; index < array.arraySize; index++)
                {
                    var element = array.GetArrayElementAtIndex(index);
                    if (element.propertyType == SerializedPropertyType.ManagedReference)
                        signature.Append('|').Append(element.managedReferenceId);

                    var target = element.FindPropertyRelative(nameof(AvatarObjectReference.targetObject));
                    if (target != null)
                    {
                        var value = target.objectReferenceValue;
                        signature.Append("|t:").Append(value == null ? 0 : value.GetInstanceID());
                    }

                    var path = element.FindPropertyRelative(nameof(AvatarObjectReference.referencePath));
                    if (path == null) continue;
                    var referencePath = path.stringValue ?? "";
                    signature.Append("|p:").Append(referencePath.Length).Append(':').Append(referencePath);
                }
                return signature.ToString();
            }

            internal void Refresh(int? selection = null)
            {
                IsRefreshing = true;
                try
                {
                    var count = _array.arraySize;
                    if (count < _rows.Count) _rows.RemoveRange(count, _rows.Count - count);
                    while (_rows.Count < count) _rows.Add(_rows.Count);
                    if (_list.itemsSource == null) _list.itemsSource = _rows;
                    _list.SetEnabled(_array.editable);
                    if (_limitedAddButton != null)
                    {
                        var canAdd = count < _maxItems;
                        _limitedAddButton.SetEnabled(canAdd);
                        _limitedAddButton.tooltip = canAdd ? null : Text("behavior_input_limit");
                    }
                    // Unity lays out the native border and footer around the rows.
                    _expandedViewport.style.height = TreeRowHeight * Mathf.Max(count, 1);
                    var preferred = _list.selectedIndex >= 0 ? _list.selectedIndex : PreferredSelection;
                    _list.RefreshItems();
                    PreferredSelection = ClampListSelection(_list, count, selection ?? preferred);
                }
                finally
                {
                    IsRefreshing = false;
                }
            }

            public override void AddItems(int itemCount)
            {
                if (itemCount <= 0 || !BeginEdit(adding: true)) return;
                var start = _array.arraySize;
                itemCount = Math.Min(itemCount, _maxItems - start);
                for (var index = start; index < start + itemCount; index++)
                {
                    _array.InsertArrayElementAtIndex(index);
                    _initialize(_array.GetArrayElementAtIndex(index));
                }
                _array.serializedObject.ApplyModifiedProperties();
                SyncStructuralSignature();
                Refresh(_array.arraySize - 1);
                _authoredSelection?.Invoke(PreferredSelection);
                RaiseItemsAdded(Enumerable.Range(start, itemCount));
                RaiseOnSizeChanged();
            }

            public override void RemoveItems(List<int>? indices)
            {
                if (indices == null || indices.Count == 0 || !BeginEdit()) return;
                indices.Sort();
                for (var i = indices.Count - 1; i >= 0; i--)
                {
                    var index = indices[i];
                    if (index < 0 || index >= _array.arraySize) continue;
                    _array.DeleteArrayElementAtIndex(index);
                }
                _array.serializedObject.ApplyModifiedProperties();
                SyncStructuralSignature();
                Refresh(indices[0]);
                _authoredSelection?.Invoke(PreferredSelection);
                RaiseItemsRemoved(indices);
                RaiseOnSizeChanged();
            }

            public override void Move(int index, int newIndex)
            {
                if (index == newIndex || !BeginEdit() || !_array.MoveArrayElement(index, newIndex)) return;
                _array.serializedObject.ApplyModifiedProperties();
                SyncStructuralSignature();
                Refresh(newIndex);
                _authoredSelection?.Invoke(PreferredSelection);
                RaiseItemIndexChanged(index, newIndex);
            }

            private bool BeginEdit(bool adding = false)
            {
                var serialized = _array.serializedObject;
                serialized.ApplyModifiedProperties();
                serialized.Update();
                if (!_array.editable || (adding && _array.arraySize >= _maxItems)) return false;
                Undo.IncrementCurrentGroup();
                Undo.SetCurrentGroupName(_undoName);
                return true;
            }
        }

        private void BindMeshList(VisualElement root)
        {
            _meshList = root.Q<ListView>("mesh-list");
            var meshes = serializedObject.FindProperty(nameof(ModularAvatarNativeFT.m_faceTrackingMeshes));
            _meshList.makeItem = () => new VisualElement();
            _meshList.bindItem = (element, index) =>
            {
                if (index >= meshes.arraySize) return;
                // Native ObjectField sends live picker updates directly to the instance that opened it.
                // Give each binding its own field so an old selector cannot write to a recycled row.
                var field = new ObjectField { objectType = typeof(SkinnedMeshRenderer), allowSceneObjects = true };
                field.AddToClassList("nft-mesh-field");
                var reference = meshes.GetArrayElementAtIndex(index);
                var avatar = FindDescriptor();
                var value = Configuration.FaceTrackingMeshes[index];
                Converter.TryResolveMeshReference(Configuration, value, avatar, out var renderer, out _);
                field.RegisterValueChangedCallback(change =>
                {
                    if (target != null && field.parent == element)
                        SetMesh(field, index, ref value, change.newValue as SkinnedMeshRenderer, change.previousValue);
                });
                field.SetValueWithoutNotify(renderer);
                field.SetEnabled(avatar != null);
                field.tooltip = renderer == null && HasStoredReference(reference) ? StoredReferenceName(reference) : Text("mesh");
                element.Add(field);
            };
            _meshList.unbindItem = (element, _) => element.Clear();
            ConfigureList(_meshList, meshes, Text("meshes"), InitializeMesh, RefreshSelectedMesh,
                refreshUnchangedRows: false);
        }

        private void RefreshSelectedMesh()
        {
            _meshDetails.Unbind();
            _meshDetails.Clear();
            var meshes = serializedObject.FindProperty(nameof(ModularAvatarNativeFT.m_faceTrackingMeshes));
            var index = ClampListSelection(_meshList, meshes.arraySize);
            ((SerializedListController)_meshList.viewController).PreferredSelection = index;
            _meshDetails.EnableInClassList(HiddenClass, index < 0);
            if (index < 0) return;

            var avatar = FindDescriptor();
            var reference = meshes.GetArrayElementAtIndex(index);
            Converter.TryResolveMeshReference(Configuration, Configuration.FaceTrackingMeshes[index], avatar, out var target, out _);
            if (HasStoredReference(reference) && target == null)
            {
                var name = StoredReferenceName(reference);
                _meshDetails.Add(new Label(name) { tooltip = name });
            }
            if (avatar == null)
                _meshDetails.Add(Help(Text("mesh_requires_avatar"), HelpBoxMessageType.Info));
            else if (HasStoredReference(reference) && target == null)
                _meshDetails.Add(Help(Text("mesh_missing"), HelpBoxMessageType.Warning));
        }

        private static bool TargetsBlendshape(BehaviorTarget target) =>
            target is BehaviorTarget.ApplyToBlendshape or BehaviorTarget.LimitBlendshapeMax or BehaviorTarget.LimitBlendshapeMin;

        internal static string BehaviorLabel(SerializedProperty behavior)
        {
            var target = behavior.FindPropertyRelative(nameof(ParameterBehavior.m_target));
            if (target == null) return Text("missing_entry");
            var mode = (BehaviorTarget)target.intValue;
            var title = Text(mode switch
            {
                BehaviorTarget.ForwardToAnimator => "behavior_target.ForwardToAnimator",
                BehaviorTarget.ApplyBlendSetWeight => "behavior_target.ApplyBlendSetWeight",
                BehaviorTarget.ApplyToBlendshape => "behavior_target.ApplyToBlendshape",
                BehaviorTarget.LimitBlendshapeMax => "behavior_summary.limit_max",
                BehaviorTarget.LimitBlendshapeMin => "behavior_summary.limit_min",
                _ => "behavior"
            });

            string destination;
            if (TargetsBlendshape(mode))
            {
                var shape = behavior.FindPropertyRelative(nameof(ParameterBehavior.m_targetBlendshape)).stringValue;
                var weightSet = behavior.FindPropertyRelative(nameof(ParameterBehavior.m_weightBlendshapeSet)).stringValue;
                destination = string.IsNullOrEmpty(weightSet) ? shape : $"{weightSet}/{shape}";
            }
            else if (mode == BehaviorTarget.ForwardToAnimator)
                destination = behavior.FindPropertyRelative(nameof(ParameterBehavior.m_animatorParameter)).stringValue;
            else if (mode == BehaviorTarget.ApplyBlendSetWeight)
                destination = behavior.FindPropertyRelative(nameof(ParameterBehavior.m_targetBlendshapeSet)).stringValue;
            else
                return title;

            return string.IsNullOrEmpty(destination) ? title : $"{title}: {destination}";
        }

        private void RefreshSelectedBehavior()
        {
            var container = _behaviorDetails;
            container.Unbind();
            container.Clear();
            var behaviors = serializedObject.FindProperty(nameof(ModularAvatarNativeFT.m_parameterBehaviors));
            var index = ClampListSelection(_behaviorList, behaviors.arraySize);
            ((SerializedListController)_behaviorList.viewController).PreferredSelection = index;
            if (index < 0)
            {
                container.AddToClassList(HiddenClass);
                return;
            }

            var behavior = behaviors.GetArrayElementAtIndex(index);
            var target = behavior.FindPropertyRelative(nameof(ParameterBehavior.m_target));
            container.EnableInClassList(HiddenClass, target == null);
            if (target == null) return;

            container.Add(Bound(target, Text("behavior_target")));
            var animatorProperty = behavior.FindPropertyRelative(nameof(ParameterBehavior.m_animatorParameter));
            var targetSetProperty = behavior.FindPropertyRelative(nameof(ParameterBehavior.m_targetBlendshapeSet));
            var targetShapeProperty = behavior.FindPropertyRelative(nameof(ParameterBehavior.m_targetBlendshape));
            var weightSetProperty = behavior.FindPropertyRelative(nameof(ParameterBehavior.m_weightBlendshapeSet));
            var animator = BoundName(animatorProperty, Text("animator_parameter"));
            animator.name = "behavior-animator-parameter";
            var targetSet = NamePicker(targetSetProperty, Text("target_blendshape_set"), GetSetNames);
            targetSet.name = "behavior-target-set";
            var targetShape = NamePicker(targetShapeProperty, Text("target_blendshape"), GetBlendshapeCandidates, searchable: true);
            targetShape.name = "behavior-target-shape";
            var weightSet = NamePicker(weightSetProperty, Text("weight_blendshape_set"), GetSetNames);
            weightSet.name = "behavior-weight-set";
            weightSet.tooltip = Text("weight_blendshape_set_hint");
            container.Add(animator);
            container.Add(targetSet);
            container.Add(targetShape);
            container.Add(weightSet);
            void RefreshTarget(SerializedProperty current)
            {
                var mode = (BehaviorTarget)current.intValue;
                var blendshape = TargetsBlendshape(mode);
                animator.EnableInClassList(HiddenClass, mode != BehaviorTarget.ForwardToAnimator);
                targetSet.EnableInClassList(HiddenClass, mode != BehaviorTarget.ApplyBlendSetWeight);
                targetShape.EnableInClassList(HiddenClass, !blendshape);
                weightSet.EnableInClassList(HiddenClass, !blendshape);
                _behaviorList.RefreshItems();
            }
            RefreshTarget(target);
            container.TrackPropertyValue(target, RefreshTarget);
            Action<SerializedProperty> repaintTitle = _ => _behaviorList.RefreshItems();
            container.TrackPropertyValue(animatorProperty, repaintTitle);
            container.TrackPropertyValue(targetSetProperty, repaintTitle);
            container.TrackPropertyValue(targetShapeProperty, repaintTitle);
            container.TrackPropertyValue(weightSetProperty, repaintTitle);

            var combine = behavior.FindPropertyRelative(nameof(ParameterBehavior.m_combine));
            container.Add(Bound(combine, Text("combine")));
            var expression = new TextField(Text("expression")) { multiline = true, maxLength = 1024 };
            expression.AddToClassList("unity-base-field__aligned");
            expression.Q(className: TextField.inputUssClassName).style.whiteSpace = WhiteSpace.Normal;
            expression.BindProperty(behavior.FindPropertyRelative(nameof(ParameterBehavior.m_expression)));
            container.Add(expression);
            var inputRows = CreateInputList(behavior.FindPropertyRelative(nameof(ParameterBehavior.m_inputs)));
            container.Add(inputRows);
            void RefreshCombine(SerializedProperty current)
            {
                var custom = (BehaviorCombine)current.intValue == BehaviorCombine.Custom;
                expression.EnableInClassList(HiddenClass, !custom);
                inputRows.EnableInClassList(HiddenClass, custom);
            }
            RefreshCombine(combine);
            container.TrackPropertyValue(combine, RefreshCombine);
        }

        private ListView CreateInputList(SerializedProperty inputs)
        {
            var list = new ListView { name = "behavior-inputs" };
            var inputLabel = Text("input");
            var invertLabel = Text("invert");
            list.makeItem = () =>
            {
                var row = new VisualElement();
                row.AddToClassList("nft-input-row");
                var button = new Button();
                button.AddToClassList("nft-input-choice");
                var invert = new Toggle(invertLabel);
                invert.AddToClassList("nft-input-invert");
                row.Add(button);
                row.Add(invert);
                button.clicked += () =>
                {
                    if (button.userData is not SerializedProperty edit) return;
                    var id = edit.managedReferenceId;
                    var path = edit.propertyPath;
                    if (edit.FindPropertyRelative(nameof(BehaviorInput.m_inputName)) is not { } name) return;
                    ShowInputPicker(button, name.stringValue, selection =>
                    {
                        if (target == null || button.panel == null || !ReferenceEquals(button.userData, edit)) return;
                        var value = selection ?? "";
                        serializedObject.Update();
                        var property = FindManagedRow(path, id)?.FindPropertyRelative(nameof(BehaviorInput.m_inputName));
                        if (property == null || property.stringValue == value) return;
                        Undo.IncrementCurrentGroup();
                        Undo.SetCurrentGroupName(inputLabel);
                        property.stringValue = value;
                        serializedObject.ApplyModifiedProperties();
                        UpdateInputButton(button, value);
                    });
                };
                return row;
            };
            list.bindItem = (row, index) =>
            {
                if (index >= inputs.arraySize) return;
                var input = inputs.GetArrayElementAtIndex(index);
                var name = input.FindPropertyRelative(nameof(BehaviorInput.m_inputName));
                var button = (Button)row[0];
                var invert = (Toggle)row[1];
                button.userData = name == null ? null : input;
                row.SetEnabled(name != null);
                UpdateInputButton(button, name?.stringValue);
                if (name == null)
                    invert.SetValueWithoutNotify(false);
                else
                    invert.BindProperty(input.FindPropertyRelative(nameof(BehaviorInput.m_invert)));
            };
            list.unbindItem = (row, _) =>
            {
                row[0].userData = null;
                row[1].Unbind();
            };
            ConfigureList(list, inputs, inputLabel, InitializeInput, maxItems: Converter.MaxBehaviorInputs);
            return list;
        }

        private static void UpdateInputButton(Button button, string? value)
        {
            button.text = string.IsNullOrEmpty(value) ? "—" : value;
            button.tooltip = value;
        }

        private PropertyField Bound(SerializedProperty property, string label)
        {
            var field = new PropertyField(property, label);
            field.BindProperty(property);
            return field;
        }

        private static TextField BoundName(SerializedProperty property, string label)
        {
            var field = new NameField(label);
            field.AddToClassList("unity-base-field__aligned");
            field.BindProperty(property);
            return field;
        }

        private VisualElement NamePicker(SerializedProperty property, string label, Func<IEnumerable<string>> choices,
            bool searchable = false)
        {
            var row = new VisualElement();
            row.AddToClassList(PickerClass);
            var entry = BoundName(property, label);
            var path = property.propertyPath;
            row.Add(entry);
            var picker = new Button { text = "…" };
            picker.clicked += () =>
            {
                serializedObject.ApplyModifiedProperties();
                if (searchable)
                {
                    ShowBlendshapePicker(picker, entry.value, value =>
                    {
                        if (value != null && target != null && picker.panel != null) SetString(path, value);
                    });
                    return;
                }
                var values = choices().Where(x => !string.IsNullOrEmpty(x)).Distinct(StringComparer.Ordinal).ToList();
                UnityEditor.PopupWindow.Show(picker.worldBound,
                    new SearchablePicker(values, values.Contains(entry.value) ? entry.value : null, value =>
                    {
                        if (value != null && target != null && picker.panel != null) SetString(path, value);
                    }, label, "mapping_empty", null, false, 300));
            };
            row.Add(picker);
            return row;
        }
        private void AutoFillSet(string setPath, SetViewState state, string? filter)
        {
            serializedObject.ApplyModifiedProperties();
            var candidates = GetBlendshapeCandidates();
            if (candidates.Count == 0)
            {
                state.Feedback = "auto_fill_no_candidates";
                RefreshCollections();
                return;
            }
            var mappings = serializedObject.FindProperty(setPath).FindPropertyRelative(nameof(BlendshapeSet.m_mappings));
            if (!CanAutoFill(mappings, candidates, filter))
            {
                state.Feedback = "auto_fill_no_matches";
                RefreshCollections();
                return;
            }
            state.Feedback = null;
            Mutate(Text("auto_fill"), () =>
                AutoFill(serializedObject.FindProperty(setPath).FindPropertyRelative(nameof(BlendshapeSet.m_mappings)), candidates, filter));
        }

        internal static bool AutoFill(SerializedProperty? mappings, IReadOnlyList<string>? candidates, string? filter)
        {
            if (mappings == null || candidates == null) return false;
            var changed = false;
            foreach (var match in SelectBestMatches(candidates, filter))
            {
                SerializedProperty? empty = null;
                var occupied = false;
                for (var i = 0; i < mappings.arraySize; i++)
                {
                    var mapping = mappings.GetArrayElementAtIndex(i);
                    var input = mapping.FindPropertyRelative(nameof(BlendshapeMapping.m_inputName));
                    if (input.stringValue != match.Key) continue;
                    if (!string.IsNullOrEmpty(mapping.FindPropertyRelative(nameof(BlendshapeMapping.m_blendshapeName)).stringValue)) occupied = true;
                    else empty ??= mapping;
                }
                if (occupied) continue;
                empty ??= AppendMappingSlot(mappings, match.Key);
                empty.FindPropertyRelative(nameof(BlendshapeMapping.m_blendshapeName)).stringValue = match.Value;
                empty.FindPropertyRelative(nameof(BlendshapeMapping.m_multiplier)).floatValue = 1;
                changed = true;
            }
            return changed;
        }

        internal static bool AutoFill(SerializedProperty? mappings, IEnumerable<SkinnedMeshRenderer?>? renderers, string? filter)
        {
            return AutoFill(mappings, ScanBlendshapeCandidates(renderers), filter);
        }

        private static bool CanAutoFill(SerializedProperty mappings, IReadOnlyList<string> candidates, string? filter)
        {
            foreach (var match in SelectBestMatches(candidates, filter))
            {
                var occupied = false;
                for (var i = 0; i < mappings.arraySize; i++)
                {
                    var mapping = mappings.GetArrayElementAtIndex(i);
                    if (mapping.FindPropertyRelative(nameof(BlendshapeMapping.m_inputName)).stringValue == match.Key
                        && !string.IsNullOrEmpty(mapping.FindPropertyRelative(nameof(BlendshapeMapping.m_blendshapeName)).stringValue))
                    {
                        occupied = true;
                        break;
                    }
                }
                if (!occupied) return true;
            }
            return false;
        }

        private static IEnumerable<KeyValuePair<string, string>> SelectBestMatches(IReadOnlyList<string> candidates, string? filter)
        {
            var selected = new Dictionary<string, (string candidate, int rank)>(StringComparer.Ordinal);
            foreach (var candidate in candidates.Where(x => !string.IsNullOrEmpty(x))
                         .Where(x => string.IsNullOrEmpty(filter) || x.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0)
                         .Distinct(StringComparer.Ordinal))
            {
                AddMatches(candidate, selected);
            }
            return MappingInputNames.Where(selected.ContainsKey)
                .Select(key => new KeyValuePair<string, string>(key, selected[key].candidate));
        }

        private static void AddMatches(string candidate, Dictionary<string, (string candidate, int rank)> selected)
        {
            for (var i = 0; i < NativeFacialTrackingConfigurationConverter.TrackingKeyNames.Length; i++)
            {
                var key = NativeFacialTrackingConfigurationConverter.TrackingKeyNames[i];
                if (string.Equals(candidate, key, StringComparison.Ordinal)) AddMatch(key, candidate, 0, selected);
                else if (string.Equals(candidate, key, StringComparison.OrdinalIgnoreCase)) AddMatch(key, candidate, 1, selected);
            }
            foreach (var key in NativeFacialTrackingConfigurationConverter.VisemeNames)
            {
                var suffix = key.StartsWith("Viseme_", StringComparison.OrdinalIgnoreCase) ? key[7..] : key;
                if (string.Equals(candidate, "vrc.v_" + suffix, StringComparison.OrdinalIgnoreCase)) AddMatch(key, candidate, 2, selected);
                else if (string.Equals(candidate, "v_" + suffix, StringComparison.OrdinalIgnoreCase)) AddMatch(key, candidate, 3, selected);
                else if (string.Equals(candidate, "Viseme_" + suffix, StringComparison.OrdinalIgnoreCase)) AddMatch(key, candidate, 4, selected);
                else if (string.Equals(candidate, suffix, StringComparison.OrdinalIgnoreCase)) AddMatch(key, candidate, 5, selected);
            }
        }

        private static void AddMatch(string key, string candidate, int rank,
            Dictionary<string, (string candidate, int rank)> selected)
        {
            if (!selected.TryGetValue(key, out var previous) || rank < previous.rank) selected[key] = (candidate, rank);
        }

        private List<string> GetBlendshapeCandidates() => ScanBlendshapeCandidates(GetCandidateRenderers());

        private IEnumerable<SkinnedMeshRenderer> GetCandidateRenderers()
        {
            var avatar = FindDescriptor();
            if (avatar == null) yield break;

            // Suggestions describe this binding's authored renderers, not the composed avatar.
            foreach (var reference in Configuration.FaceTrackingMeshes)
            {
                if (Converter.TryResolveMeshReference(Configuration, reference, avatar, out var renderer, out _) && renderer != null)
                    yield return renderer;
            }
        }

        internal static List<string> ScanBlendshapeCandidates(IEnumerable<SkinnedMeshRenderer?>? renderers)
        {
            var names = new List<string>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var renderer in renderers ?? Enumerable.Empty<SkinnedMeshRenderer?>())
            {
                if (renderer == null || renderer.sharedMesh == null) continue;
                var mesh = renderer.sharedMesh;
                for (var i = 0; i < mesh.blendShapeCount; i++)
                {
                    var name = mesh.GetBlendShapeName(i);
                    if (!string.IsNullOrEmpty(name) && seen.Add(name)) names.Add(name);
                }
            }
            return names;
        }

        private IEnumerable<string> GetSetNames()
        {
            foreach (var set in Configuration.BlendshapeSets)
                if (set != null) yield return set.Name;
            var descriptor = FindDescriptor();
            if (descriptor == null) yield break;
            var descriptorSets = descriptor.faceTrackingBlendshapesSetList;
            if (descriptorSets == null || descriptorSets.Count == 0) yield break;
            if (descriptor.GetComponentsInChildren<ModularAvatarNativeFT>(true)
                    .Any(binding => binding.enabled && binding.ClearBaseConfiguration)) yield break;

            foreach (var set in descriptorSets)
                if (set != null) yield return set.setName;
        }

        private SerializedProperty? FindManagedRow(string path, long id)
        {
            var property = serializedObject.FindProperty(path);
            return property?.propertyType == SerializedPropertyType.ManagedReference && property.managedReferenceId == id
                ? property
                : null;
        }

        private void SetMesh(ObjectField field, int index, ref AvatarObjectReference? expected,
            SkinnedMeshRenderer? renderer, UnityEngine.Object? previous)
        {
            (GameObject Avatar, GameObject Renderer)? resolved = null;
            if (renderer != null)
            {
                var avatar = FindDescriptor();
                if (avatar == null || (renderer.transform != avatar.transform && !renderer.transform.IsChildOf(avatar.transform)))
                {
                    ShowFeedback("mesh_outside_avatar", renderer.name);
                    field.SetValueWithoutNotify(previous);
                    return;
                }
                resolved = (avatar.gameObject, renderer.gameObject);
            }
            serializedObject.ApplyModifiedProperties();
            serializedObject.Update();
            var meshes = Configuration.FaceTrackingMeshes;
            if (index >= meshes.Count || !ReferenceEquals(meshes[index], expected))
            {
                field.SetValueWithoutNotify(previous);
                return;
            }
            var reference = serializedObject.FindProperty(nameof(ModularAvatarNativeFT.m_faceTrackingMeshes))
                .GetArrayElementAtIndex(index);
            Undo.IncrementCurrentGroup();
            Undo.SetCurrentGroupName(Text("mesh"));
            var target = reference.FindPropertyRelative(nameof(AvatarObjectReference.targetObject));
            var relative = reference.FindPropertyRelative(nameof(AvatarObjectReference.referencePath));
            if (resolved is { } assignment)
            {
                target.objectReferenceValue = assignment.Renderer;
                relative.stringValue = assignment.Renderer == assignment.Avatar
                    ? AvatarObjectReference.AVATAR_ROOT
                    : RuntimeUtil.RelativePath(assignment.Avatar, assignment.Renderer) ?? "";
            }
            else
            {
                target.objectReferenceValue = null;
                relative.stringValue = "";
            }
            serializedObject.ApplyModifiedProperties();
            expected = Configuration.FaceTrackingMeshes[index];

            // The field already shows the live edit. Keep it bound so the native picker can send further updates.
            ((SerializedListController)_meshList.viewController).SyncStructuralSignature();
            field.tooltip = Text("mesh");
            RefreshSelectedMesh();
        }

        private static bool HasStoredReference(SerializedProperty reference)
        {
            var target = reference.FindPropertyRelative(nameof(AvatarObjectReference.targetObject));
            return target != null && (target.objectReferenceValue != null
                || !string.IsNullOrEmpty(reference.FindPropertyRelative(nameof(AvatarObjectReference.referencePath)).stringValue));
        }

        private static string? StoredReferenceName(SerializedProperty reference)
        {
            var path = reference.FindPropertyRelative(nameof(AvatarObjectReference.referencePath)).stringValue;
            return !string.IsNullOrEmpty(path) ? path : reference.FindPropertyRelative(nameof(AvatarObjectReference.targetObject)).objectReferenceValue?.name;
        }

        private HelpBox Help(string message, HelpBoxMessageType type)
        {
            var help = new HelpBox(message, type);
            help.AddToClassList(MissingClass);
            return help;
        }


        private void SetString(string path, string value)
        {
            Mutate(Text("tracking_key"), () => serializedObject.FindProperty(path).stringValue = value);
        }

        private void BeginMutation(string action)
        {
            serializedObject.ApplyModifiedProperties();
            serializedObject.Update();
            Undo.IncrementCurrentGroup();
            Undo.SetCurrentGroupName(action);
        }

        private void Mutate(string action, Action mutation)
        {
            BeginMutation(action);
            mutation();
            serializedObject.ApplyModifiedProperties();
            RefreshCollections();
        }

        private string NextSetName()
        {
            var names = new HashSet<string>(StringComparer.Ordinal);
            foreach (var set in Configuration.BlendshapeSets)
                if (set != null) names.Add(set.Name);
            var descriptor = FindDescriptor();
            if (descriptor != null)
                foreach (var set in descriptor.faceTrackingBlendshapesSetList ?? Enumerable.Empty<VRCAvatarDescriptor.FaceTrackingBlendshapesSet>())
                    if (set != null) names.Add(set.setName);
            for (var i = 1;; i++) if (names.Add("unnamed" + i)) return "unnamed" + i;
        }

        private static void InitializeMesh(SerializedProperty property)
        {
            property.FindPropertyRelative(nameof(AvatarObjectReference.targetObject)).objectReferenceValue = null;
            property.FindPropertyRelative(nameof(AvatarObjectReference.referencePath)).stringValue = "";
        }

        private void InitializeSet(SerializedProperty property)
        {
            var set = new BlendshapeSet { Name = NextSetName() };
            foreach (var inputName in Converter.MappingInputNames)
                set.Mappings.Add(new BlendshapeMapping { InputName = inputName });
            property.managedReferenceValue = set;
        }

        private static void InitializeBehavior(SerializedProperty property) =>
            property.managedReferenceValue = new ParameterBehavior();

        private static void InitializeInput(SerializedProperty property) =>
            property.managedReferenceValue = new BehaviorInput();
    }
}
#endif
