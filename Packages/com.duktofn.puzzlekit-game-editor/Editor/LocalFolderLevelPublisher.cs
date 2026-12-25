using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEditor;

namespace PuzzleKit.GameEditor
{
    public sealed class LocalFolderLevelPublisher : ILevelPublisher
    {
        private readonly string _outputDirectory;

        public string DisplayName => "Local Folder (CDN Bundle)";

        public LocalFolderLevelPublisher() : this(null)
        {
        }

        public LocalFolderLevelPublisher(string outputDirectory)
        {
            _outputDirectory = outputDirectory;
        }

        public UniTask<PublishResult> PublishAsync(PublishBundle bundle, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();

            if (bundle == null)
            {
                return UniTask.FromResult(new PublishResult(false, string.Empty, "Publish bundle is null."));
            }

            string targetDirectory = _outputDirectory;
            if (string.IsNullOrWhiteSpace(targetDirectory))
            {
                targetDirectory = EditorUtility.OpenFolderPanel("Select CDN Export Folder", string.Empty, string.Empty);
                if (string.IsNullOrWhiteSpace(targetDirectory))
                {
                    return UniTask.FromResult(new PublishResult(false, string.Empty, "Export cancelled."));
                }
            }

            string fullTarget = Path.GetFullPath(targetDirectory);
            if (GameEditorWorkspace.IsInsidePackagesDirectory(fullTarget))
            {
                return UniTask.FromResult(new PublishResult(false, fullTarget, "Export path must not be inside Packages/."));
            }

            try
            {
                Directory.CreateDirectory(fullTarget);
                WriteAtomic(Path.Combine(fullTarget, "levels_manifest.json"), bundle.ManifestJson ?? "{}");

                if (!string.IsNullOrWhiteSpace(bundle.RemoteConfigJson))
                {
                    WriteAtomic(Path.Combine(fullTarget, "remote_config.json"), bundle.RemoteConfigJson);
                }

                string levelsDirectory = Path.Combine(fullTarget, "levels");
                Directory.CreateDirectory(levelsDirectory);

                if (bundle.LevelFiles != null)
                {
                    foreach (KeyValuePair<string, string> entry in bundle.LevelFiles)
                    {
                        ct.ThrowIfCancellationRequested();
                        string relativeFile = NormalizeLevelRelativePath(entry.Key);
                        string destinationPath = Path.GetFullPath(Path.Combine(levelsDirectory, relativeFile));
                        if (!destinationPath.StartsWith(levelsDirectory, StringComparison.OrdinalIgnoreCase))
                        {
                            return UniTask.FromResult(new PublishResult(false, fullTarget, $"Invalid level file path '{entry.Key}'."));
                        }

                        string parentDir = Path.GetDirectoryName(destinationPath);
                        if (!string.IsNullOrEmpty(parentDir))
                        {
                            Directory.CreateDirectory(parentDir);
                        }

                        WriteAtomic(destinationPath, entry.Value ?? "{}");
                    }
                }

                return UniTask.FromResult(new PublishResult(true, fullTarget));
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                return UniTask.FromResult(new PublishResult(false, fullTarget, ex.Message));
            }
        }

        private static string NormalizeLevelRelativePath(string key)
        {
            string normalized = (key ?? string.Empty).Replace('\\', '/').TrimStart('/');
            if (normalized.StartsWith("levels/", StringComparison.OrdinalIgnoreCase))
            {
                normalized = normalized.Substring("levels/".Length);
            }

            return normalized;
        }

        private static void WriteAtomic(string fullPath, string content)
        {
            string tempPath = fullPath + ".tmp";
            File.WriteAllText(tempPath, content);
            if (File.Exists(fullPath))
            {
                File.Replace(tempPath, fullPath, null);
            }
            else
            {
                File.Move(tempPath, fullPath);
            }
        }
    }
}
