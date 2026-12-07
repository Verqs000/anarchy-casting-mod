using UnityEngine;

namespace Devicular
{
    /// <summary>
    /// When GTR Post FX is on, the caster camera draws into this texture instead of the screen, and the finished
    /// picture is put on the screen afterwards. Code that looks for "the camera that draws the screen" should accept
    /// a camera whose target is this texture.
    /// </summary>
    internal static class ScreenTarget
    {
        public static RenderTexture Texture;

        public static bool IsScreen(RenderTexture t) => t == null || (Texture != null && t == Texture);
    }
}
