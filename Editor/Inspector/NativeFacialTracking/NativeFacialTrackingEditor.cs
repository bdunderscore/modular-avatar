#nullable enable

using UnityEditor;
using UnityEngine.UIElements;
using static nadena.dev.modular_avatar.core.editor.Localization;
#if MA_VRCSDK3_AVATARS_3_10_6_OR_NEWER
using System;
using UnityEditor.UIElements;
using VRC.SDK3.Avatars.Components;
using VRC.SDKBase;
using static nadena.dev.modular_avatar.core.ModularAvatarNativeFT;
using Converter = nadena.dev.modular_avatar.core.editor.NativeFacialTrackingConfigurationConverter;
#endif

namespace nadena.dev.modular_avatar.core.editor
{
    [CustomEditor(typeof(ModularAvatarNativeFT))]
    internal sealed partial class NativeFacialTrackingEditor : MAEditorBase
    {
        private static string Text(string suffix) => L.GetLocalizedString("native_facial_tracking." + suffix);

        protected override void OnInnerInspectorGUI()
        {
#if MA_VRCSDK3_AVATARS_3_10_6_OR_NEWER
            EditorGUILayout.HelpBox(Text("requires_uitk"), MessageType.Info);
#else
            EditorGUILayout.HelpBox(Text("requires_sdk"), MessageType.Info);
#endif
        }

