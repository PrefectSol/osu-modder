using System.Collections.Generic;
using OsuModder.Hook.Mods;
using OsuModder.Osu.Stubs;

namespace OsuModder.Hook.UI
{
    internal sealed class OverlayMenu
    {
        private const float LeftX = 6f;
        private const float TopY = 58f;
        private const float LeftWidth = 82f;
        private const float HeaderHeight = 15f;
        private const float RowHeight = 17f;
        private const float RowGap = 2f;
        private const float ListPad = 3f;
        private const float PanelGap = 4f;
        private const float RightWidth = 114f;
        private const float RightHeight = 46f;
        private const float ToggleWidth = 22f;
        private const float ToggleHeight = 10f;
        private const float KnobSize = 6f;

        private readonly ModRegistry _registry;
        private readonly List<RowVisual> _rows = new List<RowVisual>();

        private object? _spriteManager;
        private object? _leftBg;
        private object? _leftBorder;
        private object? _headerBar;
        private object? _titleText;
        private object? _rightBg;
        private object? _rightBorder;
        private object? _detailTitle;
        private object? _detailDescription;
        private object? _toggleTrack;
        private object? _toggleKnob;

        private bool _built;
        private bool _visualsDirty = true;
        private int _selectedIndex;
        private int _hoveredIndex = -1;
        private bool _toggleHovered;
        private int _lastSelectedIndex = -1;
        private int _lastHoveredIndex = -2;
        private bool _lastToggleHovered;
        private int _lastEnabledMask = -1;
        private float _leftHeight;

        public OverlayMenu(ModRegistry registry)
        {
            _registry = registry;
        }

        public bool IsActive()
        {
            return GameBaseStub.IsMainMenu() && !GameBaseStub.IsOptionsOpen();
        }

        public bool IsPointerOverMenu()
        {
            if (!IsActive() || !_built)
            {
                return false;
            }

            InputStub.GetMousePositionTopLeft(out float mouseX, out float mouseY);
            float rightX = LeftX + LeftWidth + PanelGap;

            return HitTest(mouseX, mouseY, LeftX - 1f, TopY - 1f, LeftWidth + 2f, _leftHeight + 2f) ||
                   HitTest(mouseX, mouseY, rightX - 1f, TopY - 1f, RightWidth + 2f, RightHeight + 2f);
        }

        public bool HandleLeftClick()
        {
            if (!IsPointerOverMenu())
            {
                return false;
            }

            InputStub.GetMousePositionTopLeft(out float mouseX, out float mouseY);
            int count = _registry.Mods.Count;

            for (int i = 0; i < count; i++)
            {
                float rowY = TopY + HeaderHeight + ListPad + (i * (RowHeight + RowGap));
                if (HitTest(mouseX, mouseY, LeftX + 3f, rowY, LeftWidth - 6f, RowHeight))
                {
                    if (_selectedIndex != i)
                    {
                        _selectedIndex = i;
                        _visualsDirty = true;
                    }

                    return true;
                }
            }

            float rightX = LeftX + LeftWidth + PanelGap;
            float toggleX = rightX + RightWidth - ToggleWidth - 6f;
            float toggleY = TopY + RightHeight - ToggleHeight - 6f;
            if (HitTest(mouseX, mouseY, toggleX - 4f, toggleY - 4f, ToggleWidth + 8f, ToggleHeight + 8f))
            {
                ToggleSelected();
                return true;
            }

            return true;
        }

        public void TickAndDraw()
        {
            if (!IsActive())
            {
                return;
            }

            EnsureBuilt();
            UpdateHover();
            RefreshVisuals();
            GraphicsStub.DrawSpriteManager(_spriteManager!);
        }

        private void UpdateHover()
        {
            int count = _registry.Mods.Count;
            if (count == 0)
            {
                return;
            }

            InputStub.GetMousePositionTopLeft(out float mouseX, out float mouseY);

            _hoveredIndex = -1;
            for (int i = 0; i < count; i++)
            {
                float rowY = TopY + HeaderHeight + ListPad + (i * (RowHeight + RowGap));
                if (HitTest(mouseX, mouseY, LeftX + 3f, rowY, LeftWidth - 6f, RowHeight))
                {
                    _hoveredIndex = i;
                    break;
                }
            }

            float rightX = LeftX + LeftWidth + PanelGap;
            float toggleX = rightX + RightWidth - ToggleWidth - 6f;
            float toggleY = TopY + RightHeight - ToggleHeight - 6f;
            _toggleHovered = HitTest(mouseX, mouseY, toggleX - 4f, toggleY - 4f, ToggleWidth + 8f, ToggleHeight + 8f);
        }

