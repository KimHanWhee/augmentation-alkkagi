using UnityEngine;
#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace Alkkagi.UI
{
    /// <summary>Copy text to the system clipboard on every target, including the browser.</summary>
    public static class Clipboard
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")]
        private static extern void AlkkagiCopyToClipboard(string text);

        public static void Copy(string text) => AlkkagiCopyToClipboard(text);
#else
        public static void Copy(string text) => GUIUtility.systemCopyBuffer = text;
#endif
    }
}
