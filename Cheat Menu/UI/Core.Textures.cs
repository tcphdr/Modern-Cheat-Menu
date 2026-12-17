/*
 * Modern Cheat Menu
 * Core.Textures.cs
 */

namespace Modern_Cheat_Menu
{
    public partial class Core
    {
        private void CreateTextures()
        {
            try
            {
                _backgroundTexture = CreateRoundedTexture(WindowRadius, _backgroundColor, _borderColor);
                _panelTexture = CreateRoundedTexture(PanelRadius, _panelColor, _borderColor);
                _buttonNormalTexture = CreateRoundedTexture(ControlRadius, new Color(0.18f, 0.18f, 0.24f, 0.8f));
                _buttonHoverTexture = CreateRoundedTexture(ControlRadius, new Color(0.25f, 0.25f, 0.35f, 0.9f));
                _buttonActiveTexture = CreateRoundedTexture(ControlRadius, new Color(0.3f, 0.3f, 0.4f, 1f));
                _inputFieldTexture = CreateRoundedTexture(ControlRadius, _inputFieldColor, _borderColor);
                _inputFieldFocusedTexture = CreateRoundedTexture(ControlRadius, _inputFieldColor, _accentColor);
                _clearTexture = CreateRoundedTexture(ControlRadius, Color.clear);
                _markerTexture = CreateRoundedTexture(6, Color.white, Color.black);
                _categoryTabTexture = _buttonNormalTexture;
                _categoryTabActiveTexture = _buttonActiveTexture;
            }
            catch (Exception ex)
            {
                LoggerInstance.Error($"Error creating textures: {ex.Message}");
            }
        }

        // Rounded square meant to be 9-sliced: the style's border must equal the radius.
        private static Texture2D CreateRoundedTexture(int radius, Color fill, Color? border = null)
        {
            int size = radius * 2 + 2;
            Color edge = border ?? fill;
            var pixels = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float px = x + 0.5f;
                    float py = y + 0.5f;
                    float dx = px - Mathf.Clamp(px, radius, size - radius);
                    float dy = py - Mathf.Clamp(py, radius, size - radius);
                    float depth = radius - Mathf.Sqrt(dx * dx + dy * dy); // Distance inside the edge.

                    Color color = Color.Lerp(edge, fill, Mathf.Clamp01(depth - 0.5f)); // 1px border
                    color.a *= Mathf.Clamp01(depth + 0.5f); // Antialiased corner
                    pixels[y * size + x] = color;
                }
            }