        private void ToggleSelected()
        {
            if (_selectedIndex < 0 || _selectedIndex >= _registry.Mods.Count)
            {
                return;
            }

            IOsuMod mod = _registry.Mods[_selectedIndex];
            if (mod.Locked)
            {
                return;
            }

            mod.Enabled = !mod.Enabled;
            _visualsDirty = true;
        }

        private void EnsureBuilt()
        {
            if (_built)
            {
                return;
            }

            _spriteManager = GraphicsStub.CreateSpriteManager();
            int count = _registry.Mods.Count;
            _leftHeight = HeaderHeight + (ListPad * 2f) + (count * RowHeight) + ((count - 1) * RowGap);
            float rightX = LeftX + LeftWidth + PanelGap;

            _leftBorder = AddRect(LeftX - 1f, TopY - 1f, LeftWidth + 2f, _leftHeight + 2f, 0.900f, 54, 60, 78, 220);
            _leftBg = AddRect(LeftX, TopY, LeftWidth, _leftHeight, 0.905f, 16, 18, 25, 236);
            _headerBar = AddRect(LeftX, TopY, LeftWidth, HeaderHeight, 0.910f, 24, 28, 40, 245);
            _titleText = AddText("osu! modder", 8f, LeftX + 5f, TopY + 1.5f, 0.920f, 232, 236, 248, 255);

            for (int i = 0; i < count; i++)
            {
                IOsuMod mod = _registry.Mods[i];
                float rowY = TopY + HeaderHeight + ListPad + (i * (RowHeight + RowGap));

                object bg = AddRect(LeftX + 3f, rowY, LeftWidth - 6f, RowHeight, 0.912f, 24, 27, 38, 220);
                object accent = AddRect(LeftX + 3f, rowY, 2f, RowHeight, 0.915f, 110, 120, 148, 255);
                object dot = AddRect(LeftX + LeftWidth - 10f, rowY + 6f, 5f, 5f, 0.918f, 90, 210, 130, 255);
                object label = AddText(mod.DisplayName, 7.5f, LeftX + 8f, rowY + 2.5f, 0.920f, 220, 226, 242, 255);

                _rows.Add(new RowVisual(bg, accent, dot, label));
            }

            _rightBorder = AddRect(rightX - 1f, TopY - 1f, RightWidth + 2f, RightHeight + 2f, 0.900f, 54, 60, 78, 220);
            _rightBg = AddRect(rightX, TopY, RightWidth, RightHeight, 0.905f, 16, 18, 25, 236);
            _detailTitle = AddText(string.Empty, 8.5f, rightX + 6f, TopY + 4f, 0.920f, 242, 245, 255, 255);
            _detailDescription = AddText(string.Empty, 7f, rightX + 6f, TopY + 17f, 0.920f, 170, 180, 204, 255);

            float toggleX = rightX + RightWidth - ToggleWidth - 6f;
            float toggleY = TopY + RightHeight - ToggleHeight - 6f;
            _toggleTrack = AddRect(toggleX, toggleY, ToggleWidth, ToggleHeight, 0.912f, 52, 58, 76, 255);
            _toggleKnob = AddRect(toggleX + 2f, toggleY + 2f, KnobSize, KnobSize, 0.916f, 235, 240, 250, 255);

            _built = true;
        }

