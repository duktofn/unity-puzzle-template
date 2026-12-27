using UnityEngine;
using VContainer;
using VContainer.Unity;

namespace PuzzleKit.Core
{
    public class HomeScope : LifetimeScope
    {
        [SerializeField] private PopupPriorityConfig _popupPriorityConfig;

        protected override void Configure(IContainerBuilder builder)
        {
            if (_popupPriorityConfig != null)
            {
                builder.RegisterInstance(_popupPriorityConfig);
            }

            builder.Register(_ => new HomePopupQueue(_popupPriorityConfig), Lifetime.Scoped);
            ConfigureHomeServices(builder);
        }

        protected virtual void ConfigureHomeServices(IContainerBuilder builder)
        {
        }
    }
}