            return CreateUITexture(size, pixels);
        }

        // Draws a shape as an antialiased icon. The test receives coordinates relative to the center.
        private static Texture2D CreateIconTexture(Color color, Func<float, float, bool> isInside)
        {
            const int samples = 4; // Per axis, per pixel.
            var pixels = new Color[IconSize * IconSize];

            for (int y = 0; y < IconSize; y++)
            {
                for (int x = 0; x < IconSize; x++)
                {
                    int hits = 0;
                    for (int s = 0; s < samples * samples; s++)
                    {
                        float px = x + (s % samples + 0.5f) / samples - IconSize / 2f;
                        float py = y + (s / samples + 0.5f) / samples - IconSize / 2f;
                        if (isInside(px, py))
                            hits++;
                    }

                    pixels[y * IconSize + x] = new Color(color.r, color.g, color.b, color.a * hits / (samples * samples));
                }
            }

            return CreateUITexture(IconSize, pixels);
        }

        private static Texture2D CreateUITexture(int size, Color[] pixels)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.hideFlags = HideFlags.HideAndDontSave;
            texture.SetPixels(pixels);
            texture.Apply();
            return texture;
        }

        private void ProtectUIResources()
        {
            Texture2D[] textures =
            {
                _backgroundTexture, _panelTexture, _buttonNormalTexture, _buttonHoverTexture,
                _buttonActiveTexture, _sliderThumbTexture,
                _sliderTrackTexture, _inputFieldTexture, _headerTexture, _categoryTabTexture,
                _categoryTabActiveTexture, _checkmarkTexture, _closeIconTexture,
                _warningTexture, _settingsButtonTexture, _closeButtonTexture,
                _inputFieldFocusedTexture, _clearTexture, _markerTexture
            };
            foreach (Texture2D tex in textures)
                if (tex != null)
                    tex.hideFlags = HideFlags.HideAndDontSave;

            if (_customSkin != null)
                _customSkin.hideFlags = HideFlags.HideAndDontSave;
        }

        private void InitializeStyles()
        {
            try
            {
                _customSkin = ScriptableObject.CreateInstance<GUISkin>();
                _customSkin.box = new GUIStyle(GUI.skin.box);
                _customSkin.button = new GUIStyle(GUI.skin.button);
                _customSkin.label = new GUIStyle(GUI.skin.label);
                _customSkin.textField = new GUIStyle(GUI.skin.textField);
                _customSkin.toggle = new GUIStyle(GUI.skin.toggle);
                _customSkin.window = new GUIStyle(GUI.skin.window);
                _customSkin.horizontalSlider = new GUIStyle(GUI.skin.horizontalSlider);
                _customSkin.horizontalSliderThumb = new GUIStyle(GUI.skin.horizontalSliderThumb);

                // Window style
                _windowStyle = new GUIStyle();
                _windowStyle.normal.background = _backgroundTexture;
                _windowStyle.border = UniformOffset(WindowRadius);
                _windowStyle.padding = new RectOffset(0, 0, 0, 0);
                _windowStyle.margin = new RectOffset(0, 0, 0, 0);

                // Panel style
                _panelStyle = new GUIStyle(GUI.skin.box);
                _panelStyle.normal.background = _panelTexture;
                _panelStyle.border = UniformOffset(PanelRadius);
                _panelStyle.margin = new RectOffset(0, 0, 0, 12);
                _panelStyle.padding = UniformOffset(10);

                // Area below the tabs. No background, so panels stand out against the window.
                _contentStyle = new GUIStyle();
                _contentStyle.margin = UniformOffset(10);
                _contentStyle.padding = UniformOffset(10);

                // Title style
                _titleStyle = new GUIStyle(GUI.skin.label);
                _titleStyle.fontSize = 20;
                _titleStyle.fontStyle = FontStyle.Bold;
                _titleStyle.normal.textColor = _textColor;
                _titleStyle.alignment = TextAnchor.MiddleCenter;
                _titleStyle.margin = new RectOffset(0, 0, 10, 15);

                // Section titles inside panels
                _subHeaderStyle = new GUIStyle(GUI.skin.label);
                _subHeaderStyle.fontSize = 14;
                _subHeaderStyle.fontStyle = FontStyle.Bold;
                _subHeaderStyle.alignment = TextAnchor.MiddleLeft;
                _subHeaderStyle.normal.textColor = _textColor;
                _subHeaderStyle.margin = new RectOffset(4, 4, 4, 8);

                // Button style
                _buttonStyle = new GUIStyle(GUI.skin.button);
                _buttonStyle.normal.background = _buttonNormalTexture;
                _buttonStyle.hover.background = _buttonHoverTexture;
                _buttonStyle.active.background = _buttonActiveTexture;
                _buttonStyle.focused.background = _buttonNormalTexture;
                _buttonStyle.normal.textColor = _textColor;
                _buttonStyle.hover.textColor = Color.white;
                _buttonStyle.fontSize = 12;
                _buttonStyle.alignment = TextAnchor.MiddleCenter;
                _buttonStyle.margin = new RectOffset(5, 5, 2, 2);
                _buttonStyle.padding = new RectOffset(10, 10, 6, 6);
                _buttonStyle.border = UniformOffset(ControlRadius);

                // Icon button styles
                _iconButtonStyle = new GUIStyle(_buttonStyle);
                _iconButtonStyle.normal.background = _clearTexture;
                _iconButtonStyle.focused.background = _clearTexture;
                _iconButtonStyle.padding = UniformOffset((int)(HeaderButtonSize - IconSize) / 2);
                _iconButtonActiveStyle = new GUIStyle(_iconButtonStyle);
                _iconButtonActiveStyle.normal.background = _buttonActiveTexture;
                _iconButtonActiveStyle.hover.background = _buttonActiveTexture;

                // Text field styles
                _inputFieldStyle = CreateInputFieldStyle(_inputFieldTexture);
                _searchBoxStyle = _inputFieldStyle;
                CustomTextField.FocusedStyle = CreateInputFieldStyle(_inputFieldFocusedTexture);

                // Label style
                _labelStyle = new GUIStyle(GUI.skin.label);
                _labelStyle.fontSize = 12;
                _labelStyle.normal.textColor = _textColor;
                _labelStyle.alignment = TextAnchor.MiddleLeft;
                _labelStyle.padding = new RectOffset(5, 5, 2, 2);

                // Player card styles. White, so DrawTintedLabel can color them.
                _cardTextStyle = new GUIStyle(GUI.skin.label);
                _cardTextStyle.fontSize = 11;
                _cardTextStyle.normal.textColor = Color.white;
                _cardTextStyle.alignment = TextAnchor.MiddleCenter;
                _cardTextStyle.wordWrap = false;
                _cardTextStyle.padding = UniformOffset(0);
                _cardTitleStyle = new GUIStyle(_cardTextStyle);
                _cardTitleStyle.fontSize = 13;
                _cardTitleStyle.fontStyle = FontStyle.Bold;

                // Map styles, tinted like the card styles.
                _markerLabelStyle = new GUIStyle(_cardTextStyle);
                _markerLabelStyle.fontStyle = FontStyle.Bold;
                _mapHintStyle = new GUIStyle(_cardTextStyle);
                _mapHintStyle.alignment = TextAnchor.UpperLeft;

                // Notification styles
                _notificationTextStyle = new GUIStyle(GUI.skin.label);
                _notificationTextStyle.fontSize = 12;
                _notificationTextStyle.normal.textColor = _dimTextColor;
                _notificationTextStyle.alignment = TextAnchor.UpperLeft;
                _notificationTextStyle.wordWrap = true;
                _notificationTextStyle.padding = UniformOffset(0);
                _notificationTitleStyle = new GUIStyle(_notificationTextStyle);
                _notificationTitleStyle.fontSize = 13;
                _notificationTitleStyle.fontStyle = FontStyle.Bold;
                _notificationTitleStyle.normal.textColor = _textColor;
                _notificationTitleStyle.wordWrap = false;

                // Item Styles
                _itemNameStyle = new GUIStyle(_labelStyle);
                _itemNameStyle.fontSize = 10;
                _itemNameStyle.alignment = TextAnchor.UpperCenter;
                _itemNameStyle.wordWrap = true;
                _itemNameStyle.clipping = TextClipping.Clip;
                _itemNameStyle.padding = new RectOffset(2, 2, 0, 0);

                // Category styles
                _categoryButtonStyle = new GUIStyle(_buttonStyle);
                _categoryButtonActiveStyle = new GUIStyle(_buttonStyle);
                _categoryButtonActiveStyle.normal.background = _buttonActiveTexture;
                _categoryButtonActiveStyle.hover.background = _buttonActiveTexture;

                // Item button style
                _itemButtonStyle = new GUIStyle(_buttonStyle);
                _itemSelectedStyle = new GUIStyle(_itemButtonStyle);
                _itemSelectedStyle.normal.background = _buttonActiveTexture;
                _itemSelectedStyle.hover.background = _buttonActiveTexture;

                _stylesInitialized = true;
            }
            catch (Exception ex)
            {
                LoggerInstance.Error($"Error initializing styles: {ex}");
            }
        }

        private static RectOffset UniformOffset(int size)
        {
            return new RectOffset(size, size, size, size);
        }

        private GUIStyle CreateInputFieldStyle(Texture2D background)
        {
            var style = new GUIStyle();
            foreach (var state in new[] { style.normal, style.hover, style.active, style.focused })
            {
                state.background = background;
                state.textColor = _textColor;
            }
            style.border = UniformOffset(ControlRadius);
            style.padding = new RectOffset(8, 8, 3, 3);
            style.fontSize = 13;
            style.alignment = TextAnchor.MiddleLeft;
            style.clipping = TextClipping.Clip;
            return style;
        }

        private void CreateButtonTextures()
        {
            var iconColor = new Color(0.85f, 0.85f, 0.85f, 1f);

            // Gear: a ring with eight teeth.
            _settingsButtonTexture = CreateIconTexture(iconColor, (x, y) =>
            {
                float distance = Mathf.Sqrt(x * x + y * y);
                if (distance < 2.8f || distance > 8.4f)
                    return false;
                if (distance <= 6f)
                    return true;

                float angle = Mathf.Atan2(y, x) * Mathf.Rad2Deg + 360f;
                float offsetFromTooth = Mathf.Abs((angle + 22.5f) % 45f - 22.5f);
                return offsetFromTooth < 11f;
            });

            // X: two diagonal strokes.
            _closeButtonTexture = CreateIconTexture(iconColor, (x, y) =>
                Mathf.Max(Mathf.Abs(x), Mathf.Abs(y)) < 6f &&
                Mathf.Min(Mathf.Abs(x - y), Mathf.Abs(x + y)) < 1.5f);
        }
    }
}
