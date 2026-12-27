using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;


public static class ResearchBuild
{
    // This separate scene never creates Mayor, a camera, or the player's save manager.
    public static void Mac(){
        if(!Application.isBatchMode)throw new InvalidOperationException("Use Tools/Experiments/build.sh");
        const string output = "Build/Research/CityWorker.app";
        Directory.CreateDirectory("Build/Research");
        var path = AssetDatabase.GenerateUniqueAssetPath("Assets/Scenes/CityWorker.unity");
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        try {
            new GameObject("Experiment", typeof(Haven.ResearchWorker));
            if(!EditorSceneManager.SaveScene(scene,path))throw new IOException(path);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions{
                scenes=new[]{path},locationPathName=output,target=BuildTarget.StandaloneOSX
            });
            if(report.summary.result!=BuildResult.Succeeded)throw new Exception(report.summary.result.ToString());
        } finally {
            AssetDatabase.DeleteAsset(path);
        }
    }
}
