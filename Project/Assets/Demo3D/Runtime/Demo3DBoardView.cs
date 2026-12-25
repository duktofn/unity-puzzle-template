using System.Collections.Generic;
using PuzzleKit.Core;
using UnityEngine;

namespace PuzzleKit.Demo3D
{
    public sealed class Demo3DBoardView : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int LegacyColorId = Shader.PropertyToID("_Color");
        private static readonly Color[] Palette =
        {
            new Color(0.85f, 0.25f, 0.25f, 1f),
            new Color(0.22f, 0.56f, 0.92f, 1f),
            new Color(0.24f, 0.78f, 0.42f, 1f),
            new Color(0.95f, 0.76f, 0.2f, 1f),
            new Color(0.72f, 0.36f, 0.88f, 1f),
            new Color(0.95f, 0.48f, 0.18f, 1f)
        };

        [SerializeField] private BoardViewportFitter _viewportFitter;
        [SerializeField] private float _columnSpacing = 1.6f;
        [SerializeField] private Vector3 _blockSize = new Vector3(1f, 0.45f, 1f);
        [SerializeField] private float _blockGapY = 0.08f;
        [SerializeField] private Color _baseColor = new Color(0.3f, 0.32f, 0.38f, 1f);

        private readonly List<GameObject> _spawned = new List<GameObject>();
        private MaterialPropertyBlock _propertyBlock;
        private StackSortBoardLogic _board;

        public void Bind(StackSortBoardLogic board)
        {
            _board = board;
            _propertyBlock ??= new MaterialPropertyBlock();
            RebuildVisuals();
            FitCamera();
        }

        public void Refresh()
        {
            if (_board == null)
            {
                return;
            }

            RebuildVisuals();
        }

        public void Clear()
        {
            DestroySpawned();
            _board = null;
        }

        private void RebuildVisuals()
        {
            DestroySpawned();
            if (_board == null)
            {
                return;
            }

            int stackCount = _board.StackCount;
            float halfW = (stackCount - 1) * _columnSpacing * 0.5f;
            float stepY = _blockSize.y + _blockGapY;

            for (int col = 0; col < stackCount; col++)
            {
                float x = col * _columnSpacing - halfW;
                GameObject pedestal = GameObject.CreatePrimitive(PrimitiveType.Cube);
                pedestal.name = $"StackBase_{col}";
                pedestal.transform.SetParent(transform, false);
                pedestal.transform.localPosition = new Vector3(x, -0.1f, 0f);
                pedestal.transform.localScale = new Vector3(_blockSize.x * 1.15f, 0.16f, _blockSize.z * 1.15f);
                ApplyColor(pedestal.GetComponent<MeshRenderer>(), _baseColor);
                _spawned.Add(pedestal);

                IReadOnlyList<int> blocks = _board.GetStack(col);
                for (int row = 0; row < blocks.Count; row++)
                {
                    GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    cube.name = $"Block_{col}_{row}";
                    cube.transform.SetParent(transform, false);
                    cube.transform.localPosition = new Vector3(x, _blockSize.y * 0.5f + row * stepY, 0f);
                    cube.transform.localScale = _blockSize;
                    ApplyColor(cube.GetComponent<MeshRenderer>(), ResolveColor(blocks[row]));
                    _spawned.Add(cube);
                }
            }
        }

        private void FitCamera()
        {
            if (_viewportFitter == null || _board == null)
            {
                return;
            }

            float stepY = _blockSize.y + _blockGapY;
            float totalWidth = (_board.StackCount - 1) * _columnSpacing + _blockSize.x * 1.2f;
            float totalHeight = _board.StackCapacity * stepY + 0.3f;
            Vector3 center = transform.position + new Vector3(0f, totalHeight * 0.5f - 0.15f, 0f);
            Bounds bounds = new Bounds(center, new Vector3(totalWidth, totalHeight, _blockSize.z * 1.2f));
            _viewportFitter.Fit(bounds);
        }

        private void DestroySpawned()
        {
            for (int i = 0; i < _spawned.Count; i++)
            {
                if (_spawned[i] != null)
                {
                    Destroy(_spawned[i]);
                }
            }

            _spawned.Clear();
        }

        private void ApplyColor(MeshRenderer renderer, Color color)
        {
            _propertyBlock.SetColor(BaseColorId, color);
            _propertyBlock.SetColor(LegacyColorId, color);
            renderer.SetPropertyBlock(_propertyBlock);
        }

        private static Color ResolveColor(int colorId)
        {
            int index = Mathf.Abs(colorId - 1) % Palette.Length;
            return Palette[index];
        }
    }
}
