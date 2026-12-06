using System;
using System.Runtime.InteropServices;

namespace Foreman.App.Platform.Mac {
    internal static class NativeWindowChrome {
        [DllImport("/usr/lib/libobjc.dylib")]
        private static extern IntPtr sel_registerName(IntPtr name);

        [DllImport("/usr/lib/libobjc.dylib", EntryPoint = "objc_msgSend")]
        private static extern void SendBool(IntPtr receiver, IntPtr selector, bool value);

        internal static void SetDocumentEdited(IntPtr nsWindow, bool edited) {
            IntPtr selector = Marshal.StringToHGlobalAnsi("setDocumentEdited:");
            try {
                SendBool(nsWindow, sel_registerName(selector), edited);
            } finally {
                Marshal.FreeHGlobal(selector);
            }
        }
    }
}
