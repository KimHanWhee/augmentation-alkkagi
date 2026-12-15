using UnityEngine;

namespace Alkkagi.Gameplay
{
    /// <summary>
    /// Keeps the web build ticking while its window is covered (alt-tab). The browser stops requestAnimationFrame
    /// for a hidden page, which freezes the whole game loop: no Relay heartbeats, and after a few seconds the room
    /// drops the player. A target frame rate makes the Unity web player schedule frames with setTimeout instead,
    /// which keeps running (throttled) in the background. Back in focus, it returns to requestAnimationFrame.
    /// </summary>
    public sealed class BackgroundTicker : MonoBehaviour
    {
        // Enough to keep the connection pumping; the browser throttles hidden pages well below this anyway.
        private const int BackgroundFrameRate = 30;
        // -1: the platform default (requestAnimationFrame on the web).
        private const int ForegroundFrameRate = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create()
        {
            if (Application.platform != RuntimePlatform.WebGLPlayer) return;
            var go = new GameObject(nameof(BackgroundTicker));
            DontDestroyOnLoad(go);
            go.AddComponent<BackgroundTicker>();
        }

        private void OnApplicationFocus(bool focused)
        {
            Application.targetFrameRate = focused ? ForegroundFrameRate : BackgroundFrameRate;
        }
    }
}
