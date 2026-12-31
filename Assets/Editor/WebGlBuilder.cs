using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace MiniGamesEditor
{
    public static class WebGlBuilder
    {
        public const string OutputDir = "Build_WebGL";

        [MenuItem("MiniGames/Build WebGL (Portfolio)")]
        public static void BuildWebGL()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogError("WebGlBuilder: Exit Play Mode before building.");
                return;
            }

            if (Directory.Exists(OutputDir))
            {
                Directory.Delete(OutputDir, true);
            }

            // Gzip + decompression fallback works cleanly on itch.io and static HTTPS hosts
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            PlayerSettings.WebGL.decompressionFallback = true;
            PlayerSettings.runInBackground = true;

            string[] scenes = EditorBuildSettings.scenes
                .Where(s => s.enabled)
                .Select(s => s.path)
                .ToArray();

            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = OutputDir,
                target = BuildTarget.WebGL,
                options = BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;
            if (summary.result == BuildResult.Succeeded)
            {
                PatchIndexHtml(Path.Combine(OutputDir, "index.html"));
            }
            Debug.Log($"WebGlBuilder: result={summary.result} size={summary.totalSize} bytes time={summary.totalTime.TotalSeconds:F1}s errors={summary.totalErrors} warnings={summary.totalWarnings} out={Path.GetFullPath(OutputDir)}");
        }

        private static void PatchIndexHtml(string indexPath)
        {
            if (!File.Exists(indexPath)) return;
            string html = File.ReadAllText(indexPath);
            // Match itch.io 1280x720 embed and fill viewport cleanly
            html = html.Replace("width=\"960\" height=\"600\"", "width=\"1280\" height=\"720\"");
            html = html.Replace("fullscreenContainer.style.width = \"960px\";", "fullscreenContainer.style.width = \"100vw\";");
            html = html.Replace("fullscreenContainer.style.height = \"600px\";", "fullscreenContainer.style.height = \"calc(100vh - 44px)\";");
            html = html.Replace("// config.autoSyncPersistentDataPath = true;", "config.autoSyncPersistentDataPath = true;");
            File.WriteAllText(indexPath, html);
        }
    }
}
