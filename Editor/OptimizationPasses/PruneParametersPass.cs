#if MA_VRCSDK3_AVATARS

using System.Linq;
using nadena.dev.ndmf;
using nadena.dev.ndmf.vrchat;

namespace nadena.dev.modular_avatar.core.editor
{
    [RunsOnPlatforms(WellKnownPlatforms.VRChatAvatar30)]
    internal class PruneParametersPass : Pass<PruneParametersPass>
    {
        protected override void Execute(ndmf.BuildContext context)
        {
            var descriptor = context.VRChatAvatarDescriptor();
            if (!descriptor) return;

            var expParams = descriptor.expressionParameters;
            if (expParams != null && context.IsTemporaryAsset(expParams))
            {
                expParams.parameters = expParams.parameters.Where(p => !string.IsNullOrEmpty(p.name)).ToArray();
            }
        }
    }
}

#endif