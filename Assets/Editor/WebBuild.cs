using System.Diagnostics;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

// Oceanus > Build Web Version (zip): builds the WebGL version of every scene enabled in Build Settings
// into Builds/Web/Oceanus-<date>/ and zips it next to it (Builds/Web/Oceanus-<date>.zip), then shows it
// in Finder. Uses Gzip with the decompression fallback, so it runs on any web host (itch.io, GitHub
// Pages, a plain server) without special server settings; the project's own WebGL settings are put
// back afterwards. Also callable from the command line (Unity closed):
//   Unity -batchmode -quit -projectPath <project> -executeMethod WebBuild.BuildFromCommandLine
public static class WebBuild
{
    [MenuItem("Oceanus/Build Web Version (zip)", false, 1)]
    static void BuildFromMenu()
    {
        string zip = Build(out string error);
        if (zip == null) { EditorUtility.DisplayDialog("Web build", "The build failed:\n\n" + error, "OK"); return; }
        EditorUtility.RevealInFinder(zip);
        EditorUtility.DisplayDialog("Web build", "Done:\n" + zip + "\n\nUpload the zip (e.g. to itch.io as an HTML game), or unzip it and open index.html through a web server.", "OK");
    }

    public static void BuildFromCommandLine()
    {
        string zip = Build(out string error);
        if (zip == null) { UnityEngine.Debug.LogError("WebBuild failed: " + error); EditorApplication.Exit(1); return; }
        UnityEngine.Debug.Log("WebBuild done: " + zip);
        EditorApplication.Exit(0);
    }

    static string Build(out string error)
    {
        error = null;
        string[] scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
        if (scenes.Length == 0) { error = "No scenes are enabled in Build Settings."; return null; }

        string stamp = System.DateTime.Now.ToString("yyyy-MM-dd_HHmm");
        string root = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Builds", "Web"));
        string folder = Path.Combine(root, "Oceanus-" + stamp);
        string zip = folder + ".zip";
        Directory.CreateDirectory(root);

        // Settings that work on any host; restored afterwards.
        var oldCompression = PlayerSettings.WebGL.compressionFormat;
        bool oldFallback = PlayerSettings.WebGL.decompressionFallback;
        try
        {
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            PlayerSettings.WebGL.decompressionFallback = true;

            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = folder,
                target = BuildTarget.WebGL,
                options = BuildOptions.None,
            };
            BuildReport report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result != BuildResult.Succeeded)
            {
                error = report.summary.result + " (" + report.summary.totalErrors + " errors, see the Console)";
                return null;
            }
        }
        finally
        {
            PlayerSettings.WebGL.compressionFormat = oldCompression;
            PlayerSettings.WebGL.decompressionFallback = oldFallback;
        }

        // Zip with macOS's ditto (keeps the folder as the zip's top level).
        if (File.Exists(zip)) File.Delete(zip);
        var p = Process.Start(new ProcessStartInfo("/usr/bin/ditto", $"-c -k --keepParent \"{folder}\" \"{zip}\"") { UseShellExecute = false, CreateNoWindow = true });
        p.WaitForExit();
        if (p.ExitCode != 0 || !File.Exists(zip)) { error = "Built to " + folder + " but zipping failed."; return folder; }
        return zip;
    }
}
