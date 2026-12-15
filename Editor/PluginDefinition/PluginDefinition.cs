#region

using System;
using nadena.dev.modular_avatar.animation;
using nadena.dev.modular_avatar.core.editor.plugin;
using nadena.dev.modular_avatar.editor.ErrorReporting;
using nadena.dev.ndmf;
using nadena.dev.ndmf.animator;
using nadena.dev.ndmf.fluent;
using nadena.dev.ndmf.util;
using UnityEngine;
using Object = UnityEngine.Object;

#if MA_VRCSDK3_AVATARS && !MA_VRCSDK3_AVATARS_3_11_0_BETA_1_OR_NEWER
using nadena.dev.modular_avatar.core.editor.SyncParameterSequence;
#endif

#endregion

[assembly: ExportsPlugin(
    typeof(PluginDefinition)
)]
[assembly: ExportsPlugin(
    typeof(LateTransformPluginDefinition)
)]

namespace nadena.dev.modular_avatar.core.editor.plugin
{
    [RunsOnAllPlatforms]
    class PluginDefinition : Plugin<PluginDefinition>
    {
        public override string QualifiedName => "nadena.dev.modular-avatar";
        public override string DisplayName => "Modular Avatar";
        public override Texture2D LogoTexture => LogoDisplay.LOGO_ASSET;

        // 00a0e9
        public override Color? ThemeColor => new Color(0x00 / 255f, 0xa0 / 255f, 0xe9 / 255f, 1);

        protected override void OnUnhandledException(Exception e)
        {
            BuildReport.LogException(e);
        }

        protected override void Configure()
        {
            Sequence seq = InPhase(BuildPhase.Resolving);
            seq.Run(PlatformFilterPass.Instance);
            seq.Run(ResolveObjectReferences.Instance);

            // Protect against accidental destructive edits by cloning the input controllers ASAP
            seq.WithRequiredExtension(typeof(AnimatorServicesContext), s =>
            {
                s.Run("Clone animators", ctx =>
                {
                    ctx.ActivateExtensionContextRecursive<VirtualControllerContext>();
                });
            });

            seq = InPhase(BuildPhase.Transforming);
            seq.Run("Validate configuration",
                context => ComponentValidation.ValidateAll(context.AvatarRootObject));
            seq.WithRequiredExtension(typeof(ModularAvatarContext), _s1 =>
            {
                seq.Run(ClearEditorOnlyTags.Instance);
                seq.Run(VRChatSettingsPass.Instance);
                seq.Run(MeshSettingsPluginPass.Instance);
                seq.Run(ScaleAdjusterPass.Instance).PreviewingWith(new ScaleAdjusterPreview());

#if MA_VRCSDK3_AVATARS
				seq.Run(VRChatGlobalColliderPass.Instance);
				seq.Run(RenameCollisionTagsPass.Instance);
#endif

                seq.WithRequiredExtension(typeof(AnimatorServicesContext), _s2 =>
                {
#if MA_VRCSDK3_AVATARS
                    seq.Run(FixupAbsolutePlayAudioPass.Instance);
                    seq.Run(MMDRelayEarlyPass.Instance);
                    seq.Run(RenameParametersPluginPass.Instance);
#if MA_VRCSDK3_AVATARS_3_10_6_OR_NEWER
                    seq.Run(NativeFacialTrackingConfigurationPass.Instance);
#endif
                    seq.Run(ParameterAssignerPass.Instance);
                    seq.Run(RemoveLayerPass.Instance);
#endif
                    seq.WithRequiredExtension(typeof(InjectROBaseLayer), _s2a =>
                    {
#if MA_VRCSDK3_AVATARS
                        seq.Run(MergeBlendTreePass.Instance);
                        seq.Run(MergeAnimatorPluginPass.Instance);
                        seq.Run(ApplyAnimatorDefaultValuesPass.Instance);
#endif
                        seq.WithRequiredExtension(typeof(ReadablePropertyExtension), _s3 =>
                        {
                            seq.Run("Reactive Components", ctx => new ReactiveObjectPassV2(ctx).Execute())
                                .PreviewingWith(new MeshDeleterPreview(), new ShapeChangerPreview(),
                                    new ObjectSwitcherPreview(), new MaterialSetterPreview(),
                                    new ReactiveMovePreview());
                        });
                    });
#if MA_VRCSDK3_AVATARS
                    seq.Run(FixupHeadChopRootBone.Instance);

                    // TODO: We currently run this above MergeArmaturePlugin, because Merge Armature might destroy
                    // game objects which contain Menu Installers. It'd probably be better however to teach Merge Armature
                    // to retain those objects? maybe?
                    seq.Run(MenuInstallPluginPass.Instance);
#endif
                    seq.Run(CycleCheckPass.Instance);
                    // This resolves targets before Merge Armature moves them around
                    seq.Run(BoneProxyPluginPrepass.Instance);
                    seq.Run(MergeArmaturePluginPass.Instance);
                    seq.Run(BoneProxyPluginPass.Instance);
                    seq.Run(MoveToPluginPass.Instance);

#if MA_VRCSDK3_AVATARS
                    seq.Run(VisibleHeadAccessoryPluginPass.Instance);
#endif

                    seq.OnPlatforms(new[] { WellKnownPlatforms.VRChatAvatar30 }, _seq =>
                    {
                        seq.Run("World Fixed Object",
                            ctx => new WorldFixedObjectProcessor().Process(ctx)
                        );
                    });
                    seq.Run(WorldScaleObjectPass.Instance);


                    seq.Run(ReplaceObjectPluginPass.Instance);

#if MA_VRCSDK3_AVATARS_3_10_6_OR_NEWER
                    seq.Run(NativeFacialTrackingMeshDedupPass.Instance);
#endif

#if MA_VRCSDK3_AVATARS
                    seq.Run(BlendshapeSyncAnimationPluginPass.Instance).PreviewingWith(new BlendshapeSyncPreview());
                    seq.Run(ConstraintConverterPass.Instance);
#endif

                    seq.Run("Prune empty animator layers",
                        ctx => { ctx.Extension<AnimatorServicesContext>().RemoveEmptyLayers(); });
                    seq.Run("Harmonize animator parameter types",
                        ctx => { ctx.Extension<AnimatorServicesContext>().HarmonizeParameterTypes(); });

#if MA_VRCSDK3_AVATARS
                    seq.Run(MMDRelayPass.Instance);
#endif
                });
#if MA_VRCSDK3_AVATARS
                seq.Run(PhysbonesBlockerPluginPass.Instance);
                seq.OnPlatforms(new[] { WellKnownPlatforms.VRChatAvatar30 }, _seq =>
                {
                    seq.Run("Fixup Expressions Menu", ctx =>
                    {
                        var maContext = ctx.Extension<ModularAvatarContext>().BuildContext;
                        FixupExpressionsMenuPass.FixupExpressionsMenu(maContext);
                    });
                });
#endif
#if MA_VRCSDK3_AVATARS && !MA_VRCSDK3_AVATARS_3_11_0_BETA_1_OR_NEWER
                seq.Run(SyncParameterSequencePass.Instance);
#endif
                seq.Run(RemoveVertexColorPass.Instance).PreviewingWith(new RemoveVertexColorPreview());
                seq.Run(RebindHumanoidAvatarPass.Instance);
#if MA_VRCSDK3_AVATARS
                seq.Run(PruneParametersPass.Instance);
#endif
            });

            InPhase(BuildPhase.Optimizing)
                .WithRequiredExtension(typeof(ModularAvatarContext),
                    s => s.Run(GCGameObjectsPluginPass.Instance));
        }
    }

