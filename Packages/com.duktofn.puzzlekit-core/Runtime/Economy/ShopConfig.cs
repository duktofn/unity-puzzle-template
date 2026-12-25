using System;
using System.Collections.Generic;
using UnityEngine;

namespace PuzzleKit.Core
{
    [CreateAssetMenu(fileName = "ShopConfig", menuName = "PuzzleKit/Core/Shop Config")]
    public sealed class ShopConfig : ScriptableObject
    {
        [SerializeField] private List<ShopBundleDefinition> _bundles = new List<ShopBundleDefinition>();

        public IReadOnlyList<ShopBundleDefinition> Bundles => _bundles;

        public bool TryGetBundle(string bundleId, out ShopBundleDefinition bundle)
        {
            if (_bundles != null && !string.IsNullOrEmpty(bundleId))
            {
                for (var i = 0; i < _bundles.Count; i++)
                {
                    var entry = _bundles[i];
                    if (entry != null && string.Equals(entry.id, bundleId, StringComparison.Ordinal))
                    {
                        bundle = entry;
                        return true;
                    }
                }
            }

            bundle = null;
            return false;
        }
    }
}
