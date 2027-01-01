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
        [DllImport(ObjC,EntryPoint="objc_msgSend")] static extern IntPtr At(IntPtr receiver,IntPtr selector,IntPtr index);
        [DllImport(ObjC,EntryPoint="objc_msgSend")] static extern byte IsKindOf(IntPtr receiver,IntPtr selector,IntPtr type);
        [DllImport(ObjC,EntryPoint="objc_msgSend")] static extern void SetBool(IntPtr receiver,IntPtr selector,byte value);
        [DllImport(ObjC,EntryPoint="objc_msgSend")] static extern byte GetBool(IntPtr receiver,IntPtr selector);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Start(){
            if(Application.isBatchMode)return;
            // Focus can arrive before AppKit assigns the main window. Wait
            // for the first camera render, including launches in the background.
            Camera.onPreCull+=Configure;
        }

        static IntPtr PlayerWindow(){
            var app=Get(objc_getClass("NSApplication"),sel_registerName("sharedApplication"));
            var type=objc_getClass("PlayerWindow");
            if(type==IntPtr.Zero)return Get(app,sel_registerName("mainWindow"));

            var windows=Get(app,sel_registerName("windows"));
            int count=Get(windows,sel_registerName("count")).ToInt32();
            var at=sel_registerName("objectAtIndex:");
            var kind=sel_registerName("isKindOfClass:");
            for(int i=0;i<count;i++){
                var window=At(windows,at,new IntPtr(i));
                if(IsKindOf(window,kind,type)!=0)return window;
            }
            return IntPtr.Zero;
        }

        static void Configure(Camera camera){
            Camera.onPreCull-=Configure;
            var window=PlayerWindow();
            if(window==IntPtr.Zero){
                Debug.LogWarning("No Mac player window available for restoration settings");
                return;
            }
            // Unity creates its own PlayerWindow on every launch, with no
            // AppKit restoration class. Archiving it can block the main thread
            // on the first state save. Keep Unity's display and save settings.
            var restorable=sel_registerName("isRestorable");
            bool prior=CityRendering.TrafficClock&&Array.IndexOf(Environment.GetCommandLineArgs(),"-priorStreetHitch")>=0;
            bool before=GetBool(window,restorable)!=0;
            if(!prior&&before)SetBool(window,sel_registerName("setRestorable:"),0);
            if(CityRendering.TrafficClock)
                Debug.Log($"Mac window prior={prior} restorable={before} current={GetBool(window,restorable)!=0}");
        }
    }
}
#endif
