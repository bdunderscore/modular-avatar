#if MA_VRCSDK3_AVATARS_3_10_6_OR_NEWER
#nullable enable

using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using VRC.SDK3.Avatars.Components;
using static nadena.dev.modular_avatar.core.ModularAvatarNativeFT;

namespace nadena.dev.modular_avatar.test.Tests
{
    public abstract class NativeFTTestBase : TestBase
    {
        protected GameObject CreateAvatar(out VRCAvatarDescriptor descriptor)
        {
            var root = CreateRoot("Avatar");
            AddMinimalAvatarComponents(root);
            descriptor = root.GetComponent<VRCAvatarDescriptor>();
            return root;
        }

        protected SkinnedMeshRenderer AddRenderer(GameObject parent, string name, params string[] blendshapes)
        {
            var renderer = CreateChild(parent, name).AddComponent<SkinnedMeshRenderer>();
            var mesh = TrackObject(new Mesh());
            mesh.vertices = new[] { Vector3.zero, Vector3.right, Vector3.up };
            mesh.triangles = new[] { 0, 1, 2 };
            foreach (var blendshape in blendshapes)
                mesh.AddBlendShapeFrame(blendshape, 100, new Vector3[3], new Vector3[3], new Vector3[3]);
            renderer.sharedMesh = mesh;
            return renderer;
        }

        protected static BlendshapeSet Set(string name) => new() { Name = name };

        protected static BlendshapeSet SetWithJaw(string name, string blendshape) => new()
        {
            Name = name,
            Mappings = new List<BlendshapeMapping?>
            {
                new() { InputName = "JawOpen", BlendshapeName = blendshape, Multiplier = 1 },
            },
        };

        protected static VRCAvatarDescriptor.FaceTrackingBlendshapesSet NativeSet(string name) => new() { setName = name };

        protected static ParameterBehavior Behavior(string output, BehaviorTarget target, string targetSet = "", string targetBlendshape = "",
            string weightSet = "", string expression = "") => new()
        {
            Target = target,
            AnimatorParameter = output,
            TargetBlendshapeSet = targetSet,
            TargetBlendshape = targetBlendshape,
            WeightBlendshapeSet = weightSet,
            Expression = expression,
        };

        protected static VRCAvatarDescriptor.FaceTrackingParameterBehavior NativeBehavior(string output) => new()
        {
            targetMode = VRCAvatarDescriptor.ParameterBehaviorTargetMode.ForwardToAnimator,
            outputParameterName = output,
        };

        protected static string StableRowsPrefabPath(string name)
        {
            const string folder = "Assets/ZZZ_Temp";
            if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder("Assets", "ZZZ_Temp");
            return AssetDatabase.GenerateUniqueAssetPath($"{folder}/NativeFT{name}.prefab");
        }
    }
}
#endif