        protected override VisualElement CreateInnerInspectorGUI()
        {
#if MA_VRCSDK3_AVATARS_3_10_6_OR_NEWER
            ReleaseInspector();
            var root = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(AssetRoot + "NativeFacialTrackingEditor.uxml")
                .CloneTree();
            root.styleSheets.Add(AssetDatabase.LoadAssetAtPath<StyleSheet>(AssetRoot + "NativeFacialTrackingEditor.uss"));
            UI.Localize(root);
            root.Bind(serializedObject);

            var currentDescriptor = FindDescriptor();
            var dampenProperty = serializedObject.FindProperty(nameof(ModularAvatarNativeFT.m_visemeDampen));
            var amount = root.Q("viseme-dampen-amount");
            var prerequisites = root.Q<HelpBox>("viseme-dampen-prerequisites");
            void RefreshDampening()
            {
                if (target == null) return;
                var config = Configuration;
                var usesAmount = config.VisemeDampen is VisemeDampenOverride.DampenVisemes or VisemeDampenOverride.DampenTracking;
                var moveLipSync = currentDescriptor != null
                    && currentDescriptor.lipSync == VRC_AvatarDescriptor.LipSyncStyle.VisemeBlendShapeFaceTracking;
                var useAllTrackingKeys = currentDescriptor != null && currentDescriptor.useAllTrackingKeys;
                if (currentDescriptor != null)
                {
                    foreach (var binding in currentDescriptor.GetComponentsInChildren<ModularAvatarNativeFT>(true))
                    {
                        if (!binding.enabled) continue;
                        moveLipSync |= binding.MoveLipSyncToViseme;
                        useAllTrackingKeys |= binding.UseAllTrackingKeys;
                    }
                }
                var showPrerequisites = usesAmount && currentDescriptor != null
                    && (!moveLipSync || !useAllTrackingKeys);
                amount.EnableInClassList(HiddenClass, !usesAmount);
                prerequisites.EnableInClassList(HiddenClass, !showPrerequisites);
            }
            RefreshDampening();
            Action<SerializedProperty> onDampeningChanged = _ => RefreshDampening();
            amount.TrackPropertyValue(dampenProperty, onDampeningChanged);
            amount.TrackPropertyValue(serializedObject.FindProperty(nameof(ModularAvatarNativeFT.m_moveLipSyncToViseme)), onDampeningChanged);
            amount.TrackPropertyValue(serializedObject.FindProperty(nameof(ModularAvatarNativeFT.m_useAllTrackingKeys)), onDampeningChanged);

            _copyFeedback = root.Q<HelpBox>("copy-feedback");
            var from = root.Q<Button>("copy-from");
            var to = root.Q<Button>("copy-to");
            var unavailable = root.Q<HelpBox>("copy-unavailable");
            from.clicked += () => ConfirmCopy(true);
            to.clicked += () => ConfirmCopy(false);

            (VisualElement Element, SerializedObject Binding)? descriptorTracker = null;
            void UntrackDescriptor()
            {
                if (descriptorTracker is not { } tracker) return;
                descriptorTracker = null;
                tracker.Element.Unbind();
                tracker.Element.RemoveFromHierarchy();
                tracker.Binding.Dispose();
            }
            void UpdateCopyAvailability()
            {
                var available = currentDescriptor != null;
                from.SetEnabled(available);
                to.SetEnabled(available);
                unavailable.EnableInClassList("nft-hidden", available);
            }
            void UpdateDescriptor(bool rebind)
            {
                if (_collectionRoot != root) return;
                if (this == null || target == null)
                {
                    ReleaseInspector();
                    return;
                }
                var descriptor = FindDescriptor();
                var changed = !ReferenceEquals(currentDescriptor, descriptor);
                if (!changed && !rebind)
                {
                    serializedObject.UpdateIfRequiredOrScript();
                    if (_meshList?.viewController is SerializedListController meshes)
                    {
                        meshes.Refresh();
                        if (_meshDetails != null) RefreshSelectedMesh();
                    }
                    RefreshDampening();
                    return;
                }
                currentDescriptor = descriptor;
                UntrackDescriptor();
                if (descriptor != null)
                {
                    // Give each descriptor binding its own element, including across reattachments.
                    var tracker = new VisualElement();
                    tracker.AddToClassList(HiddenClass);
                    root.Add(tracker);
                    var binding = new SerializedObject(descriptor);
                    descriptorTracker = (tracker, binding);
                    tracker.TrackSerializedObjectValue(binding, _ => RefreshDampening());
                }
                UpdateCopyAvailability();
                RefreshDampening();
                if (changed) RefreshCollections();
            }
            UpdateCopyAvailability();
            void OnHierarchyChanged() => UpdateDescriptor(rebind: false);
            root.RegisterCallback<AttachToPanelEvent>(_ =>
            {
                EditorApplication.hierarchyChanged += OnHierarchyChanged;
                UpdateDescriptor(rebind: true);
            });
            root.RegisterCallback<DetachFromPanelEvent>(_ =>
            {
                EditorApplication.hierarchyChanged -= OnHierarchyChanged;
                UntrackDescriptor();
            });
            BindCollections(root);
            return root;
#else
            var root = new VisualElement();
            root.Add(new HelpBox(Text("requires_sdk"), HelpBoxMessageType.Info));
            root.Add(new LanguageSwitcherElement());
            return root;
#endif
        }

#if MA_VRCSDK3_AVATARS_3_10_6_OR_NEWER
        private const string AssetRoot = "Packages/nadena.dev.modular-avatar/Editor/Inspector/NativeFacialTracking/";

        private sealed class NameField : TextField
        {
            private readonly Label _placeholder;

            internal NameField(string? label = null) : base(label)
            {
                _placeholder = new Label("- None -") { pickingMode = PickingMode.Ignore };
                _placeholder.AddToClassList("nft-name-placeholder");
                this.Q(className: inputUssClassName).Add(_placeholder);
                // Delayed fields can have a draft even while their bound value is empty.
                RegisterCallback<InputEvent>(_ => RefreshPlaceholder());
                RefreshPlaceholder();
            }

            public override void SetValueWithoutNotify(string newValue)
            {
                base.SetValueWithoutNotify(newValue);
                RefreshPlaceholder();
            }

            private void RefreshPlaceholder() =>
                _placeholder?.EnableInClassList(HiddenClass, !string.IsNullOrEmpty(text));
        }

        private HelpBox _copyFeedback = null!;
        private ModularAvatarNativeFT Configuration =>
            (ModularAvatarNativeFT)target;

