using System;
using System.IO;
using UnityEngine;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using Haven;
public static class Ship
{
    public static void VerifyEconomy(){
        Bay.World=0;Bay.Delta=false;
        CitySim.CheckHousingBook();
        StabilityChecks.Run();
        FinanceChecks.Run();
        CitySim.CheckMoves();
        ZoneTripChecks.Run();
        TransferChecks.Run();
        CommuteChecks.Run();
        TrafficChecks.Run();
        Mayor.CheckSaveTables();
        MarketGroupChecks.Run();
        LaborChecks.Run();
        BusinessChecks.Verify();
        FirmChecks.Run();
        ZoneGrowthChecks.Run();
        EconomyChecks.Verify();
    }

    [MenuItem("Tidehaven/Verify all")]
    public static void Verify(){
        Bay.World=0;Bay.Delta=false;
        LotChecks.Run();
        SimulationChecks.Run();
        SocialChecks.Run();
        FamilyChecks.Run();
        BusinessChecks.Verify();
        EconomyChecks.Verify();
        FortuneChecks.Verify();
        CivicChecks.Verify();
        OutingChecks.Run();
        SearchChecks.Run();
        ProjectChecks.Run();
        BusChecks.Run();
        FinanceChecks.Run();
        NeighborhoodChecks.Run();
        FirmChecks.Run();
        GentrificationChecks.Run();
        DeveloperChecks.Run();
        HistoryChecks.Run();
        TalkChecks.Run();
        CitySim.CheckHousingBook();
        CitySim.CheckMoves();
        Mayor.VerifyReload();
        CitySim.CheckHousingCities();
        MixedChecks.Run();
        MetroChecks.Run();RailChecks.Run();
        StreetMotionChecks.Verify();
        TrafficChecks.Run();
        Mayor.VerifyTaxiDispatch();
        Mayor.VerifyMayorMemory();
        FreightChecks.Verify();
        CycleTracks.Verify();
        StreetChecks.Run();
        CityChecks.Run();
        Mayor.VerifyCameraMotion();
        Mayor.VerifyCrossbay();
        using(var sim=new CitySim(Bay.Generate(true),Haven.Grid.N)){
            Debug.Log("STARTER "+JsonUtility.ToJson(sim.Stats));
            for(int i=0;i<360;i++)sim.Step();
            Debug.Log("FIRST YEAR "+JsonUtility.ToJson(sim.Stats));
        }
    }
    // Only a development player can record pipeline states.
    public static void TracePlayer(){
        var build=BuildPipeline.BuildPlayer(new BuildPlayerOptions{
            scenes=new[]{"Assets/Scenes/Port Azure.unity"},
            locationPathName="Build/ShaderTrace/Trace.app", target=BuildTarget.StandaloneOSX, options=BuildOptions.Development
        });
        if(build.summary.result!=BuildResult.Succeeded)throw new Exception(build.summary.result.ToString());
    }
    [MenuItem("Tidehaven/Build Mac player")]
    public static void Mac()
    {
        Directory.CreateDirectory("Build/Fusion-Master");
        const string scenePath="Assets/Scenes/Port Azure.unity";
        if(!File.Exists(scenePath)){
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            var go=new GameObject("City",typeof(Camera),typeof(AudioListener),typeof(Mayor));
            go.tag="MainCamera";
            EditorSceneManager.SaveScene(scene,scenePath);
        }
        EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene(scenePath,true)};
        PlayerSettings.companyName="Harbor Works";
        PlayerSettings.productName="Tidehaven";
        PlayerSettings.bundleVersion="0.20.5";
        PlayerSettings.fullScreenMode=FullScreenMode.Windowed;
        PlayerSettings.defaultScreenWidth=1600;
        PlayerSettings.defaultScreenHeight=960;
        PlayerSettings.runInBackground=true;
        PlayerSettings.resizableWindow=true;
        PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Standalone,"studio.harborworks.tidehaven");
        PlayerSettings.SetArchitecture(UnityEditor.Build.NamedBuildTarget.Standalone,1);
        PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Standalone,UnityEditor.ScriptingImplementation.Mono2x);
        PlayerSettings.SplashScreen.show=false;
        HarborIcon.Install();
        AssetDatabase.SaveAssets();
        var build=BuildPipeline.BuildPlayer(new BuildPlayerOptions{
            scenes=new[]{scenePath},
            locationPathName="Build/Fusion-Master/Tidehaven.app", target=BuildTarget.StandaloneOSX, options=BuildOptions.None
        });
        if(build.summary.result!=BuildResult.Succeeded)throw new Exception(build.summary.result.ToString());
    }
}
