using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;

namespace PuzzleKit.Core
{
    public sealed class SaveMigrationPipeline
    {
        private readonly Dictionary<int, ISaveMigration> _migrations = new Dictionary<int, ISaveMigration>();

        public SaveMigrationPipeline(IEnumerable<ISaveMigration> migrations = null)
        {
            if (migrations == null)
            {
                return;
            }

            foreach (ISaveMigration migration in migrations)
            {
                if (migration == null)
                {
                    continue;
                }

                if (migration.ToVersion != migration.FromVersion + 1)
                {
                    throw new ArgumentException($"Migration must advance linearly by 1 version (got {migration.FromVersion} -> {migration.ToVersion}).");
                }

                if (_migrations.ContainsKey(migration.FromVersion))
                {
                    throw new ArgumentException($"Duplicate migration registered for version {migration.FromVersion}.");
                }

                _migrations.Add(migration.FromVersion, migration);
            }
        }

        public bool TryMigrate(JObject root, int fromVersion, int targetVersion, out string error)
        {
            if (root == null)
            {
                error = "Save root JObject is null.";
                return false;
            }

            if (fromVersion < 1)
            {
                error = $"Invalid save schema version {fromVersion}.";
                return false;
            }

            if (fromVersion > targetVersion)
            {
                error = $"Save schema version {fromVersion} is newer than supported version {targetVersion}.";
                return false;
            }

            int currentVersion = fromVersion;
            while (currentVersion < targetVersion)
            {
                if (!_migrations.TryGetValue(currentVersion, out ISaveMigration migration))
                {
                    error = $"Missing save migration from version {currentVersion} to {currentVersion + 1}.";
                    return false;
                }

                try
                {
                    migration.Migrate(root);
                }
                catch (Exception ex)
                {
                    error = $"Save migration {currentVersion} -> {migration.ToVersion} failed: {ex.Message}";
                    return false;
                }

                currentVersion = migration.ToVersion;
                root["schemaVersion"] = currentVersion;
            }

            error = null;
            return true;
        }
    }
}
