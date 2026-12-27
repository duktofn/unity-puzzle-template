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
                string levelsDirectory = Path.GetFullPath(Path.Combine(fullTarget, "levels"));
                List<(string DestinationPath, string Content)> validatedLevels = new List<(string, string)>();
                HashSet<string> expectedFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                if (bundle.LevelFiles != null)
                {
                    foreach (KeyValuePair<string, string> entry in bundle.LevelFiles)
                    {
                        ct.ThrowIfCancellationRequested();
                        string relativeFile = NormalizeLevelRelativePath(entry.Key);
                        if (string.IsNullOrWhiteSpace(relativeFile))
                        {
                            return UniTask.FromResult(new PublishResult(false, fullTarget, $"Invalid level file path '{entry.Key}'."));
                        }

                        string destinationPath = Path.GetFullPath(Path.Combine(levelsDirectory, relativeFile.Replace('/', Path.DirectorySeparatorChar)));
                        if (!GameEditorWorkspace.IsPathInsideDirectory(destinationPath, levelsDirectory))
                        {
                            return UniTask.FromResult(new PublishResult(false, fullTarget, $"Invalid level file path '{entry.Key}'."));
                        }

                        if (!expectedFiles.Add(destinationPath))
                        {
                            return UniTask.FromResult(new PublishResult(false, fullTarget, $"Duplicate level file path '{entry.Key}'."));
                        }

                        validatedLevels.Add((destinationPath, entry.Value ?? "{}"));
                    }
                }

                Directory.CreateDirectory(fullTarget);
                Directory.CreateDirectory(levelsDirectory);

                for (int i = 0; i < validatedLevels.Count; i++)
                {
                    ct.ThrowIfCancellationRequested();
                    string destinationPath = validatedLevels[i].DestinationPath;
                    string parentDir = Path.GetDirectoryName(destinationPath);
                    if (!string.IsNullOrEmpty(parentDir))
                    {
                        Directory.CreateDirectory(parentDir);
                    }

                    WriteAtomic(destinationPath, validatedLevels[i].Content);
                }

                string[] existingLevelFiles = Directory.GetFiles(levelsDirectory, "*.json", SearchOption.AllDirectories);
                for (int i = 0; i < existingLevelFiles.Length; i++)
                {
                    string existingFullPath = Path.GetFullPath(existingLevelFiles[i]);
                    if (!expectedFiles.Contains(existingFullPath))
                    {
                        File.Delete(existingFullPath);
                    }
                }

                if (!string.IsNullOrWhiteSpace(bundle.RemoteConfigJson))
                {
                    WriteAtomic(Path.Combine(fullTarget, "remote_config.json"), bundle.RemoteConfigJson);
                }

                WriteAtomic(Path.Combine(fullTarget, "levels_manifest.json"), bundle.ManifestJson ?? "{}");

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
