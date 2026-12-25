using System;

namespace PuzzleKit.Core
{
    public static class LevelIndexResolver
    {
        public static LevelDescriptor Resolve(LevelManifest manifest, int levelIndex, out bool isComingSoon)
        {
            if (manifest == null || manifest.levels == null || manifest.levels.Count == 0)
            {
                isComingSoon = true;
                return null;
            }

            if (levelIndex < 0)
            {
                levelIndex = 0;
            }

            int count = manifest.levels.Count;
            if (levelIndex < count)
            {
                isComingSoon = false;
                return manifest.levels[levelIndex];
            }

            if (manifest.endOfLevelsMode == EndOfLevelsMode.ShowComingSoon)
            {
                isComingSoon = true;
                return null;
            }

            int loopStart = Math.Clamp(manifest.loopFromIndex, 0, count - 1);
            int loopLength = count - loopStart;
            int wrappedIndex = loopStart + ((levelIndex - count) % loopLength);
            isComingSoon = false;
            return manifest.levels[wrappedIndex];
        }

        public static bool IsClientVersionCompatible(string clientVersion, string minClientVersion)
        {
            if (string.IsNullOrWhiteSpace(minClientVersion))
            {
                return true;
            }

            if (!TryParseNormalizedVersion(clientVersion, out Version client))
            {
                return false;
            }

            if (!TryParseNormalizedVersion(minClientVersion, out Version min))
            {
                return false;
            }

            return client >= min;
        }

        private static bool TryParseNormalizedVersion(string raw, out Version normalized)
        {
            normalized = null;
            if (string.IsNullOrWhiteSpace(raw))
            {
                return false;
            }

            string trimmed = raw.Trim();
            int suffixIndex = trimmed.IndexOfAny(new[] { '-', '+' });
            if (suffixIndex >= 0)
            {
                trimmed = trimmed.Substring(0, suffixIndex);
            }

            if (!trimmed.Contains('.'))
            {
                trimmed += ".0";
            }

            if (!Version.TryParse(trimmed, out Version parsed))
            {
                return false;
            }

            normalized = new Version(
                Math.Max(0, parsed.Major),
                Math.Max(0, parsed.Minor),
                Math.Max(0, parsed.Build),
                Math.Max(0, parsed.Revision));
            return true;
        }
    }
}
