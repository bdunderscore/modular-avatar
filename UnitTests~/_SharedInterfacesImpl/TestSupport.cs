#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using nadena.dev.ndmf;
using nadena.dev.ndmf.platform;
using nadena.dev.ndmf.ui;
using NUnit.Framework;
using nadena.dev.modular_avatar.test.SharedInterfaces;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

#if MA_VRCSDK3_AVATARS
using System.Linq;
using nadena.dev.modular_avatar.core.editor.rc;
using VRC.SDK3.Avatars.Components;
#endif

namespace nadena.dev.modular_avatar.test.SharedInterfacesImpl
{
    public class TestSupport : ITestSupport
    {
        #if MA_VRCSDK3_AVATARS
        private const string MinimalAvatarGuid = "60d3416d1f6af4a47bf9056aefc38333";
        #else
        private const string MinimalAvatarGuid = "1f16ff0330cb5d84b96216a6ca6c5eed";
        #endif
        private static Dictionary<System.Type, string>? _scriptToDirectory = null;
    
        private Dictionary<Type, string> ScriptToDirectory
        {
            get
            {
                if (_scriptToDirectory != null) return _scriptToDirectory;
                
                var scriptToDirectory = new Dictionary<Type, string>();
                foreach (var guid in AssetDatabase.FindAssets("t:MonoScript", new string[] {"Packages/nadena.dev.modular-avatar/UnitTests"}))
                {
                    var path = AssetDatabase.GUIDToAssetPath(guid);
                    var script = AssetDatabase.LoadAssetAtPath<MonoScript>(path);
                    var type = script != null ? script.GetClass() : null;
                    var directory = Path.GetDirectoryName(path);
                    if (type == null || directory == null) continue;

                    if (scriptToDirectory.TryGetValue(type, out var existingDirectory))
                    {
                        if (!string.Equals(existingDirectory, directory, StringComparison.Ordinal))
                        {
                            throw new InvalidOperationException(
                                $"Test script type '{type.FullName}' is defined in multiple directories: " +
                                $"'{existingDirectory}' and '{directory}'.");
                        }
                    }
                    else
                    {
                        scriptToDirectory.Add(type, directory);
                    }
                }
    
                return _scriptToDirectory = scriptToDirectory;
            }
        }
        
        private TestSupport()
        {
        }
    
        [InitializeOnLoadMethod]
        static void Init()
        {
            ITestSupport.Instance = new TestSupport();
        }
    
        public void Setup()
        {
            ErrorReport.Clear();
            ErrorReportWindow.DISABLE_WINDOW = true;
        }
    
        public void Teardown()
        {
            ErrorReportWindow.DISABLE_WINDOW = false;
        }
    
        public bool ForceLegacyConstraintSmoothing { get; set; }

        public void ProcessAvatar(GameObject gameObject)
        {
            using var scope = new OverrideTemporaryDirectoryScope(null);
    #if MA_VRCSDK3_AVATARS
            var platform = WellKnownPlatforms.VRChatAvatar30;
            VRChatBlendTreeBackend.WithLegacyConstraintSmoothing(ForceLegacyConstraintSmoothing,
                () => AvatarProcessor.ProcessAvatar(gameObject, PlatformRegistry.PlatformProviders[platform]));
    #else
            var platform = WellKnownPlatforms.Generic;
            AvatarProcessor.ProcessAvatar(gameObject, PlatformRegistry.PlatformProviders[platform]);
    #endif
        }
    
        public T LoadAsset<T>(Type relativeType, string relPath) where T : Object
        {
            var root = ScriptToDirectory.GetValueOrDefault(relativeType) ??
                       throw new Exception("Couldn't determine directory for type " + relativeType);
            root += "/";
            
            var path = root + relPath;
    
            var obj = AssetDatabase.LoadAssetAtPath<T>(path);
            Assert.NotNull(obj, "Missing test asset {0}", path);
    
            return obj;
        }
    
        public GameObject CreateTestAvatar(string name)
        {
            var path = AssetDatabase.GUIDToAssetPath(MinimalAvatarGuid);
            var go = GameObject.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path));
    
            return go;
        }
    
        #if MA_VRCSDK3_AVATARS
        public void ActivateFX(GameObject avatar)
        {
            var avDesc = avatar.GetComponent<VRCAvatarDescriptor>();
            var animator = avatar.GetComponent<Animator>();
    
            animator.runtimeAnimatorController = avDesc.baseAnimationLayers
                .First(l => l.type == VRCAvatarDescriptor.AnimLayerType.FX)
                .animatorController;
        }
        #else
        public void ActivateFX(GameObject avatar) => Assert.Ignore( "FX layer animation not supported without the VRChat SDK");
        #endif
    }
}