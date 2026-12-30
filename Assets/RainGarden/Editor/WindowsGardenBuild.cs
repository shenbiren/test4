using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.XR.Management;
using UnityEngine;

namespace Ningbo.Rain.Editor {
public static class WindowsGardenBuild {
    [MenuItem("Rain Garden/Windows/Build preview")]
    public static void Build(){
        const BuildTarget target=BuildTarget.StandaloneWindows64;
        if(EditorUserBuildSettings.activeBuildTarget!=target)
            throw new BuildFailedException("Switch to Windows x64 first.");
        var xr=XRGeneralSettingsPerBuildTarget.XRGeneralSettingsForBuildTarget(BuildTargetGroup.Standalone);
        if(xr&&xr.InitManagerOnStart)
            throw new BuildFailedException("Disable Initialize XR on Startup for Standalone.");
        var args=Environment.GetCommandLineArgs();
        int index=Array.IndexOf(args,"-gardenPlayer");
        string output=Path.GetFullPath(index>=0&&index+1<args.Length?args[index+1]:"Builds/Windows/RainGarden.exe");
        // The Meta postprocessor copies its bindings without overwrite.
        // Route a repeat build to a new sibling, retaining the last preview.
        string directory=Path.GetDirectoryName(output);
        if(Directory.Exists(directory)&&Directory.EnumerateFileSystemEntries(directory).Any()){
            int revision=2;
            while(Directory.Exists(directory+"-"+revision))revision++;
            output=Path.Combine(directory+"-"+revision,Path.GetFileName(output));
        }
        Directory.CreateDirectory(Path.GetDirectoryName(output));
        var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions{
            locationPathName=output,target=target,scenes=new[]{Exhibition.Scene},
            options=BuildOptions.None
        });
        var summary=report.summary;
        foreach(var step in report.steps)foreach(var message in step.messages)
            if(message.type==LogType.Warning||message.type==LogType.Error)
                Debug.Log($"DESKTOP_DETAIL {step.name} {message.type} {message.content}");
        Debug.Log($"GARDEN_WINDOWS {summary.result} errors={summary.totalErrors} warnings={summary.totalWarnings} bytes={summary.totalSize} player={output}");
        if(summary.result!=BuildResult.Succeeded||summary.totalErrors>0||!File.Exists(output))
            throw new BuildFailedException("Windows preview failed");
        // Even when XR auto-start is off, the installed OpenXR provider can
        // request a native device probe before Awake. Suppress it in this
        // standalone preview only. Keep the editor and Android XR assets intact.
        string boot=Path.Combine(Path.GetDirectoryName(output),Path.GetFileNameWithoutExtension(output)+"_Data","boot.config");
        var lines=File.ReadAllLines(boot);
        var pc=lines.Where(line=>!line.StartsWith("xrsdk-pre-init-library=",StringComparison.OrdinalIgnoreCase)).ToArray();
        if(pc.Length!=lines.Length)File.WriteAllLines(boot,pc,new System.Text.UTF8Encoding(false));
        Debug.Log("GARDEN_DESKTOP XR startup disabled");
    }
}
}
