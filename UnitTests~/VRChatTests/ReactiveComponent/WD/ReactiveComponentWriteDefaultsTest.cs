#if MA_VRCSDK3_AVATARS

using System;
using System.Collections;
using System.Linq;
using nadena.dev.modular_avatar.core.editor;
using nadena.dev.modular_avatar.core.editor.rc;
using NUnit.Framework;
using UnityEditor.Animations;
using UnityEngine;
using VRC.SDK3.Avatars.Components;

namespace nadena.dev.modular_avatar.test.Tests
{
    public class ReactiveComponentWriteDefaultsTest : TestBase
    {
        [Test]
        public void RCObjectWriteDefaults([Values("rc_wd_on.controller", "rc_wd_off.controller")] string controllerPath)
        {
            var root = CreatePrefab("rc_wd.prefab");
            var avDesc = root.GetComponent<VRCAvatarDescriptor>();
            var controller = LoadAsset<AnimatorController>(controllerPath);
            
            var baseLayers = avDesc.baseAnimationLayers;
            for (int i = 0; i < baseLayers.Length; i++)
            {
                baseLayers[i].animatorController = controller;
                baseLayers[i].isDefault = false;
            }
            avDesc.baseAnimationLayers = baseLayers;
            avDesc.customizeAnimationLayers = true;
    
            AvatarProcessor.ProcessAvatar(root);
    
            var baseLayer = findFxLayer(root, VRChatBlendTreeBackend.BaseLayerName);
            var fx = (AnimatorController) FindFxController(root).animatorController;
            var applyLayer = fx.layers.FirstOrDefault(layer => layer.name == VRChatBlendTreeBackend.ApplyLayerName);
            var effectLayers = fx.layers
                .Where(layer => layer.name.StartsWith(UnityBlendTreeBackend.EffectLayerPrefix, StringComparison.Ordinal))
                .ToList();

            Assert.IsNotEmpty(effectLayers);
            Assert.That(effectLayers.SelectMany(layer => layer.stateMachine.states)
                .All(state => state.state.writeDefaultValues == (controllerPath == "rc_wd_on.controller")));
            Assert.IsTrue(baseLayer.stateMachine.defaultState.writeDefaultValues);
            if (applyLayer != null)
            {
                Assert.IsTrue(applyLayer.stateMachine.defaultState.writeDefaultValues);
            }
        }
    }
}

#endif