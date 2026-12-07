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
using Object = UnityEngine.Object;

namespace nadena.dev.modular_avatar.test.Tests
{
    public partial class NativeFacialTrackingInspectorTests
    {
        [UnityTest]
        public IEnumerator BehaviorInputListStopsAddingAtThirtyTwoAndAllowsRemoval()
        {
            var avatar = CreateAvatar(out _);
            var binding = avatar.AddComponent<ModularAvatarNativeFT>();
            var behavior = Behavior("Forward", BehaviorTarget.ForwardToAnimator);
            behavior.Inputs.AddRange(NativeFacialTrackingConfigurationConverter.BehaviorInputNames.Take(31)
                .Select(key => new BehaviorInput { InputName = key }));
            binding.ParameterBehaviors.Add(behavior);
            var editor = Editor.CreateEditor(binding);
            var window = EditorWindow.GetWindow<MappingInspectorTestWindow>();
            window.position = new Rect(0, 0, 640, 800);
            try
            {
                var inspector = new InspectorElement(editor);
                MountInspector(window, editor, inspector);
                yield return null;
                var inputs = CollectionList(inspector, "behavior-inputs");
                var add = inputs.Q<Button>(BaseListView.footerAddButtonName);
                Assert.That(add.enabledInHierarchy, Is.True);
                inputs.viewController.AddItems(2);
                Assert.That(binding.ParameterBehaviors[0]!.Inputs, Has.Count.EqualTo(32));
                Assert.That(add.enabledInHierarchy, Is.False);

                InvokeAdd(inputs);
                Assert.That(binding.ParameterBehaviors[0]!.Inputs, Has.Count.EqualTo(32));
                InvokeRemove(inputs, 31);
                Assert.That(binding.ParameterBehaviors[0]!.Inputs, Has.Count.EqualTo(31));
                Assert.That(add.enabledInHierarchy, Is.True);
            }
            finally
            {
                window.Close();
                Undo.ClearUndo(binding);
                Object.DestroyImmediate(editor);
            }
        }
    }
}
#endif
