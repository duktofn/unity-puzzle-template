using VContainer;
using VContainer.Unity;

namespace PuzzleKit.Core
{
    public class GameplayScope : LifetimeScope
    {
        protected override void Configure(IContainerBuilder builder)
        {
            ConfigureGameplayServices(builder);
        }

        protected virtual void ConfigureGameplayServices(IContainerBuilder builder)
        {
        }
    }
}