    /// <summary>
    ///     Stages executed late in the transform process. These may shift the avatar in ways not reflected in the preview
    ///     system, so we execute them after e.g. TTT.
    ///     See https://github.com/bdunderscore/modular-avatar/issues/1944
    /// </summary>
    [RunsOnAllPlatforms]
    internal class LateTransformPluginDefinition : Plugin<LateTransformPluginDefinition>
    {
        public override string QualifiedName => "nadena.dev.modular-avatar.late-transform-stages";
        public override string DisplayName => "Modular Avatar";

        protected override void Configure()
        {
            InPhase(BuildPhase.Transforming)
                .WithRequiredExtension(typeof(ModularAvatarContext),
                    s =>
                    {
                        s.AfterPlugin(PluginDefinition.Instance.QualifiedName)
                            .AfterPlugin("net.rs64.tex-trans-tool")
                            .AfterPlugin("wataameya.marshmallow_PB.ndmf")
                            .Run(FloorAdjusterPass.Instance)
                            .Then.Run("Purge ModularAvatar components", ctx =>
                            {
                                foreach (var component in ctx.AvatarRootTransform
                                             .GetComponentsInChildren<AvatarTagComponent>(true))
                                {
                                    Object.DestroyImmediate(component);
                                }

                                foreach (var component in ctx.AvatarRootTransform
                                             .GetComponentsInChildren<MAMoveIndependently>(true))
                                {
                                    Object.DestroyImmediate(component);
                                }
                            })
                            .Then.Run("Rebind humanoid avatar (again)", ctx => new RebindHumanoidAvatar(ctx).Process());
                    });
        }
    }
    
    /// <summary>
    /// This plugin runs very early in order to resolve all AvatarObjectReferences to their
    /// referent before any other plugins perform heirarchy manipulations.
    /// </summary>
    internal class ResolveObjectReferences : Pass<ResolveObjectReferences>
    {
        protected override void Execute(ndmf.BuildContext context)
        {
            foreach (var obj in context.AvatarRootObject.GetComponentsInChildren<AvatarTagComponent>(true))
            {
                obj.ResolveReferences();
            }
        }
    }