        private void OnEnable() => Undo.undoRedoEvent += RefreshAfterUndo;

        private void OnDisable()
        {
            Undo.undoRedoEvent -= RefreshAfterUndo;
            ReleaseInspector();
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            ReleaseInspector();
        }

        private void ReleaseInspector()
        {
            if (_collectionRoot is not { } root) return;
            // Focus can leave a field synchronously while UI Toolkit detaches its subtree.
            _collectionRoot = null;
            _mappingView = null;
            _focusedMappingRow = null;
            ++_mappingGeneration;
            root.RemoveFromHierarchy();
            root.Unbind();
        }

        private VRCAvatarDescriptor? FindDescriptor() => RuntimeUtil.FindAvatarInParents(Configuration.transform);

        private void ConfirmCopy(bool fromDescriptor)
        {
            var descriptor = FindDescriptor();
            if (descriptor == null) return;

            serializedObject.ApplyModifiedProperties();
            var label = Text(fromDescriptor ? "copy_from" : "copy_to");
            var message = Text(fromDescriptor ? "confirm_from" : "confirm_to");
            if (!EditorUtility.DisplayDialog(label, message, Text("replace"), Text("cancel"))) return;

            CopyConfiguration(fromDescriptor, descriptor, label);
        }

        private void CopyConfiguration(bool fromDescriptor, VRCAvatarDescriptor descriptor, string label)
        {
            Undo.IncrementCurrentGroup();
            var group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName(label);
            UnityEngine.Object destination = fromDescriptor ? Configuration : descriptor;
            if (!fromDescriptor) Undo.RecordObject(destination, label);

            var overLimitInputCount = 0;
            var copied = fromDescriptor
                ? Converter.ImportFromDescriptor(descriptor, Configuration, out var error, undoName: label)
                : Converter.ExportToDescriptor(Configuration, descriptor, out error, out overLimitInputCount);
            if (!copied)
            {
                if (overLimitInputCount > 0)
                    ShowFeedback("copy_behavior_input_limit", overLimitInputCount.ToString());
                else
                    ShowFeedback(fromDescriptor ? "copy_invalid_source_mesh" : "copy_invalid_binding_mesh", error ?? "");
                return;
            }

            if (PrefabUtility.IsPartOfPrefabInstance(destination))
                PrefabUtility.RecordPrefabInstancePropertyModifications(destination);
            EditorUtility.SetDirty(destination);
            Undo.CollapseUndoOperations(group);
            serializedObject.Update();
            RefreshCollections();
            _copyFeedback.EnableInClassList("nft-hidden", true);
        }

        private void ShowFeedback(string suffix, string? context = null)
        {
            _copyFeedback.text = context == null ? Text(suffix) : string.Format(Text(suffix), context);
            _copyFeedback.EnableInClassList("nft-hidden", false);
        }
#endif
    }

#if MA_VRCSDK3_AVATARS_3_10_6_OR_NEWER
    [CustomPropertyDrawer(typeof(EyeGazeOverride))]
    internal sealed class NativeFTEyeGazeDrawer : EnumDrawer<EyeGazeOverride>
    {
        protected override string localizationPrefix => "native_facial_tracking.eye_gaze";
    }

    [CustomPropertyDrawer(typeof(VisemeDampenOverride))]
    internal sealed class NativeFTVisemeDampenDrawer : EnumDrawer<VisemeDampenOverride>
    {
        protected override string localizationPrefix => "native_facial_tracking.viseme_dampen";
    }

    [CustomPropertyDrawer(typeof(BehaviorTarget))]
    internal sealed class NativeFTBehaviorTargetDrawer : EnumDrawer<BehaviorTarget>
    {
        protected override string localizationPrefix => "native_facial_tracking.behavior_target";
    }

    [CustomPropertyDrawer(typeof(BehaviorCombine))]
    internal sealed class NativeFTBehaviorCombineDrawer : EnumDrawer<BehaviorCombine>
    {
        protected override string localizationPrefix => "native_facial_tracking.combine";
    }
#endif
}