        private void RefreshVisuals()
        {
            if (!_built || _registry.Mods.Count == 0)
            {
                return;
            }

            int enabledMask = ComputeEnabledMask();
            if (!_visualsDirty &&
                _selectedIndex == _lastSelectedIndex &&
                _hoveredIndex == _lastHoveredIndex &&
                _toggleHovered == _lastToggleHovered &&
                enabledMask == _lastEnabledMask)
            {
                return;
            }

            _visualsDirty = false;
            _lastSelectedIndex = _selectedIndex;
            _lastHoveredIndex = _hoveredIndex;
            _lastToggleHovered = _toggleHovered;
            _lastEnabledMask = enabledMask;

            for (int i = 0; i < _rows.Count; i++)
            {
                IOsuMod mod = _registry.Mods[i];
                RowVisual row = _rows[i];
                bool selected = i == _selectedIndex;
                bool hovered = i == _hoveredIndex;

                if (selected)
                {
                    GraphicsStub.SetColor(row.Background, 44, 50, 72, 245);
                    GraphicsStub.SetColor(row.Accent, 235, 108, 168, 255);
                    GraphicsStub.SetColor(row.Label, 255, 255, 255, 255);
                }
                else if (hovered)
                {
                    GraphicsStub.SetColor(row.Background, 32, 36, 52, 235);
                    GraphicsStub.SetColor(row.Accent, 120, 132, 166, 255);
                    GraphicsStub.SetColor(row.Label, 232, 236, 248, 255);
                }
                else
                {
                    GraphicsStub.SetColor(row.Background, 23, 26, 36, 215);
                    GraphicsStub.SetColor(row.Accent, 50, 56, 74, 200);
                    GraphicsStub.SetColor(row.Label, 186, 194, 216, 255);
                }

                if (mod.Locked)
                {
                    GraphicsStub.SetColor(row.Dot, 114, 146, 128, 255);
                }
                else if (mod.Enabled)
                {
                    GraphicsStub.SetColor(row.Dot, 84, 214, 132, 255);
                }
                else
                {
                    GraphicsStub.SetColor(row.Dot, 218, 76, 82, 255);
                }
            }

            IOsuMod current = _registry.Mods[_selectedIndex];
            GraphicsStub.SetText(_detailTitle!, current.DisplayName);
            GraphicsStub.SetText(_detailDescription!, current.Description);

            float rightX = LeftX + LeftWidth + PanelGap;
            float toggleX = rightX + RightWidth - ToggleWidth - 6f;
            float toggleY = TopY + RightHeight - ToggleHeight - 6f;

            if (current.Locked)
            {
                GraphicsStub.SetColor(_toggleTrack!, 58, 78, 68, 240);
                GraphicsStub.SetColor(_toggleKnob!, 118, 152, 134, 255);
                GraphicsStub.SetRect(_toggleKnob!, toggleX + ToggleWidth - KnobSize - 2f, toggleY + 2f, KnobSize, KnobSize);
            }
            else if (current.Enabled)
            {
                byte a = _toggleHovered ? (byte)255 : (byte)230;
                GraphicsStub.SetColor(_toggleTrack!, 38, 126, 70, a);
                GraphicsStub.SetColor(_toggleKnob!, 96, 232, 142, 255);
                GraphicsStub.SetRect(_toggleKnob!, toggleX + ToggleWidth - KnobSize - 2f, toggleY + 2f, KnobSize, KnobSize);
            }
            else
            {
                byte a = _toggleHovered ? (byte)255 : (byte)230;
                GraphicsStub.SetColor(_toggleTrack!, 128, 38, 44, a);
                GraphicsStub.SetColor(_toggleKnob!, 232, 86, 92, 255);
                GraphicsStub.SetRect(_toggleKnob!, toggleX + 2f, toggleY + 2f, KnobSize, KnobSize);
            }
        }

        private int ComputeEnabledMask()
        {
            int mask = 0;
            for (int i = 0; i < _registry.Mods.Count; i++)
            {
                if (_registry.Mods[i].Enabled)
                {
                    mask |= 1 << i;
                }
            }

            return mask;
        }

        private object AddRect(float x, float y, float width, float height, float depth, byte r, byte g, byte b, byte a)
        {
            object sprite = GraphicsStub.CreateRect(x, y, width, height, depth, r, g, b, a);
            GraphicsStub.AddSprite(_spriteManager!, sprite);
            return sprite;
        }

        private object AddText(string text, float size, float x, float y, float depth, byte r, byte g, byte b, byte a)
        {
            object sprite = GraphicsStub.CreateText(text, size, x, y, depth, r, g, b, a);
            GraphicsStub.AddSprite(_spriteManager!, sprite);
            return sprite;
        }

        private static bool HitTest(float px, float py, float x, float y, float width, float height)
        {
            return px >= x && px <= x + width && py >= y && py <= y + height;
        }

        private sealed class RowVisual
        {
            public object Background { get; }
            public object Accent { get; }
            public object Dot { get; }
            public object Label { get; }

            public RowVisual(object background, object accent, object dot, object label)
            {
                Background = background;
                Accent = accent;
                Dot = dot;
                Label = label;
            }
        }
    }
}
