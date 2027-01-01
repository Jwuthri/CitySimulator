#if UNITY_STANDALONE_OSX && !UNITY_EDITOR
using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace Haven
{
    internal static class MacWindow
    {
        const string ObjC="/usr/lib/libobjc.A.dylib";
        [DllImport(ObjC)] static extern IntPtr objc_getClass(string name);
        [DllImport(ObjC)] static extern IntPtr sel_registerName(string selector);
        [DllImport(ObjC,EntryPoint="objc_msgSend")] static extern IntPtr Get(IntPtr receiver,IntPtr selector);
        [DllImport(ObjC,EntryPoint="objc_msgSend")] static extern void Send(IntPtr receiver,IntPtr selector);
        [DllImport(ObjC,EntryPoint="objc_msgSend")] static extern void Set(IntPtr receiver,IntPtr selector,byte value);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Start(){
            if(Application.isBatchMode)return;
            if(CityRendering.TrafficClock&&Array.IndexOf(Environment.GetCommandLineArgs(),"-priorStreetHitch")>=0){
                Debug.Log("Mac window snapshot QA baseline");
                return;
            }
            // AppKit's first state save can synchronously capture the Metal
            // surface during play. The Unity player redraws its own window.
            Apply(true);
        }

        static void Apply(bool focused){
            if(!focused)return;
            var app=Get(objc_getClass("NSApplication"),sel_registerName("sharedApplication"));
            var window=Get(app,sel_registerName("mainWindow"));
            Application.focusChanged-=Apply;
            if(window==IntPtr.Zero){
                Application.focusChanged+=Apply;
                if(CityRendering.TrafficClock)Debug.Log("Mac window pending focus");
                return;
            }
            if(CityRendering.TrafficClock&&Array.IndexOf(Environment.GetCommandLineArgs(),"-noRestoreQA")>=0){
                Set(window,sel_registerName("setRestorable:"),0);
                Debug.Log("Mac window restoration disabled for QA");
            }else{
                Send(window,sel_registerName("disableSnapshotRestoration"));
                if(CityRendering.TrafficClock)Debug.Log("Mac window snapshot disabled");
            }
        }
    }
}
#endif
