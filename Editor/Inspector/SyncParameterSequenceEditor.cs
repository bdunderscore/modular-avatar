#if MA_VRCSDK3_AVATARS

using System.Linq;
using UnityEditor;
#if MA_VRCSDK3_AVATARS_3_11_0_BETA_1_OR_NEWER
using UnityEngine;
#endif
using static nadena.dev.modular_avatar.core.editor.Localization;

namespace nadena.dev.modular_avatar.core.editor
{
#if MA_VRCSDK3_AVATARS_3_11_0_BETA_1_OR_NEWER
    [CustomEditor(typeof(ModularAvatarSyncParameterSequence))]
    [CanEditMultipleObjects]
    public class SyncParameterSequenceEditor : MAEditorBase
    {
        protected override void OnInnerInspectorGUI()
        {
            EditorGUILayout.HelpBox(S("sync-param-sequence.obsolete"), MessageType.Info);
            var removeLabel = S("sync-param-sequence.remove");
            if (GUILayout.Button(removeLabel)) {
                foreach (var component in this.targets.OfType<Component>())
                {
                    Undo.DestroyObjectImmediate(component);
                }                
                Undo.SetCurrentGroupName(removeLabel);
                GUIUtility.ExitGUI();
                return;
            }

            ShowLanguageUI();
            return;
            
        }
    }
#else
    [CustomEditor(typeof(ModularAvatarSyncParameterSequence))]
    [CanEditMultipleObjects]
    public class SyncParameterSequenceEditor : MAEditorBase
    {
        private SerializedProperty _p_platform;

        private void OnEnable()
        {
            _p_platform = serializedObject.FindProperty(nameof(ModularAvatarSyncParameterSequence.PrimaryPlatform));
        }

        protected override void OnInnerInspectorGUI()
        {
            serializedObject.Update();

            EditorGUI.BeginChangeCheck();
            EditorGUILayout.PropertyField(_p_platform, G("sync-param-sequence.platform"));
            if (EditorGUI.EndChangeCheck())
            {
                serializedObject.ApplyModifiedProperties();
            }

            ShowLanguageUI();
        }
    }
#endif
}

#endif