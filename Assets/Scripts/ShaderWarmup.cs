using System;
using System.IO;
using UnityEngine;
using UnityEngine.Experimental.Rendering;

namespace Haven
{
    public sealed partial class Mayor
    {
        GraphicsStateCollection shaderStates;

        // macOS compiles a pipeline the first time it is drawn, then caches it
        // until the next build. Compile the recorded ones while the city loads,
        // so that a new build does not stall when the camera first zooms in.
        // Run "mac.sh shaders" to record them again after adding a shader.
        void WarmShaders(string[] options){
            int at=Array.IndexOf(options,"-traceShaders");
            if(at<0||at+1>=options.Length){
                shaderStates=Resources.Load<GraphicsStateCollection>("ShaderStates");
                if(shaderStates&&shaderStates.graphicsDeviceType==SystemInfo.graphicsDeviceType)shaderStates.WarmUp();
                return;
            }
            // Add to the states recorded by earlier flights. Only a
            // development player records anything.
            string path=options[at+1];
            shaderStates=File.Exists(path)?new GraphicsStateCollection(path):new GraphicsStateCollection();
            shaderStates.BeginTrace();
            Application.quitting+=()=>{
                shaderStates.EndTrace();
                bool saved=shaderStates.SaveToFile(path);
                Debug.Log($"Shader states saved {saved}, {shaderStates.variantCount} variants, {shaderStates.totalGraphicsStateCount} states");
            };
        }
    }
}