    abstract class MAPass<T> : Pass<T> where T : Pass<T>, new()
    {
        protected BuildContext MAContext(ndmf.BuildContext context)
        {
            return context.Extension<ModularAvatarContext>().BuildContext;
        }
    }

    class ClearEditorOnlyTags : MAPass<ClearEditorOnlyTags>
    {
        protected override void Execute(ndmf.BuildContext context)
        {
            Traverse(context.AvatarRootTransform);
        }

        void Traverse(Transform obj)
        {
            // EditorOnly objects can be used for multiple purposes - users might want a camera rig to be available in
            // play mode, for example. For now, we'll prune MA components from EditorOnly objects, but otherwise leave
            // them in place when in play mode.

            if (obj.CompareTag("EditorOnly"))
            {
                foreach (var component in obj.GetComponentsInChildren<AvatarTagComponent>(true))
                {
                    Object.DestroyImmediate(component);
                }
            }
            else
            {
                foreach (Transform transform in obj)
                {
                    Traverse(transform);
                }
            }
        }
    }

    class MeshSettingsPluginPass : MAPass<MeshSettingsPluginPass>
    {
        protected override void Execute(ndmf.BuildContext context)
        {
            new MeshSettingsPass(MAContext(context)).OnPreprocessAvatar();
        }
    }

#if MA_VRCSDK3_AVATARS
    class RenameParametersPluginPass : MAPass<RenameParametersPluginPass>
    {
        protected override void Execute(ndmf.BuildContext context)
        {
            new RenameParametersHook().OnPreprocessAvatar(context.AvatarRootObject, MAContext(context));
        }
    }

    [RunsOnPlatforms(WellKnownPlatforms.VRChatAvatar30)]
    class MergeAnimatorPluginPass : MAPass<MergeAnimatorPluginPass>
    {
        protected override void Execute(ndmf.BuildContext context)
        {
            new MergeAnimatorProcessor().OnPreprocessAvatar(context.AvatarRootObject, MAContext(context));
        }
    }

    [RunsOnPlatforms(WellKnownPlatforms.VRChatAvatar30)]
    class MenuInstallPluginPass : MAPass<MenuInstallPluginPass>
    {
        protected override void Execute(ndmf.BuildContext context)
        {
            new MenuInstallHook().OnPreprocessAvatar(context.AvatarRootObject, MAContext(context));
        }
    }
#endif

    class MergeArmaturePluginPass : MAPass<MergeArmaturePluginPass>
    {
        protected override void Execute(ndmf.BuildContext context)
        {
            new MergeArmatureHook().OnPreprocessAvatar(context, context.AvatarRootObject);
        }
    }

#if MA_VRCSDK3_AVATARS
    [RunsOnPlatforms(WellKnownPlatforms.VRChatAvatar30)]
    class VisibleHeadAccessoryPluginPass : MAPass<VisibleHeadAccessoryPluginPass>
    {
        protected override void Execute(ndmf.BuildContext context)
        {
            new VisibleHeadAccessoryProcessor(MAContext(context)).Process();
        }
    }
#endif

    class ReplaceObjectPluginPass : MAPass<ReplaceObjectPluginPass>
    {
        protected override void Execute(ndmf.BuildContext context)
        {
            new ReplaceObjectPass(context).Process();
        }
    }

#if MA_VRCSDK3_AVATARS
    [RunsOnPlatforms(WellKnownPlatforms.VRChatAvatar30)] // TODO - support other platforms
    class BlendshapeSyncAnimationPluginPass : MAPass<BlendshapeSyncAnimationPluginPass>
    {
        protected override void Execute(ndmf.BuildContext context)
        {
            new BlendshapeSyncAnimationProcessor(context).OnPreprocessAvatar();
        }
    }

    class PhysbonesBlockerPluginPass : MAPass<PhysbonesBlockerPluginPass>
    {
        protected override void Execute(ndmf.BuildContext context)
        {
            PhysboneBlockerPass.Process(context.AvatarRootObject);
        }
    }
#endif

    class RebindHumanoidAvatarPass : MAPass<RebindHumanoidAvatarPass>
    {
        protected override void Execute(ndmf.BuildContext context)
        {
            new RebindHumanoidAvatar(context).Process();
        }
    }

    [DependsOnContext(typeof(ModularAvatarContext))]
    [DependsOnContext(typeof(AnimatorServicesContext))]
    class GCGameObjectsPluginPass : MAPass<GCGameObjectsPluginPass>
    {
        protected override void Execute(ndmf.BuildContext context)
        {
            new GCGameObjectsPass(MAContext(context), context.AvatarRootObject).OnPreprocessAvatar();
        }
    }
}
