#if !UNITY_EDITOR
using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading;

namespace Haven
{
    static class MethodWarmup
    {
        static bool started;

        // Mono compiles a method the first time it runs. Compile the game's own
        // code on a spare thread, so the first visit to a street or a panel
        // does not stall. Compiling can also run a static constructor, and some
        // of those need the main thread. Run the listed ones here first, and
        // skip every other type that has one.
        internal static void Start(params Type[] ready){
            if(started)return;
            started=true;
            foreach(var type in ready)RuntimeHelpers.RunClassConstructor(type.TypeHandle);
            new Thread(()=>{
                const BindingFlags all=BindingFlags.DeclaredOnly|BindingFlags.Instance|BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic;
                foreach(var type in typeof(MethodWarmup).Assembly.GetTypes()){
                    if(type.ContainsGenericParameters||type.IsInterface||
                       type.TypeInitializer!=null&&type.Name!="<>c"&&Array.IndexOf(ready,type)<0)continue;
                    foreach(var method in type.GetMethods(all)){
                        if(method.IsAbstract||method.ContainsGenericParameters||method.GetMethodBody()==null)continue;
                        // A method that fails here still compiles on its first call.
                        try{method.MethodHandle.GetFunctionPointer();}catch(Exception){}
                    }
                }
            }){IsBackground=true,Priority=ThreadPriority.BelowNormal}.Start();
        }
    }
}
#endif
