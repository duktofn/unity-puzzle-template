using System;
using System.Collections.Generic;
using UnityEngine;

namespace PuzzleKit.Core
{
    [CreateAssetMenu(menuName = "PuzzleKit/Config/IAP Config", fileName = "IapConfig")]
    public sealed class IapConfig : ScriptableObject
    {
        public List<IapProductDefinition> products = new List<IapProductDefinition>();

        public IapProductDefinition FindProduct(string productId)
        {
            for (int i = 0; i < products.Count; i++)
            {
                if (string.Equals(products[i].productId, productId, StringComparison.Ordinal))
                {
                    return products[i];
                }
            }

            return null;
        }
    }
}
