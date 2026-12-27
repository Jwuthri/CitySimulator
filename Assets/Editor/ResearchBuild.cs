using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class ResearchBuild
{
    // This separate scene never creates Mayor, a camera, or the player's save manager.
    public static void Mac(){
        const string output = "Build/Research/CityWorker.app";
        Directory.CreateDirectory("Build/Research");
        var path = AssetDatabase.GenerateUniqueAssetPath("Assets/Scenes/CityWorker.unity");
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        try {
            var go = new GameObject("Experiment", typeof(Haven.ResearchWorker));
            SceneManager.MoveGameObjectToScene(go, scene);
            if(!EditorSceneManager.SaveScene(scene,path))throw new IOException(path);
            EditorSceneManager.CloseScene(scene,true);
            var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions{
                scenes=new[]{path},locationPathName=output,target=BuildTarget.StandaloneOSX
            });
            if(report.summary.result!=BuildResult.Succeeded)throw new Exception(report.summary.result.ToString());
        } finally {
            if(scene.isLoaded)EditorSceneManager.CloseScene(scene,true);
            AssetDatabase.DeleteAsset(path);
        }
    }
}
