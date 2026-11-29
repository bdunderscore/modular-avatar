#if MA_VRCSDK3_AVATARS

using System;
using System.Collections.Generic;
using System.Linq;
using nadena.dev.modular_avatar.test.Tests;
using nadena.dev.modular_avatar.core;
using nadena.dev.modular_avatar.core.editor;
using nadena.dev.modular_avatar.core.editor.rc;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Animations;

namespace nadena.dev.modular_avatar.test.ReactiveComponent
{
    public class StaticStateTests : TestBase
    {
        [Test]
        public void StaticMaterialSetterDoesNotEmitAnEmptyReactiveBaseLayer()
        {
            var root = CreateRoot("root");
            AddMinimalAvatarComponents(root);
            var controller = TrackObject(new AnimatorController());
            controller.AddLayer("Custom FX");
            var stateMachine = controller.layers[0].stateMachine;
            stateMachine.defaultState = stateMachine.AddState("Idle");
            stateMachine.defaultState.motion = TrackObject(new AnimationClip());
            var descriptor = root.GetComponent<VRC.SDK3.Avatars.Components.VRCAvatarDescriptor>();
            var layers = descriptor.baseAnimationLayers;
            var fxIndex = Array.FindIndex(layers, layer => layer.type ==
                VRC.SDK3.Avatars.Components.VRCAvatarDescriptor.AnimLayerType.FX);
            layers[fxIndex].isDefault = false;
            layers[fxIndex].animatorController = controller;
            descriptor.baseAnimationLayers = layers;
            descriptor.customizeAnimationLayers = true;

            var target = TrackObject(GameObject.CreatePrimitive(PrimitiveType.Cube));
            target.transform.SetParent(root.transform);
            var setter = root.AddComponent<ModularAvatarMaterialSetter>();
            setter.Objects.Add(new MaterialSwitchObject
            {
                Object = new AvatarObjectReference(target),
                MaterialIndex = 0,
                Material = target.GetComponent<Renderer>().sharedMaterial
            });

            AvatarProcessor.ProcessAvatar(root);

            var fx = (AnimatorController)FindFxController(root).animatorController;
            Assert.That(fx.layers.Select(layer => layer.name), Does.Not.Contain(VRChatBlendTreeBackend.BaseLayerName));
            Assert.That(fx.parameters.Select(parameter => parameter.name), Does.Not.Contain(UnityBlendTreeBackend.ALWAYS_ONE));
        }

        [Test]
        public void DisablesStaticStateForActiveComponents()
        {
            var prefab = CreatePrefab("RCDisablesActiveComponentStaticStates.prefab");
            
            AvatarProcessor.ProcessAvatar(prefab);
    
            AssertStaticState(prefab, "AudioSource", typeof(AudioSource), false, true);
            AssertStaticState(prefab, "ParentConstraint", typeof(ParentConstraint), true, null);
            AssertStaticState(prefab, "InitiallyDisabled", typeof(AudioSource), false, false);
        }
    
        [Test]
        public void ConstantToggleStillCapturesControlledAudioSource()
        {
            var root = CreateRoot("root");
            AddMinimalAvatarComponents(root);
            var target = CreateChild(root, "Target");
            target.AddComponent<AudioSource>().enabled = true;
            var toggle = root.AddComponent<ModularAvatarObjectToggle>();
            toggle.Objects.Add(new ToggledObject
            {
                Object = new AvatarObjectReference(target),
                Active = false
            });
    
            AvatarProcessor.ProcessAvatar(root);
    
            AssertStaticState(root, "Target", typeof(AudioSource), false, true);
        }
    
        [Test]
        public void DoesntTouchNonToggled()
        {
            var prefab = CreatePrefab("RCDisablesActiveComponentStaticStates.prefab");
            
            AvatarProcessor.ProcessAvatar(prefab);
    
            var fx = FindFxController(prefab);
            var fxc = (AnimatorController)fx.animatorController;
            var rootMotion = BaseLayer(fxc).stateMachine.defaultState.motion;
    
            foreach (var clip in CollectClips(rootMotion))
            foreach (var key in AnimationUtility.GetCurveBindings(clip))
            {
                Assert.IsFalse(key.path.StartsWith("Uncontrolled"));
            }
            
            foreach (var b in prefab.transform.Find("Uncontrolled").GetComponentsInChildren<Behaviour>())
            {
                Assert.IsTrue(b.enabled);
            }
        }
    
        [Test]
        public void TracksChildComponents()
        {
            var prefab = CreatePrefab("RCDisablesActiveComponentStaticStates.prefab");
            
            AvatarProcessor.ProcessAvatar(prefab);
    
            AssertStaticState(prefab, "Parent/Child", typeof(AudioSource), false, true);
        }
    
        private void AssertStaticState(GameObject prefab, string name, Type componentType, bool staticState, bool? animState)
        {
            var child = prefab.transform.Find(name);
            
            var component = (Behaviour) child.GetComponent(componentType);
            
            Assert.AreEqual(staticState, component.enabled, "static state for " + name + " should be " + staticState + " but is " + component.enabled);
    
            var fx = FindFxController(prefab);
            var fxc = (AnimatorController)fx.animatorController;
            var baseLayers = fxc.layers.Where(layer => layer.name == VRChatBlendTreeBackend.BaseLayerName).ToList();
            Assert.AreEqual(1, baseLayers.Count, "FX must contain exactly one generated RC base layer.");
            Assert.IsNotNull(baseLayers[0].stateMachine.defaultState.motion);
            var rootMotion = BaseLayer(fxc).stateMachine.defaultState.motion;
    
            var binding = EditorCurveBinding.FloatCurve(name, componentType, "m_Enabled");
            var curve = CollectClips(rootMotion)
                .Select(c => AnimationUtility.GetEditorCurve(c, binding))
                .FirstOrDefault(c => c != null);
    
            Assert.AreEqual(animState == null, curve == null);
            if (animState == null) return;
    
            var value = curve.keys[0].value;
    
            Assert.AreEqual(animState, value > 0.5f);
        }
    
        private AnimatorControllerLayer BaseLayer(AnimatorController ac)
        {
            return ac.layers.First(l => l.name == VRChatBlendTreeBackend.BaseLayerName);
        }
    
        private static IEnumerable<AnimationClip> CollectClips(Motion motion)
        {
            if (motion is AnimationClip clip)
            {
                yield return clip;
            }
            else if (motion is BlendTree bt)
            {
                foreach (var child in bt.children)
                foreach (var c in CollectClips(child.motion))
                    yield return c;
            }
        }
    }
}

#endif