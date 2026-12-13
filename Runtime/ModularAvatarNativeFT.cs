#nullable enable

using System;
using System.Collections.Generic;
using UnityEngine;

namespace nadena.dev.modular_avatar.core
{
#if MA_VRCSDK3_AVATARS_3_10_6_OR_NEWER
    [AddComponentMenu("Modular Avatar/MA Native Facial Tracking")]
#else
    [AddComponentMenu("")]
#endif
    [HelpURL("https://modular-avatar.nadena.dev/docs/reference/native-ft?lang=auto")]
    public sealed class ModularAvatarNativeFT : AvatarTagComponent, IHaveObjReferences
    {
        public enum EyeGazeOverride { Unset = 0, FaceTracking = 1, Both = 2 }
        public enum VisemeDampenOverride { Unset = 0, None = 1, DampenVisemes = 2, DampenTracking = 3 }
        public enum BehaviorTarget
        {
            ForwardToAnimator = 0, ApplyBlendSetWeight = 1, ApplyToBlendshape = 2,
            LimitBlendshapeMax = 3, LimitBlendshapeMin = 4
        }
        public enum BehaviorCombine { Max = 0, Min = 1, Add = 2, Multiply = 3, Custom = 4 }

        [Serializable]
        public sealed class BlendshapeSet
        {
            [SerializeField] internal string m_name = "";
            public string Name
            {
                get => m_name;
                set => m_name = value;
            }

            [SerializeField, Range(0, 1)] internal float m_defaultWeight = 1;
            public float DefaultWeight
            {
                get => m_defaultWeight;
                set => m_defaultWeight = value;
            }

            [SerializeField] internal List<BlendshapeMapping?> m_mappings = new();
            public List<BlendshapeMapping?> Mappings
            {
                get => m_mappings ??= new();
                set => m_mappings = value ?? new();
            }
        }

        [Serializable]
        public sealed class BlendshapeMapping
        {
            [SerializeField] internal string m_inputName = "";
            public string InputName
            {
                get => m_inputName;
                set => m_inputName = value;
            }

            [SerializeField] internal string m_blendshapeName = "";
            public string BlendshapeName
            {
                get => m_blendshapeName;
                set => m_blendshapeName = value;
            }

            [SerializeField, Range(0, 10)] internal float m_multiplier = 1;
            public float Multiplier
            {
                get => m_multiplier;
                set => m_multiplier = value;
            }
        }

        [Serializable]
        public sealed class ParameterBehavior
        {
            [SerializeField] internal BehaviorTarget m_target;
            public BehaviorTarget Target
            {
                get => m_target;
                set => m_target = value;
            }

            [SerializeField] internal string m_animatorParameter = "";
            public string AnimatorParameter
            {
                get => m_animatorParameter;
                set => m_animatorParameter = value;
            }

            internal bool HasAnimatorOutput =>
                Target == BehaviorTarget.ForwardToAnimator && !string.IsNullOrWhiteSpace(AnimatorParameter);

            internal ParameterBehavior WithAnimatorParameter(string name)
            {
                var behavior = (ParameterBehavior)MemberwiseClone();
                behavior.AnimatorParameter = name;
                return behavior;
            }

            [SerializeField] internal string m_targetBlendshapeSet = "";
            public string TargetBlendshapeSet
            {
                get => m_targetBlendshapeSet;
                set => m_targetBlendshapeSet = value;
            }

            [SerializeField] internal string m_targetBlendshape = "";
            public string TargetBlendshape
            {
                get => m_targetBlendshape;
                set => m_targetBlendshape = value;
            }

            [SerializeField] internal string m_weightBlendshapeSet = "";
            public string WeightBlendshapeSet
            {
                get => m_weightBlendshapeSet;
                set => m_weightBlendshapeSet = value;
            }

            [SerializeField] internal BehaviorCombine m_combine;
            public BehaviorCombine Combine
            {
                get => m_combine;
                set => m_combine = value;
            }

