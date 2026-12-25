using UnityEditor;
using UnityEngine;
using UnityEditor.Build.Reporting;

public static class LabGlassBuild
{
    public static void Run()
    {
        var shader = Resources.Load<Shader>("LabGlass");
        if (!shader || ShaderUtil.ShaderHasError(shader)) throw new System.Exception("LabGlass failed to import");
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
            scenes = new[] { "Assets/Scenes/VirtualLab.unity" },
            locationPathName = "../../2_Izvrshna_verzija/VirtualLabQuestGlass.apk",
            target = BuildTarget.Android
        });
        if (report.summary.result != BuildResult.Succeeded) throw new System.Exception("Android build failed");
    }
}
