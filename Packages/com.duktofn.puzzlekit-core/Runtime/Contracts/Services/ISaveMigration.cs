using Newtonsoft.Json.Linq;

namespace PuzzleKit.Core
{
    public interface ISaveMigration
    {
        int FromVersion { get; }
        int ToVersion { get; }
        void Migrate(JObject root);
    }
}