            [SerializeReference] internal List<BehaviorInput?> m_inputs = new();
            public List<BehaviorInput?> Inputs
            {
                get => m_inputs ??= new();
                set => m_inputs = value ?? new();
            }

            [SerializeField] internal string m_expression = "";
            public string Expression
            {
                get => m_expression;
                set => m_expression = value;
            }
        }

        [Serializable]
        public sealed class BehaviorInput
        {
            [SerializeField] internal string m_inputName = "";
            public string InputName
            {
                get => m_inputName;
                set => m_inputName = value;
            }

            [SerializeField] internal bool m_invert;
            public bool Invert
            {
                get => m_invert;
                set => m_invert = value;
            }
        }

        [SerializeField] internal bool m_moveLipSyncToViseme;
        public bool MoveLipSyncToViseme
        {
            get => m_moveLipSyncToViseme;
            set => m_moveLipSyncToViseme = value;
        }

        [SerializeField] internal EyeGazeOverride m_eyeGaze;
        public EyeGazeOverride EyeGaze
        {
            get => m_eyeGaze;
            set => m_eyeGaze = value;
        }

        [SerializeField] internal bool m_useAllTrackingKeys;
        public bool UseAllTrackingKeys
        {
            get => m_useAllTrackingKeys;
            set => m_useAllTrackingKeys = value;
        }

        [SerializeField] internal VisemeDampenOverride m_visemeDampen;
        public VisemeDampenOverride VisemeDampen
        {
            get => m_visemeDampen;
            set => m_visemeDampen = value;
        }

        [SerializeField, Range(0, 1)] internal float m_visemeDampenAmount;
        public float VisemeDampenAmount
        {
            get => m_visemeDampenAmount;
            set => m_visemeDampenAmount = value;
        }

        [SerializeField] internal bool m_clearBaseConfiguration;
        public bool ClearBaseConfiguration
        {
            get => m_clearBaseConfiguration;
            set => m_clearBaseConfiguration = value;
        }

        [SerializeField] internal List<AvatarObjectReference?> m_faceTrackingMeshes = new();
        public List<AvatarObjectReference?> FaceTrackingMeshes
        {
            get => m_faceTrackingMeshes ??= new();
            set => m_faceTrackingMeshes = value ?? new();
        }

        [SerializeReference] internal List<BlendshapeSet?> m_blendshapeSets = new();
        public List<BlendshapeSet?> BlendshapeSets
        {
            get => m_blendshapeSets ??= new();
            set => m_blendshapeSets = value ?? new();
        }

        [SerializeReference] internal List<ParameterBehavior?> m_parameterBehaviors = new();
        public List<ParameterBehavior?> ParameterBehaviors
        {
            get => m_parameterBehaviors ??= new();
            set => m_parameterBehaviors = value ?? new();
        }

        protected override void OnValidate()
        {
            var references = m_faceTrackingMeshes;
            if (references != null)
            {
                var retained = 0;
                for (var i = 0; i < references.Count; i++)
                {
                    var reference = references[i];
                    if (reference != null)
                    {
                        // Distinct reference objects can target the same mesh; keep the first occurrence of each object.
                        var previous = 0;
                        while (previous < retained && !ReferenceEquals(references[previous], reference)) previous++;
                        if (previous < retained) continue;
                    }

                    if (retained != i) references[retained] = reference;
                    retained++;
                }

                if (retained < references.Count) references.RemoveRange(retained, references.Count - retained);
            }

            base.OnValidate();
        }

        public override void ResolveReferences()
        {
            foreach (var reference in FaceTrackingMeshes)
            {
                reference?.Get(this);
            }
        }

        public IEnumerable<AvatarObjectReference> GetObjectReferences()
        {
            foreach (var reference in FaceTrackingMeshes)
            {
                if (reference != null) yield return reference;
            }
        }
    }
}
