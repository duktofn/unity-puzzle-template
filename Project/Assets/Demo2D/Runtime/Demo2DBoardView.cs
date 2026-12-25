using System.Collections.Generic;
using PuzzleKit.Core;
using UnityEngine;

namespace PuzzleKit.Demo2D
{
    public sealed class Demo2DBoardView : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int LegacyColorId = Shader.PropertyToID("_Color");

        [SerializeField] private BoardViewportFitter _viewportFitter;
        [SerializeField] private float _tileSize = 1f;
        [SerializeField] private float _tileSpacing = 1.12f;
        [SerializeField] private Color _litColor = new Color(1f, 0.84f, 0.22f, 1f);
        [SerializeField] private Color _offColor = new Color(0.22f, 0.25f, 0.32f, 1f);
        [SerializeField] private Color _hintColor = new Color(0.28f, 0.92f, 0.56f, 1f);

        private readonly List<MeshRenderer> _tiles = new List<MeshRenderer>();
        private MaterialPropertyBlock _propertyBlock;
        private LightsOutBoardLogic _board;
        private int _hintIndex = -1;

        public void Bind(LightsOutBoardLogic board)
        {
            Clear();
            _board = board;
            _hintIndex = -1;
            _propertyBlock ??= new MaterialPropertyBlock();

            float halfW = (board.Width - 1) * _tileSpacing * 0.5f;
            float halfH = (board.Height - 1) * _tileSpacing * 0.5f;

            for (int y = 0; y < board.Height; y++)
            {
                for (int x = 0; x < board.Width; x++)
                {
                    GameObject tile = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    tile.name = $"Tile_{x}_{y}";
                    tile.transform.SetParent(transform, false);
                    tile.transform.localPosition = new Vector3(
                        x * _tileSpacing - halfW,
                        halfH - y * _tileSpacing,
                        0f);
                    tile.transform.localScale = new Vector3(_tileSize, _tileSize, 1f);
                    _tiles.Add(tile.GetComponent<MeshRenderer>());
                }
            }

            Refresh();
            FitCamera();
        }

        public void Refresh()
        {
            if (_board == null)
            {
                return;
            }

            _hintIndex = -1;
            for (int y = 0; y < _board.Height; y++)
            {
                for (int x = 0; x < _board.Width; x++)
                {
                    int index = y * _board.Width + x;
                    Color color = _board.GetCell(x, y) ? _litColor : _offColor;
                    ApplyTileColor(_tiles[index], color);
                }
            }
        }

        public void HighlightHint(int x, int y)
        {
            if (_board == null || x < 0 || x >= _board.Width || y < 0 || y >= _board.Height)
            {
                return;
            }

            if (_hintIndex >= 0 && _hintIndex < _tiles.Count)
            {
                int prevX = _hintIndex % _board.Width;
                int prevY = _hintIndex / _board.Width;
                ApplyTileColor(_tiles[_hintIndex], _board.GetCell(prevX, prevY) ? _litColor : _offColor);
            }

            _hintIndex = y * _board.Width + x;
            ApplyTileColor(_tiles[_hintIndex], _hintColor);
        }

        public void Clear()
        {
            for (int i = 0; i < _tiles.Count; i++)
            {
                if (_tiles[i] != null)
                {
                    Destroy(_tiles[i].gameObject);
                }
            }

            _tiles.Clear();
            _board = null;
            _hintIndex = -1;
        }

        private void FitCamera()
        {
            if (_viewportFitter == null || _board == null)
            {
                return;
            }

            float width = (_board.Width - 1) * _tileSpacing + _tileSize;
            float height = (_board.Height - 1) * _tileSpacing + _tileSize;
            Bounds bounds = new Bounds(transform.position, new Vector3(width, height, 0.1f));
            _viewportFitter.Fit(bounds);
        }

        private void ApplyTileColor(MeshRenderer renderer, Color color)
        {
            _propertyBlock.SetColor(BaseColorId, color);
            _propertyBlock.SetColor(LegacyColorId, color);
            renderer.SetPropertyBlock(_propertyBlock);
        }
    }
}
