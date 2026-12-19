/*
 * Modern Cheat Menu
 * Core.Window.cs
 */

namespace Modern_Cheat_Menu
{
    public class CustomTextField
    {
        private string _value;
        private GUIStyle _style;
        private bool _isFocused;
        private int _id;
        private static int _nextId = 1000;
        private int _lastInputFrame = -1;
        private char _lastInputChar;

        // Static field to track the currently focused text field
        private static CustomTextField _currentlyFocusedField = null;

        public static bool AnyFocused => _currentlyFocusedField != null;

        public static void ClearFocus()
        {
            if (_currentlyFocusedField != null)
                _currentlyFocusedField._isFocused = false;
            _currentlyFocusedField = null;
        }

        // Replaces the field's own style while it has focus.
        public static GUIStyle FocusedStyle { get; set; }

        public string Value
        {
            get => _value;
            set => _value = value ?? "";
        }

        public CustomTextField(string initialValue = "", GUIStyle style = null)
        {
            _value = initialValue ?? "";
            _style = style ?? GUI.skin.textField;
            _id = _nextId++;
        }

        public string Draw(Rect position)
        {
            return Draw(position, _value, _style);
        }

        public string Draw(Rect position, string text, GUIStyle style)
        {
            Event current = Event.current;
            int controlID = GUIUtility.GetControlID(FocusType.Keyboard);

            // Handle focus
            switch (current.type)
            {
                case EventType.MouseDown:
                    if (position.Contains(current.mousePosition))
                    {
                        // Unfocus any previously focused field
                        if (_currentlyFocusedField != null && _currentlyFocusedField != this)
                        {
                            _currentlyFocusedField._isFocused = false;
                        }

                        // Focus this field
                        GUIUtility.keyboardControl = controlID;
                        _isFocused = true;
                        _currentlyFocusedField = this;
                        current.Use();
                    }
                    else if (_isFocused)
                    {
                        // Clicked outside, unfocus this field
                        _isFocused = false;
                        if (_currentlyFocusedField == this)
                        {
                            _currentlyFocusedField = null;
                        }
                    }
                    break;

                case EventType.KeyDown:
                    if (_isFocused && GUIUtility.keyboardControl == controlID)
                    {
                        switch (current.keyCode)
                        {
                            case KeyCode.Backspace:
                                if (_value.Length > 0)
                                {
                                    _value = _value.Substring(0, _value.Length - 1);
                                    current.Use();
                                }
                                break;

                            case KeyCode.Return:
                            case KeyCode.KeypadEnter:
                            case KeyCode.Escape:
                                _isFocused = false;
                                GUIUtility.keyboardControl = 0;
                                _currentlyFocusedField = null;
                                current.Use();
                                break;
                        }
                    }

                    // Characters arrive on KeyDown; using a Layout event breaks the rest of the layout pass.
                    if (current.type == EventType.KeyDown && _isFocused && _currentlyFocusedField == this)
                    {
                        HandleTextInput(current);
                    }
                    break;
            }

            // Draw the field and its text with cursor
            string displayText = _value;
            if (_isFocused && (Time.time % 1f) < 0.5f)
            {
                displayText += "|"; // Blinking cursor
            }

            GUI.Box(position, displayText, _isFocused ? FocusedStyle ?? style : style);

            return _value;
        }

        private void HandleTextInput(Event current)
        {
            char c = current.character;
            if (c == '\0' || char.IsControl(c))
                return;

            // IMGUI can run the window function more than once per event; skip a same-frame repeat.
            if (Time.frameCount != _lastInputFrame || c != _lastInputChar)
            {
                _value += c;
                _lastInputFrame = Time.frameCount;
                _lastInputChar = c;
            }

            current.Use();
        }

        public string DrawLayout(GUILayoutOption[] options = null)
        {
            Rect rect = GUILayoutUtility.GetRect(40, 20, options ?? new GUILayoutOption[0]);
            return Draw(rect);
        }

        public static implicit operator string(CustomTextField textField)
        {
            return textField.Value;
        }
    }

    public partial class Core
    {
        private MelonPreferences_Category _settingsCategory;
        private MelonPreferences_Entry<float> _uiScaleEntry;
        private MelonPreferences_Entry<float> _uiOpacityEntry;
        private MelonPreferences_Entry<bool> _enableAnimationsEntry;
        private Texture2D _settingsButtonTexture;
        private Texture2D _closeButtonTexture;

        private GUIStyle GetTextureStyle(Texture tex)
        {
            if (_textureStyles.TryGetValue(tex, out var cached) && cached != null)
                return cached;
            var style = new GUIStyle();
            style.normal.background = tex as Texture2D;
            style.border = new RectOffset(0, 0, 0, 0);
            style.padding = new RectOffset(0, 0, 0, 0);
            style.margin = new RectOffset(0, 0, 0, 0);
            _textureStyles[tex] = style;
            return style;
        }


        private void ToggleUI(bool visible)
        {
            LoggerInstance.Msg($"Toggling UI visibility: {visible}");
            _uiVisible = visible;
            ResetTooltip();
            CustomTextField.ClearFocus();

            if (visible)
            {
                _fadeInProgress = 0f;
                togglePlayerControllable(false);
            }

            else
            {
                togglePlayerControllable(true);
            }
        }

        public override void OnGUI()
        {
            if (!_isInitialized)
                return;

            if (!_needsTextureRecreation && !_needsStyleRecreation && (_backgroundTexture == null || _customSkin == null))
            {
                _needsTextureRecreation = true;
                _needsStyleRecreation = true;
            }

            if (_needsTextureRecreation)
            {
                CreateTextures();
                CreateButtonTextures();
                ProtectUIResources();
                _needsStyleRecreation = true;
                _needsTextureRecreation = false;
            }

            if (_needsStyleRecreation)
            {
                InitializeStyles();
                ProtectUIResources();
                _stylesInitialized = true;
                _needsStyleRecreation = false;
            }

            if (_activeNotifications.Count > 0)
            {
                DrawNotifications();
            }

            if (_freeCamEnabled && !_uiVisible)
            {
                DrawFreecamOverlay();
            }

            if (!_uiVisible)
                return;

            if (!_stylesInitialized)
            {
                InitializeStyles();
            }

            GUI.skin = _customSkin;

            Color originalColor = GUI.color;
            GUI.color = new Color(1, 1, 1, _fadeInProgress);

            // Opacity only affects backgrounds, so text and icons stay readable.
            Color originalBackgroundColor = GUI.backgroundColor;
            GUI.backgroundColor = new Color(1, 1, 1, _uiOpacity);

            Matrix4x4 originalMatrix = GUI.matrix;
            if (_uiScale != 1.0f)
            {
                Vector2 center = new Vector2(Screen.width / 2, Screen.height / 2);
                GUI.matrix = Matrix4x4.TRS(center, Quaternion.identity, new Vector3(_uiScale, _uiScale, 1)) * Matrix4x4.TRS(-center, Quaternion.identity, Vector3.one);
            }

            ClampWindowToScreen();

            // Re-set by ShowItemTooltip during this pass only if an item is hovered.
            _showTooltip = false;

            _windowRect = GUI.Window(0, _windowRect, DelegateSupport.ConvertDelegate<GUI.WindowFunction>(DrawWindow), "", _windowStyle);

            if (!_showTooltip)
            {
                ResetTooltip();
            }
            else if (_tooltipTimer > 0.5f)
            {
                Vector2 mousePos = Event.current.mousePosition;
                float tooltipWidth = 250;
                float tooltipHeight = GUI.skin.box.CalcHeight(new GUIContent(_currentTooltip), tooltipWidth);

                float tooltipX = mousePos.x + 20;
                if (tooltipX + tooltipWidth > Screen.width)
                    tooltipX = Screen.width - tooltipWidth - 10;

                float tooltipY = mousePos.y + 20;
                if (tooltipY + tooltipHeight > Screen.height)
                    tooltipY = mousePos.y - tooltipHeight - 10;

                Rect tooltipRect = new Rect(tooltipX, tooltipY, tooltipWidth, tooltipHeight);
                GUI.Box(tooltipRect, _currentTooltip, _tooltipStyle ?? GUI.skin.box);
            }

            GUI.matrix = originalMatrix;
            GUI.color = originalColor;
            GUI.backgroundColor = originalBackgroundColor;

            if (Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Escape)
            {
                if (_showSettings)
                {
                    _showSettings = false;
                }

                else
                {
                    ToggleUI(false);
                }
                Event.current.Use();
            }
        }

        private void SafeDrawTexture(Rect rect, Texture tex, ScaleMode mode = ScaleMode.StretchToFill, bool alphaBlend = true)
        {
            if (tex == null)
                return;

            if (!_drawTextureStubbed)
            {
                try
                {
                    GUI.DrawTexture(rect, tex, mode, alphaBlend);
                    return;
                }
                catch (NotSupportedException)
                {
                    _drawTextureStubbed = true;
                    LoggerInstance.Warning("[Draw] GUI.DrawTexture is stubbed, falling back to GUI.Box");
                }
            }

            Rect target = rect;
            if (mode != ScaleMode.StretchToFill && tex.width > 0 && tex.height > 0)
            {
                float texAspect = (float)tex.width / tex.height;
                float rectAspect = rect.width / rect.height;
                if (mode == ScaleMode.ScaleToFit)
                {
                    if (texAspect > rectAspect)
                    {
                        float h = rect.width / texAspect;
                        target = new Rect(rect.x, rect.y + (rect.height - h) / 2f, rect.width, h);
                    }
                    else
                    {
                        float w = rect.height * texAspect;
                        target = new Rect(rect.x + (rect.width - w) / 2f, rect.y, w, rect.height);
                    }
                }
            }

            // The texture is drawn as a background here, so keep the menu opacity from fading it.
            Color originalBackgroundColor = GUI.backgroundColor;
            GUI.backgroundColor = Color.white;
            GUI.Box(target, GUIContent.none, GetTextureStyle(tex));
            GUI.backgroundColor = originalBackgroundColor;
        }

        private Texture2D CreateReadableTexture(Texture sourceTexture)
        {
            if (sourceTexture == null) return null;

            try
            {
                // Get dimensions
                int width = sourceTexture.width;
                int height = sourceTexture.height;

                // Create render texture
                RenderTexture renderTex = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32);

                // Copy source texture to render texture
                Graphics.Blit(sourceTexture, renderTex);

                // Create result texture
                Texture2D result = new Texture2D(width, height, TextureFormat.RGBA32, false);

                // Save active render texture
                RenderTexture previous = RenderTexture.active;
                RenderTexture.active = renderTex;

                // Read pixels
                result.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                result.Apply();

                // Restore active render texture
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(renderTex);

                return result;
            }
            catch (Exception ex)
            {
                LoggerInstance.Error($"Error creating readable texture: {ex.Message}");
                return null;
            }
        }

        private void DrawWindow(int windowId)
        {
            try
            {
                GUI.backgroundColor = new Color(1, 1, 1, _uiOpacity);
                DrawHeaderWithTexturedButtons();

                GUILayout.BeginVertical(GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
                GUILayout.Space(HeaderHeight);
                GUILayout.BeginHorizontal();

                try
                {
                    for (int i = 0; i < _categories.Count; i++)
                    {
                        var style = i == _selectedCategoryIndex && !_showSettings ?
                        _categoryButtonActiveStyle : _categoryButtonStyle;

                        if (GUILayout.Button(_categories[i].Name, style, GUILayout.ExpandWidth(true)))
                        {
                            _selectedCategoryIndex = i;
                            _scrollPosition = Vector2.zero;
                            _showSettings = false;
                            CustomTextField.ClearFocus();
                        }
                    }
                }

                finally
                {
                    GUILayout.EndHorizontal();
                }

                GUILayout.BeginVertical(_contentStyle, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));

                try
                {
                    if (_showSettings)
                    {
                        DrawSettingsPanel();
                    }

                    else
                    {
                        DrawSelectedCategory();
                    }
                }

                finally
                {
                    GUILayout.EndVertical();
                }

                HandleWindowDragging();

                GUILayout.EndVertical();
            }

            catch (System.Exception ex)
            {
                LoggerInstance.Error($"Window draw error: {ex}");
                GUILayout.EndVertical();
            }
        }

        private void DrawSelectedCategory()
        {
            if (_selectedCategoryIndex < 0 || _selectedCategoryIndex >= _categories.Count)
                return;

            var category = _categories[_selectedCategoryIndex];

            switch (category.Name)
            {
                case "Item Manager":
                    DrawItemManager();
                    break;
                case "Online":
                    DrawOnlinePlayers();
                    break;
                case "Teleport Manager":
                    DrawTeleportManager();
                    break;
                default:
                    DrawCommandCategory(category);
                    break;
            }
        }

        private void DrawHeaderWithTexturedButtons()
        {
            GUI.Label(new Rect(0, 0, _windowRect.width, HeaderHeight), ModInfo.Name, _titleStyle ?? GUI.skin.label);

            float buttonY = (HeaderHeight - HeaderButtonSize) / 2f;
            Rect closeRect = new Rect(_windowRect.width - HeaderButtonSize - 10f, buttonY, HeaderButtonSize, HeaderButtonSize);
            Rect settingsRect = new Rect(closeRect.x - HeaderButtonSize - 4f, buttonY, HeaderButtonSize, HeaderButtonSize);

            var settingsStyle = _showSettings ? _iconButtonActiveStyle : _iconButtonStyle;
            if (_settingsButtonTexture != null && GUI.Button(settingsRect, _settingsButtonTexture, settingsStyle ?? GUIStyle.none))
            {
                _showSettings = !_showSettings;
            }

            if (_closeButtonTexture != null && GUI.Button(closeRect, _closeButtonTexture, _iconButtonStyle ?? GUIStyle.none))
            {
                ToggleUI(false);
            }
        }

        private void DrawCommandCategory(CommandCategory category)
        {
            try
            {
                if (category.Name == "Player Exploits")
                {
                    DrawPlayerExploitsUI(category);
                    return;
                }

                float windowWidth = _windowRect.width - 40f;

                _scrollPosition = GUI.BeginScrollView(new Rect(20, 100, windowWidth, _windowRect.height - 150), _scrollPosition, new Rect(0, 0, windowWidth - 20, category.Commands.Count * 100f));

                float yOffset = 0f;

                foreach (var command in category.Commands)
                {
                    Rect commandRect = new Rect(0, yOffset, windowWidth - 40f, 90f);
                    GUI.Box(commandRect, "", _panelStyle);

                    GUI.Label(
                        new Rect(commandRect.x + 10f, commandRect.y + 5f, 200f, 25f),
                            command.Name,
                            _commandLabelStyle ?? _labelStyle
                    );

                    float paramX = commandRect.x + 220f;

                    if (command.Parameters.Count > 0)
                    {
                        foreach (var param in command.Parameters)
                        {
                            Rect paramRect = new Rect(paramX, commandRect.y + 5f, 120f, 25f);

                            if (param.Type == ParameterType.Input)
                            {
                                string paramKey = $"param_{command.Name}_{param.Name}";

                                if (!_textFields.TryGetValue(paramKey, out var textField))
                                {
                                    textField = new CustomTextField(param.Value ?? "", _inputFieldStyle ?? GUI.skin.textField);
                                    _textFields[paramKey] = textField;
                                }
                                param.Value = textField.Draw(paramRect);
                            }

                            else if (param.Type == ParameterType.Dropdown)
                            {
                                if (GUI.Button(paramRect, param.Value ?? "Select", _buttonStyle))
                                {
                                    ShowDropdownMenu(param);
                                }
                            }
                            paramX += 130f;
                        }
                    }

                    Rect executeRect = new Rect(paramX, commandRect.y + 5f, 120f, 25f);

                    if (GUI.Button(executeRect, "Execute", _buttonStyle))
                    {
                        ExecuteCommand(command);
                    }


                    if (!string.IsNullOrEmpty(command.Description))
                    {
                        GUI.Label(
                            new Rect(commandRect.x + 10f, commandRect.y + 35f, windowWidth - 60f, 50f),
                                command.Description,
                                _tooltipStyle ?? GUI.skin.label
                        );
                    }
                    yOffset += 100f;
                }

                GUI.EndScrollView();
            }
            catch (System.Exception ex)
            {
                LoggerInstance.Error($"Error in DrawCommandCategory: {ex}");
            }
        }

        private void DrawItemButton(string itemName, Rect buttonRect)
        {
            if (string.IsNullOrEmpty(itemName) || !_itemDictionary.ContainsKey(itemName))
                return;
            string itemId = _itemDictionary[itemName];
            bool isSelected = _selectedItemId == itemId;
            var style = isSelected ? _itemSelectedStyle : _itemButtonStyle;
            style = style ?? _buttonStyle;
            if (GUI.Button(buttonRect, GUIContent.none, style))
            {
                _selectedItemId = itemId;
            }
            float labelH = 28f;
            if (_itemIcons.TryGetValue(itemId, out var iconTex) && iconTex != null)
            {
                float pad = 6f;
                float iconSize = Mathf.Min(buttonRect.width - pad * 2, buttonRect.height - labelH - pad);
                Rect iconRect = new Rect(
                    buttonRect.x + (buttonRect.width - iconSize) / 2f,
                                         buttonRect.y + pad,
                                         iconSize,
                                         iconSize
                );
                SafeDrawTexture(iconRect, iconTex, ScaleMode.ScaleToFit, true);
            }
            Rect labelRect = new Rect(buttonRect.x + 3f, buttonRect.yMax - labelH, buttonRect.width - 6f, labelH - 3f);
            GUI.Label(labelRect, itemName, _itemNameStyle ?? _labelStyle);
            if (_itemListHovered && buttonRect.Contains(Event.current.mousePosition))
            {
                ShowItemTooltip(itemName, buttonRect);
            }
        }

        private void DrawItemCategoryBar(Rect barRect)
        {
            if (_itemCategoryStyle == null)
            {
                _itemCategoryStyle = new GUIStyle(_buttonStyle ?? GUI.skin.button);
                _itemCategoryStyle.fontSize = 12;
                _itemCategoryStyle.alignment = TextAnchor.MiddleCenter;
                _itemCategoryStyle.wordWrap = false;
                _itemCategoryStyle.clipping = TextClipping.Overflow;
                _itemCategoryStyle.padding = new RectOffset(8, 8, 4, 4);
                _itemCategoryActiveStyle = new GUIStyle(_itemCategoryStyle);
                if (_buttonActiveTexture != null)
                    _itemCategoryActiveStyle.normal.background = _buttonActiveTexture;
            }
            var present = new List<int> { -1 };
            var seen = new HashSet<int>();
            foreach (var kvp in _itemCategories)
            {
                int c = (int)kvp.Value;
                if (seen.Add(c)) present.Add(c);
            }
            present.Sort();
            float spacing = 4f;
            float rowSpacing = 4f;
            float rowHeight = (barRect.height - rowSpacing) / 2f;
            float x = 0f;
            int row = 0;
            for (int i = 0; i < present.Count; i++)
            {
                int c = present[i];
                string label = c < 0 ? "All" : ((EItemCategory)c).ToString();
                float w = Mathf.Max(_itemCategoryStyle.CalcSize(new GUIContent(label)).x + 4f, 52f);
                if (x > 0f && x + w > barRect.width)
                {
                    x = 0f;
                    row++;
                }
                var style = (c == _selectedItemCategoryIndex) ? _itemCategoryActiveStyle : _itemCategoryStyle;
                Rect btnRect = new Rect(barRect.x + x, barRect.y + row * (rowHeight + rowSpacing), w, rowHeight);
                if (GUI.Button(btnRect, label, style))
                {
                    _selectedItemCategoryIndex = c;
                    _itemScrollPosition = Vector2.zero;
                }
                x += w + spacing;
            }
        }

        private List<string> ApplyCategoryFilter(List<string> items)
        {
            if (_selectedItemCategoryIndex < 0)
                return items;
            var cat = (EItemCategory)_selectedItemCategoryIndex;
            var result = new List<string>();
            foreach (var n in items)
            {
                if (_itemDictionary.TryGetValue(n, out var id) &&
                    _itemCategories.TryGetValue(id, out var c) &&
                    c == cat)
                    result.Add(n);
            }
            return result;
        }

        private Texture2D SpriteToTexture2D(Sprite sprite)
        {
            if (sprite == null) return null;
            try
            {
                Texture2D srcTex = sprite.texture;
                if (srcTex == null) return null;
                Rect tr = sprite.textureRect;
                int w = Mathf.RoundToInt(tr.width);
                int h = Mathf.RoundToInt(tr.height);
                if (w <= 0 || h <= 0) return null;
                RenderTexture rt = RenderTexture.GetTemporary(srcTex.width, srcTex.height, 0, RenderTextureFormat.ARGB32);
                Graphics.Blit(srcTex, rt);
                RenderTexture prev = RenderTexture.active;
                RenderTexture.active = rt;
                Texture2D result = new Texture2D(w, h, TextureFormat.RGBA32, false);
                result.ReadPixels(new Rect(tr.x, tr.y, w, h), 0, 0);
                result.Apply();
                RenderTexture.active = prev;
                RenderTexture.ReleaseTemporary(rt);
                return result;
            }
            catch (Exception ex)
            {
                LoggerInstance.Error($"SpriteToTexture2D failed: {ex.Message}");
                return null;
            }
        }

        private void ShowItemTooltip(string itemName, Rect hoverRect)
        {
            string itemId = _itemDictionary[itemName];
            string tooltip = $"Item: {itemName}\nID: {itemId}";

            // Restart the hover delay only when the hovered item changes.
            if (tooltip != _currentTooltip)
            {
                _currentTooltip = tooltip;
                _tooltipTimer = 0f;
            }

            _tooltipPosition = new Vector2(hoverRect.xMax + 10, hoverRect.y);
            _showTooltip = true;
        }

        private void ResetTooltip()
        {
            _showTooltip = false;
            _currentTooltip = "";
            _tooltipTimer = 0f;
        }

        private const float SettingsLabelWidth = 170f;

        // Draws a label with an On/Off button and returns the new value.
        private bool DrawToggleRow(string label, bool value)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, GUILayout.Width(SettingsLabelWidth));
            if (GUILayout.Button(value ? "On" : "Off", value ? _itemSelectedStyle : _buttonStyle, GUILayout.Width(80)))
            {
                value = !value;
            }
            GUILayout.EndHorizontal();
            return value;
        }

        private void DrawSettingsPanel()
        {
            try
            {
                // Create scrollview for settings
                _settingsScrollPosition = GUILayout.BeginScrollView(_settingsScrollPosition);

                // Settings content - now organized in sections
                // Visual Settings Section
                GUILayout.BeginVertical(_panelStyle);
                GUILayout.Label("Visual Settings", _subHeaderStyle ?? _labelStyle);

                // UI Scale slider
                GUILayout.BeginHorizontal();
                GUILayout.Label("UI Scale:", GUILayout.Width(SettingsLabelWidth));
                float shownScale = _pendingUiScale ?? _uiScale;
                float newScale = GUILayout.HorizontalSlider(shownScale, 0.7f, 1.5f, _sliderStyle ?? GUI.skin.horizontalSlider,
                                                            _sliderThumbStyle ?? GUI.skin.horizontalSliderThumb, GUILayout.Width(200));
                if (newScale != shownScale)
                {
                    _pendingUiScale = newScale;
                }

                // Applied on release: rescaling mid-drag would move the slider under the mouse.
                if (_pendingUiScale.HasValue && !Input.GetMouseButton(0))
                {
                    _uiScale = _pendingUiScale.Value;
                    _pendingUiScale = null;
                }
                GUILayout.Label($"{newScale:F2}x", GUILayout.Width(50));
                GUILayout.EndHorizontal();

                // UI Opacity slider
                GUILayout.BeginHorizontal();
                GUILayout.Label("UI Opacity:", GUILayout.Width(SettingsLabelWidth));
                float newOpacity = GUILayout.HorizontalSlider(_uiOpacity, 0.5f, 1.0f, _sliderStyle ?? GUI.skin.horizontalSlider,
                                                              _sliderThumbStyle ?? GUI.skin.horizontalSliderThumb, GUILayout.Width(200));
                if (newOpacity != _uiOpacity)
                {
                    _uiOpacity = newOpacity;
                }
                GUILayout.Label($"{(int)(_uiOpacity * 100)}%", GUILayout.Width(50));
                GUILayout.EndHorizontal();

                GUILayout.Space(10);

                // Toggle settings
                _enableAnimations = DrawToggleRow("Enable Animations:", _enableAnimations);
                GUILayout.EndVertical();

                GUILayout.BeginVertical(_panelStyle);
                GUILayout.Label("Features", _subHeaderStyle ?? _labelStyle);
                bool newExplosionState = DrawToggleRow("Explosion At Crosshair:", _explosionAtCrosshairEnabled);
                if (newExplosionState != _explosionAtCrosshairEnabled)
                {
                    _explosionAtCrosshairEnabled = newExplosionState;
                    ShowNotification("Feature", newExplosionState ? "Explosion at crosshair enabled" : "Explosion at crosshair disabled", NotificationType.Info);
                }
                GUILayout.EndVertical();

                // Keybind Settings Section
                GUILayout.BeginVertical(_panelStyle);
                GUILayout.Label("Keyboard Shortcuts", _subHeaderStyle ?? _labelStyle);

                // Menu Toggle Key
                GUILayout.BeginHorizontal();
                GUILayout.Label("Menu Toggle Key:", GUILayout.Width(SettingsLabelWidth));
                string menuKeyText = _isCapturingKey && _currentKeyCaptureEntry == _menuToggleKeyEntry ?
                "Press any key..." : _menuToggleKeyEntry.Value;
                GUILayout.Label(menuKeyText, GUILayout.Width(100));

                if (GUILayout.Button("Change", _buttonStyle, GUILayout.Width(80)))
                {
                    StartCaptureKeybind(_menuToggleKeyEntry);
                }
                GUILayout.EndHorizontal();

                // Explosion Key
                GUILayout.BeginHorizontal();
                GUILayout.Label("Explosion Key:", GUILayout.Width(SettingsLabelWidth));
                string explosionKeyText = _isCapturingKey && _currentKeyCaptureEntry == _explosionKeyEntry ?
                "Press any key..." : _explosionKeyEntry.Value;
                GUILayout.Label(explosionKeyText, GUILayout.Width(100));

                if (GUILayout.Button("Change", _buttonStyle, GUILayout.Width(80)))
                {
                    StartCaptureKeybind(_explosionKeyEntry);
                }
                GUILayout.EndHorizontal();

                GUILayout.EndVertical();

                // About section
                GUILayout.BeginVertical(_panelStyle);
                GUILayout.Label("About", _subHeaderStyle ?? _labelStyle);
                GUILayout.Label($"{ModInfo.Name} - {ModInfo.Version}");
                GUILayout.Label($"by {ModInfo.Author}");

                // HWID Information
                GUILayout.Space(10);
                GUILayout.Label("HWID Spoofer", _subHeaderStyle ?? _labelStyle);
                GUILayout.Label($"Current HWID: {_generatedHwid}");

                if (GUILayout.Button("Generate New HWID", _buttonStyle, GUILayout.Width(150)))
                {
                    GenerateNewHWID(null);
                }
                GUILayout.EndVertical();

                GUILayout.BeginHorizontal();
                if (GUILayout.Button("Generate Debug Info", _buttonStyle, GUILayout.Width(150)))
                {
                    GenerateDebugInfoCommand(null);
                }
                GUILayout.EndHorizontal();

                GUILayout.Space(15);

                // Action buttons
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("Save Settings", _buttonStyle, GUILayout.Width(150)))
                {
                    SaveSettings();
                }

                if (GUILayout.Button("Reset Settings", _buttonStyle, GUILayout.Width(150)))
                {
                    // Reset to defaults
                    _uiScale = 1.0f;
                    _uiOpacity = 0.95f;
                    _enableAnimations = true;

                    ShowNotification("Settings Reset", "All settings have been reset to defaults", NotificationType.Info);
                }
                GUILayout.EndHorizontal();

                GUILayout.EndScrollView();
            }
            catch (Exception ex)
            {
                LoggerInstance.Error($"Error drawing settings panel: {ex.Message}");
            }
        }

        // Mouse position on screen, with the UI scale undone to match _windowRect.
        private Vector2 GetScreenMousePosition()
        {
            Vector2 mouse = new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y);
            Vector2 center = new Vector2(Screen.width / 2, Screen.height / 2);
            return center + (mouse - center) / _uiScale;
        }

        private void ClampWindowToScreen()
        {
            _windowRect.x = ClampToScreen(_windowRect.x, _windowRect.width, Screen.width);
            _windowRect.y = ClampToScreen(_windowRect.y, _windowRect.height, Screen.height);
        }

        // The window is scaled around the screen center, so its limits depend on the scale.
        // If it doesn't fit, the top left corner stays visible to keep the header reachable.
        private float ClampToScreen(float position, float size, float screenSize)
        {
            float center = screenSize / 2f;
            float min = center - center / _uiScale;
            float max = center + center / _uiScale - size;
            return Mathf.Clamp(position, min, Mathf.Max(min, max));
        }

        private void HandleWindowDragging()
        {
            try
            {
                Rect dragRect = new Rect(0, 0, _windowRect.width, HeaderHeight);
                Event current = Event.current;

                if (current.type == EventType.MouseDown && current.button == 0 && dragRect.Contains(current.mousePosition))
                {
                    _isDragging = true;
                    _dragOffset = GetScreenMousePosition() - new Vector2(_windowRect.x, _windowRect.y);
                    current.Use();
                }

                else if (_isDragging && current.type == EventType.MouseUp)
                {
                    _isDragging = false;
                    SaveWindowPosition();
                    current.Use();
                }

                else if (_isDragging)
                {
                    // Event.mousePosition is relative to the window, so it would shift as the window moves.
                    Vector2 position = GetScreenMousePosition() - _dragOffset;
                    _windowRect.x = position.x;
                    _windowRect.y = position.y;
                    ClampWindowToScreen();

                    GUI.changed = true;

                    if (current.type == EventType.MouseDrag)
                    {
                        current.Use();
                    }

                    if (!Input.GetMouseButton(0))
                    {
                        _isDragging = false;
                        _menuPosXEntry.Value = _windowRect.x;
                        _menuPosYEntry.Value = _windowRect.y;
                        _settingsCategory.SaveToFile();
                    }
                }
            }

            catch (Exception ex)
            {
                LoggerInstance.Error($"Window dragging error: {ex.Message}");
                _isDragging = false;
            }
        }

        private void DrawOnlinePlayers()
        {
            try
            {
                RefreshPlayersIfStale();

                float contentWidth = _windowRect.width - ContentMargin * 2f;

                if (GUI.Button(new Rect(ContentMargin, ContentTop, 150f, RowHeight), "Refresh Players", _buttonStyle))
                {
                    RefreshOnlinePlayers();
                    _lastPlayerRefreshTime = Time.time;
                    ShowNotification("Online", "Player list refreshed", NotificationType.Info);
                }
                GUI.Label(new Rect(ContentMargin + 160f, ContentTop, 150f, RowHeight), $"Total Players: {_onlinePlayers.Count}", _labelStyle);

                Rect actionsRect = new Rect(ContentMargin, _windowRect.height - ContentMargin - RowHeight, contentWidth, RowHeight);
                float listY = ContentTop + RowHeight + 10f;
                // One full row of cards, plus part of the next to show there is more to scroll to.
                float listHeight = _onlinePlayers.Count > PlayerCardColumns ? PlayerCardHeight + 50f : PlayerCardHeight;
                DrawPlayerCards(new Rect(ContentMargin, listY, contentWidth, listHeight));

                float mapY = listY + listHeight + 10f;
                DrawMap(new Rect(ContentMargin, mapY, contentWidth, actionsRect.y - 10f - mapY), _playerMapView, false, out _);
                DrawLobbyActions(actionsRect);
            }
            catch (Exception ex)
            {
                LoggerInstance.Error($"Error in DrawOnlinePlayers: {ex}");
            }
        }

        private void RefreshPlayersIfStale()
        {
            if (Time.time - _lastPlayerRefreshTime > PLAYER_REFRESH_INTERVAL)
            {
                RefreshOnlinePlayers();
                _lastPlayerRefreshTime = Time.time;
            }
        }

        private const int PlayerCardColumns = 4;
        private const float PlayerCardHeight = 172f;

        private void DrawPlayerCards(Rect listRect)
        {
            if (_onlinePlayers.Count == 0)
            {
                GUI.Label(new Rect(listRect.x, listRect.y, listRect.width, RowHeight), "No players found. Try refreshing the list.", _labelStyle);
                return;
            }

            const float spacing = 12f;
            float rowWidth = listRect.width - 20f; // Reserved for the scrollbar.
            float cardWidth = (rowWidth - spacing * (PlayerCardColumns - 1)) / PlayerCardColumns;
            int rows = Mathf.CeilToInt((float)_onlinePlayers.Count / PlayerCardColumns);

            _playerScrollPosition = GUI.BeginScrollView(listRect, _playerScrollPosition, new Rect(0f, 0f, rowWidth, rows * (PlayerCardHeight + spacing) - spacing));

            for (int i = 0; i < _onlinePlayers.Count; i++)
            {
                var playerInfo = _onlinePlayers[i];
                if (playerInfo == null || playerInfo.Player == null)
                    continue;

                DrawPlayerCard(new Rect(i % PlayerCardColumns * (cardWidth + spacing), i / PlayerCardColumns * (PlayerCardHeight + spacing), cardWidth, PlayerCardHeight), playerInfo);
            }

            GUI.EndScrollView();
        }

        private void DrawPlayerCard(Rect cardRect, OnlinePlayerInfo playerInfo)
        {
            GUI.Box(cardRect, "", _panelStyle);

            float x = cardRect.x + PanelPadding;
            float y = cardRect.y + PanelPadding;
            float width = cardRect.width - PanelPadding * 2f;

            string name = playerInfo.IsLocal ? $"{playerInfo.Name} (YOU)" : playerInfo.Name;
            DrawTintedLabel(new Rect(x, y, width, 20f), name, _cardTitleStyle, playerInfo.IsLocal ? _accentColor : _textColor);

            bool isAlive = playerInfo.Health != null && playerInfo.Health.IsAlive;
            DrawTintedLabel(new Rect(x, y + 20f, width, 18f), isAlive ? "ALIVE" : "DEAD", _cardTextStyle, isAlive ? _secondaryAccentColor : _dangerColor);

            if (playerInfo.Health != null)
            {
                DrawHealthBar(new Rect(x, y + 43f, width, 6f), playerInfo.Health.CurrentHealth / (float)PlayerHealth.MaxHealth);
            }

            DrawTintedLabel(new Rect(x, y + 54f, width, 18f), $"Steam ID: {playerInfo.SteamID}", _cardTextStyle, _dimTextColor);

            if (playerInfo.IsLocal)
                return;

            const float gap = 6f;
            float buttonWidth = (width - gap) / 2f;
            float rightX = x + buttonWidth + gap;
            float row2Y = cardRect.yMax - PanelPadding - RowHeight;
            float row1Y = row2Y - gap - RowHeight;

            if (GUI.Button(new Rect(x, row1Y, buttonWidth, RowHeight), "Kill", _buttonStyle))
            {
                ServerExecuteKillPlayer(playerInfo.Player);
                ShowNotification("Player", $"Killed {playerInfo.Name}", NotificationType.Success);
            }

            if (GUI.Button(new Rect(rightX, row1Y, buttonWidth, RowHeight), "Explode", _buttonStyle))
            {
                CreateServerSideExplosion(playerInfo.Player.transform.position, 100f, 5f);
                ShowNotification("Player", $"Exploded {playerInfo.Name}", NotificationType.Success);
            }

            if (GUI.Button(new Rect(x, row2Y, buttonWidth, RowHeight), "Teleport To", _buttonStyle))
            {
                TeleportPlayer(playerInfo.Player.transform.position);
                ShowNotification("Player", $"Teleported to {playerInfo.Name}", NotificationType.Success);
            }

            if (GUI.Button(new Rect(rightX, row2Y, buttonWidth, RowHeight), playerInfo.ExplodeLoop ? "Stop Loop" : "Loop", playerInfo.ExplodeLoop ? _itemSelectedStyle : _buttonStyle))
            {
                if (playerInfo.ExplodeLoop)
                {
                    StopExplodeLoop(playerInfo);
                    ShowNotification("Player", $"Stopped explosion loop on {playerInfo.Name}", NotificationType.Info);
                }
                else
                {
                    playerInfo.ExplodeLoop = true;
                    StartExplodeLoop(playerInfo);
                    ShowNotification("Player", $"Started explosion loop on {playerInfo.Name}", NotificationType.Warning);
                }
            }
        }

        private void DrawLobbyActions(Rect rowRect)
        {
            const float spacing = 8f;
            float width = (rowRect.width - spacing * 3f) / 4f;
            Rect ButtonRect(int index) => new Rect(rowRect.x + index * (width + spacing), rowRect.y, width, rowRect.height);

            if (GUI.Button(ButtonRect(0), "Kill All", _buttonStyle))
            {
                KillAllPlayersCommand(null);
            }

            if (GUI.Button(ButtonRect(1), "Explode All", _buttonStyle))
            {
                CreateExplosion(new string[] { "all", "99999999999999", "2" });
            }

            if (GUI.Button(ButtonRect(2), "Teleport All To Me", _buttonStyle))
            {
                TeleportAllPlayersToMe();
            }

            if (GUI.Button(ButtonRect(3), "Increase Lobby Size", _buttonStyle))
            {
                ApplyLobbyPatch();
            }
        }

        private static void DrawTintedLabel(Rect rect, string text, GUIStyle style, Color tint)
        {
            Color originalColor = GUI.color;
            GUI.color = originalColor * tint;
            GUI.Label(rect, text, style);
            GUI.color = originalColor;
        }

        private void DrawHealthBar(Rect rect, float fraction)
        {
            fraction = Mathf.Clamp01(fraction);
            Color originalColor = GUI.color;

            GUI.color = originalColor * new Color(0.25f, 0.25f, 0.3f);
            SafeDrawTexture(rect, Texture2D.whiteTexture);

            GUI.color = originalColor * Color.Lerp(_dangerColor, _secondaryAccentColor, fraction);
            SafeDrawTexture(new Rect(rect.x, rect.y, rect.width * fraction, rect.height), Texture2D.whiteTexture);

            GUI.color = originalColor;
        }

        private void RefreshOnlinePlayers()
        {
            try
            {
                _onlinePlayers.Clear();
                var playerList = Il2CppScheduleOne.PlayerScripts.Player.PlayerList;

                if (playerList == null || playerList.Count == 0)
                    return;

                //LoggerInstance.Msg($"Total players in list: {playerList.Count}");

                // Get FishySteamworks transport instance
                var fishyTransport = Resources.FindObjectsOfTypeAll<Il2CppFishySteamworks.FishySteamworks>().FirstOrDefault();
                var serverSocket = fishyTransport?._server;

                // Create a mapping of connection IDs to Steam IDs
                Dictionary<int, string> connIdToSteamId = new Dictionary<int, string>();

                // Extract Steam ID mappings from the server socket
                if (serverSocket != null && serverSocket._steamIds != null)
                {
                    try
                    {
                        var steamIds = serverSocket._steamIds.First;
                        if (steamIds != null)
                        {
                            var getEnumerator = steamIds.GetType().GetMethod("GetEnumerator");
                            if (getEnumerator != null)
                            {
                                var enumerator = getEnumerator.Invoke(steamIds, null);
                                if (enumerator != null)
                                {
                                    var moveNext = enumerator.GetType().GetMethod("MoveNext");
                                    var current = enumerator.GetType().GetProperty("Current");

                                    if (moveNext != null && current != null)
                                    {
                                        while ((bool)moveNext.Invoke(enumerator, null))
                                        {
                                            var kvp = current.GetValue(enumerator);
                                            if (kvp != null)
                                            {
                                                var key = kvp.GetType().GetProperty("Key")?.GetValue(kvp);
                                                var value = kvp.GetType().GetProperty("Value")?.GetValue(kvp);

                                                if (key != null && value != null)
                                                {
                                                    string steamId = key.ToString();
                                                    int connId = Convert.ToInt32(value);
                                                    connIdToSteamId[connId] = steamId;
                                                    //LoggerInstance.Msg($"Mapped Connection ID {connId} to Steam ID {steamId}");
                                                }
                                            }
                                        }
                                    }
                                }
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        LoggerInstance.Error($"Error mapping connections to Steam IDs: {ex.Message}");
                    }
                }

                foreach (var player in playerList)
                {
                    if (player == null) continue;

                    bool isLocal = IsLocalPlayer(player);
                    var health = GetPlayerHealth(player);

                    // Extract Steam ID from name
                    string steamId = "Unknown";
                    string playerName = player.name;
                    int steamIdStart = playerName.IndexOf('(');
                    int steamIdEnd = playerName.IndexOf(')');

                    if (steamIdStart != -1 && steamIdEnd != -1)
                    {
                        steamId = playerName.Substring(steamIdStart + 1, steamIdEnd - steamIdStart - 1);
                    }

                    // Get network object for additional information
                    var netObj = player.GetComponent<Il2CppFishNet.Object.NetworkObject>();

                    string networkInfo = "Unknown";
                    string ipAddress = "Unknown";

                    if (netObj != null)
                    {
                        networkInfo = $"Owner ID: {netObj.OwnerId}, Spawned: {netObj.IsSpawned}, Is Owner: {netObj.IsOwner}";

                        // For local player, set address to "Local Player"
                        if (isLocal)
                        {
                            ipAddress = "Local Player";
                        }
                        else
                        {
                            // For remote players, set the address to the Steam ID from the mapping
                            int ownerId = (int)netObj.OwnerId;
                            if (connIdToSteamId.ContainsKey(ownerId))
                            {
                                ipAddress = $"Steam ID: {connIdToSteamId[ownerId]}";
                            }
                            else
                            {
                                // If no mapping, use the Steam ID from the player name
                                ipAddress = $"Steam ID: {steamId}";
                            }
                        }
                    }

                    var playerInfo = new OnlinePlayerInfo
                    {
                        Player = player,
                        Name = playerName.Split('(')[0].Trim(),
                        SteamID = steamId,
                        ClientAddress = ipAddress,
                        Health = health,
                        IsLocal = isLocal,
                        ExplodeLoop = _explodeLoopCoroutines.ContainsKey(player.GetInstanceID().ToString())
                    };

                    _onlinePlayers.Add(playerInfo);
                }
            }
            catch (Exception ex)
            {
                LoggerInstance.Error($"Error refreshing online players: {ex.Message}");
            }
        }

        private void DrawPlayerExploitsUI(CommandCategory category)
        {
            try
            {
                float windowWidth = _windowRect.width - 40f;
                float windowHeight = _windowRect.height - 150f;
                float playerPanelHeight = 120f;

                Rect playerListRect = new Rect(20, 100, windowWidth, playerPanelHeight);
                GUI.Box(playerListRect, "", _panelStyle);

                GUI.Label(
                    new Rect(playerListRect.x + 10, playerListRect.y + 10, 150, 20),
                          "Players Online",
                          _commandLabelStyle ?? _labelStyle
                );

                DrawPlayerListHorizontal(playerListRect);

                _scrollPosition = GUI.BeginScrollView(
                    new Rect(20, 100 + playerPanelHeight + 10,
                             windowWidth, windowHeight - playerPanelHeight - 10),
                             _scrollPosition,
                             new Rect(0, 0, windowWidth - 20, category.Commands.Count * 100f));

                float yOffset = 0f;

                foreach (var command in category.Commands)
                {
                    Rect commandRect = new Rect(0, yOffset, windowWidth - 40f, 90f);
                    GUI.Box(commandRect, "", _panelStyle);

                    GUI.Label(
                        new Rect(commandRect.x + 10f, commandRect.y + 5f, 200f, 25f),
                              command.Name,
                              _commandLabelStyle ?? _labelStyle
                    );

                    float paramX = commandRect.x + 220f;

                    if (command.Parameters.Count > 0)
                    {
                        foreach (var param in command.Parameters)
                        {
                            Rect paramRect = new Rect(paramX, commandRect.y + 5f, 120f, 25f);

                            if (param.Type == ParameterType.Input)
                            {
                                string paramKey = $"param_{command.Name}_{param.Name}";

                                if (!_textFields.TryGetValue(paramKey, out var textField))
                                {
                                    textField = new CustomTextField(param.Value ?? "", _inputFieldStyle ?? GUI.skin.textField);
                                    _textFields[paramKey] = textField;
                                }
                                param.Value = textField.Draw(paramRect);
                            }

                            else if (param.Type == ParameterType.Dropdown)
                            {
                                if (GUI.Button(paramRect, param.Value ?? "Select", _buttonStyle))
                                {
                                    ShowDropdownMenu(param);
                                }
                            }
                            paramX += 130f;
                        }
                    }

                    Rect executeRect = new Rect(paramX, commandRect.y + 5f, 120f, 25f);
                    if (GUI.Button(executeRect, "Execute", _buttonStyle))
                    {
                        ExecuteCommand(command);
                    }

                    if (!string.IsNullOrEmpty(command.Description))
                    {
                        GUI.Label(
                            new Rect(commandRect.x + 10f, commandRect.y + 35f, windowWidth - 60f, 50f),
                                  command.Description,
                                  _tooltipStyle ?? GUI.skin.label
                        );
                    }
                    yOffset += 100f;
                }

                GUI.EndScrollView();
            }

            catch (System.Exception ex)
            {
                LoggerInstance.Error($"Error in DrawPlayerExploitsUI: {ex}");
            }
        }

        private void DrawItemManager()
        {
            try
            {
                // Held item panel on top, spawn panel at the bottom, item list takes the remaining height.
                float contentWidth = _windowRect.width - ContentMargin * 2f;

                if (!_itemCache.TryGetValue("qualities", out var qualities)) return;

                _heldItemPanelRect = new Rect(ContentMargin, ContentTop, contentWidth, TwoRowPanelHeight);
                DrawHeldItemPanel(_heldItemPanelRect, qualities);

                Rect spawnPanelRect = new Rect(ContentMargin, _windowRect.height - ContentMargin - TwoRowPanelHeight, contentWidth, TwoRowPanelHeight);
                DrawSpawnItemPanel(spawnPanelRect, qualities);

                Rect categoryBarRect = new Rect(ContentMargin, _heldItemPanelRect.yMax + 10f, contentWidth, 60f);
                DrawItemCategoryBar(categoryBarRect);

                Rect searchLabelRect = new Rect(ContentMargin, categoryBarRect.yMax + 10f, 60f, 30f);
                GUI.Label(searchLabelRect, "Search:", _labelStyle);
                Rect searchRect = new Rect(searchLabelRect.xMax + 5f, searchLabelRect.y, contentWidth - searchLabelRect.width - 5f, 30f);

                if (!_textFields.TryGetValue("itemSearch", out var searchField))
                {
                    searchField = new CustomTextField(_itemSearchText, _searchBoxStyle ?? GUI.skin.textField);
                    _textFields["itemSearch"] = searchField;
                }
                _itemSearchText = searchField.Draw(searchRect);

                float scrollViewY = searchRect.yMax + 10f;
                float scrollViewHeight = spawnPanelRect.y - 10f - scrollViewY;
                Rect scrollViewRect = new Rect(ContentMargin, scrollViewY, contentWidth, Mathf.Max(scrollViewHeight, 100f));

                if (!_itemCache.TryGetValue("items", out var allItems)) return;

                var filteredItems = allItems
                .Where(item => string.IsNullOrEmpty(_itemSearchText) ||
                item.IndexOf(_itemSearchText, StringComparison.OrdinalIgnoreCase) >= 0)
                .ToList();
                filteredItems = ApplyCategoryFilter(filteredItems);

                // Stretch cells so each row spans the full width (20px reserved for the scrollbar).
                const float minItemWidth = 100f;
                const float itemHeight = 110f;
                const float spacing = 12f;
                float rowWidth = scrollViewRect.width - 20f;
                int columns = Mathf.Max(1, Mathf.FloorToInt((rowWidth + spacing) / (minItemWidth + spacing)));
                float itemWidth = (rowWidth - spacing * (columns - 1)) / columns;

                int totalRows = Mathf.CeilToInt((float)filteredItems.Count / columns);
                float contentHeight = Mathf.Max(totalRows * (itemHeight + spacing) - spacing, 0f);

                Rect contentRect = new Rect(0f, 0f, rowWidth, contentHeight);

                // Scroll view hit tests aren't clipped: outside the view, the mouse maps onto hidden rows.
                _itemListHovered = scrollViewRect.Contains(Event.current.mousePosition);

                _itemScrollPosition = GUI.BeginScrollView(
                    scrollViewRect,
                    _itemScrollPosition,
                    contentRect,
                    false,
                    true
                );

                float yPos = 0f;
                for (int i = 0; i < filteredItems.Count; i += columns)
                {
                    for (int j = 0; j < columns; j++)
                    {
                        int index = i + j;
                        if (index >= filteredItems.Count) break;

                        Rect itemRect = new Rect(j * (itemWidth + spacing), yPos, itemWidth, itemHeight);

                        string itemName = filteredItems[index];
                        DrawItemButton(itemName, itemRect);
                    }
                    yPos += itemHeight + spacing;
                }

                GUI.EndScrollView();
            }
            catch (System.Exception ex)
            {
                LoggerInstance.Error($"Error in DrawItemManager: {ex}");
            }
        }

        // Actions for the item in the player's hand.
        private void DrawHeldItemPanel(Rect panelRect, List<string> qualities)
        {
            GUI.Box(panelRect, "", _panelStyle);

            float qualityY = panelRect.y + PanelPadding;
            float packageY = qualityY + RowHeight + RowSpacing;

            DrawPanelTitle(panelRect, "Held Item");

            _heldQualityIndex = DrawOptionRow(panelRect, qualityY, "Quality:", qualities, _heldQualityIndex);
            if (DrawPanelButton(panelRect, qualityY, "Set Quality"))
            {
                SetItemQuality((Il2CppScheduleOne.ItemFramework.EQuality)_heldQualityIndex);
            }

            var packageLabels = PackageTypes.Select(GetPackageTypeLabel).ToList();
            int packageIndex = DrawOptionRow(panelRect, packageY, "Packaging:", packageLabels, Array.IndexOf(PackageTypes, _packageType));
            _packageType = PackageTypes[packageIndex];
            if (DrawPanelButton(panelRect, packageY, "Package Item"))
            {
                PackageProductCommand(_packageType);
            }
            if (DrawPanelButton(panelRect, packageY, "Unpackage", 1))
            {
                UnpackageProductCommand();
            }
        }

        // Spawns the item selected in the list.
        private void DrawSpawnItemPanel(Rect panelRect, List<string> qualities)
        {
            GUI.Box(panelRect, "", _panelStyle);

            float itemY = panelRect.y + PanelPadding;
            float qualityY = itemY + RowHeight + RowSpacing;
            bool hasSelection = !string.IsNullOrEmpty(_selectedItemId);

            DrawPanelTitle(panelRect, "Spawn Item");

            GUI.Label(GetLabelRect(panelRect, itemY), "Item:", _labelStyle);
            Rect nameRect = GetOptionRect(panelRect, itemY, 0);
            nameRect.xMax = GetOptionRect(panelRect, itemY, 2).xMax;
            GUI.Label(nameRect, hasSelection ? GetDisplayNameFromId(_selectedItemId) : "Select an item above", _labelStyle);

            GUI.Label(GetOptionRect(panelRect, itemY, 3), "Quantity:", _labelStyle);
            if (!_textFields.TryGetValue("quantityInput", out var quantityField))
            {
                quantityField = new CustomTextField(_quantityInput, _inputFieldStyle ?? GUI.skin.textField);
                _textFields["quantityInput"] = quantityField;
            }
            _quantityInput = quantityField.Draw(GetOptionRect(panelRect, itemY, 4));

            _spawnQualityIndex = DrawOptionRow(panelRect, qualityY, "Quality:", qualities, _spawnQualityIndex);

            GUI.enabled = hasSelection;
            if (DrawPanelButton(panelRect, qualityY, "Spawn Item"))
            {
                if (!int.TryParse(_quantityInput, out int quantity) || quantity < 1)
                {
                    quantity = 1;
                }
                SpawnItemViaConsole(_selectedItemId, quantity, (Il2CppScheduleOne.ItemFramework.EQuality)_spawnQualityIndex);
            }
            GUI.enabled = true;
        }

        // Panel rows share these columns: title, label, options, action button.
        private static Rect GetLabelRect(Rect panelRect, float y)
        {
            return new Rect(panelRect.x + PanelPadding + 110f, y, 80f, RowHeight);
        }

        private static Rect GetOptionRect(Rect panelRect, float y, int index)
        {
            const float width = 84f;
            const float spacing = 4f;
            return new Rect(GetLabelRect(panelRect, y).xMax + index * (width + spacing), y, width, RowHeight);
        }

        private void DrawPanelTitle(Rect panelRect, string title)
        {
            GUI.Label(new Rect(panelRect.x + PanelPadding, panelRect.y + PanelPadding, 110f, RowHeight), title, _subHeaderStyle ?? _labelStyle);
        }

        // Buttons are right-aligned; index counts from the right.
        private bool DrawPanelButton(Rect panelRect, float y, string text, int index = 0)
        {
            const float width = 120f;
            float x = panelRect.xMax - PanelPadding - width - index * (width + RowSpacing);
            return GUI.Button(new Rect(x, y, width, RowHeight), text, _buttonStyle);
        }

        // Draws a label and one button per option, and returns the selected index.
        private int DrawOptionRow(Rect panelRect, float y, string label, List<string> options, int selectedIndex)
        {
            GUI.Label(GetLabelRect(panelRect, y), label, _labelStyle);

            for (int i = 0; i < options.Count; i++)
            {
                var style = i == selectedIndex ? _itemSelectedStyle : _itemButtonStyle;
                if (GUI.Button(GetOptionRect(panelRect, y, i), options[i], style ?? _buttonStyle))
                {
                    selectedIndex = i;
                }
            }

            return selectedIndex;
        }

        private void ShowDropdownMenu(CommandParameter param)
        {
            // Explicit logging

            if (param == null)
            {
                Debug.LogError("CommandParameter is NULL!");
                return;
            }

            if (!_itemCache.ContainsKey(param.ItemCacheKey))
            {
                Debug.LogError($"NO ITEM CACHE FOR KEY: {param.ItemCacheKey}");
                return;
            }

            var items = _itemCache[param.ItemCacheKey];

            // Default to first item if none selected
            if (string.IsNullOrEmpty(param.Value) && items.Count > 0)
                param.Value = items[0];

            // Get current index
            int currentIndex = items.IndexOf(param.Value);

            // Cycle to the next value, wrapping around
            int nextIndex = (currentIndex + 1) % items.Count;
            param.Value = items[nextIndex];
        }

        private void DrawFreecamOverlay()
        {
            try
            {
                // Create a style for the freecam text
                GUIStyle freecamStyle = new GUIStyle();
                freecamStyle.normal.textColor = new Color(1f, 0.5f, 0f, 0.8f); // Orange with some transparency
                freecamStyle.fontSize = 22;
                freecamStyle.fontStyle = FontStyle.Bold;
                freecamStyle.alignment = TextAnchor.UpperCenter;
                freecamStyle.wordWrap = false;

                // Calculate position - centered at top of screen
                Rect textRect = new Rect(
                    Screen.width / 2 - 150,
                    20,
                    300,
                    30
                );

                // Draw text with a shadow effect for better visibility
                // First draw shadow
                GUI.color = new Color(0, 0, 0, 0.7f);
                GUI.Label(new Rect(textRect.x + 2, textRect.y + 2, textRect.width, textRect.height),
                          "FREECAM MODE (ESC to exit)", freecamStyle);

                // Then draw main text
                GUI.color = new Color(1f, 0.5f, 0f, 0.8f);
                GUI.Label(textRect, "FREECAM MODE (ESC to exit)", freecamStyle);

                // Reset color
                GUI.color = Color.white;

                // Controls help text with the same shadow effect
                GUIStyle helpStyle = new GUIStyle();
                helpStyle.normal.textColor = new Color(1f, 1f, 1f, 0.6f); // White with some transparency
                helpStyle.fontSize = 18;
                helpStyle.alignment = TextAnchor.UpperCenter;

                // Positioned further down
                Rect helpRect = new Rect(
                    Screen.width / 2 - 200,
                    66,
                    400,
                    60
                );

                // Draw shadow for control text
                GUI.color = new Color(0, 0, 0, 0.7f);
                GUI.Label(new Rect(helpRect.x + 2, helpRect.y + 2, helpRect.width, helpRect.height),
                          "WASD to move · Space/Ctrl to move up/down · Shift to move faster",
                          helpStyle);

                // Draw main control text
                GUI.color = new Color(1f, 1f, 1f, 0.6f);
                GUI.Label(helpRect,
                          "WASD to move · Space/Ctrl to move up/down · Shift to move faster",
                          helpStyle);

                // Reset color
                GUI.color = Color.white;
            }
            catch (System.Exception ex)
            {
                LoggerInstance.Error($"Error drawing freecam overlay: {ex.Message}");
            }
        }

        private void DrawPlayerListHorizontal(Rect containerRect)
        {
            try
            {
                var playerList = Il2CppScheduleOne.PlayerScripts.Player.PlayerList;
                if (playerList == null || playerList.Count == 0)
                {
                    GUI.Label(
                        new Rect(containerRect.x + 10, containerRect.y + 30, 200, 25),
                              "No players found",
                              _labelStyle
                    );
                    return;
                }

                float contentY = containerRect.y + 40;

                foreach (var player in playerList)
                {
                    if (player == null) continue;

                    bool isLocal = IsLocalPlayer(player);
                    var playerHealth = GetPlayerHealth(player);

                    // Basic player card
                    Rect playerRect = new Rect(
                        containerRect.x + 10,
                        contentY,
                        containerRect.width - 20,
                        85
                    );

                    // Player card background - solid black for better contrast
                    GUI.color = new Color(0.1f, 0.1f, 0.15f, 1.0f);
                    SafeDrawTexture(playerRect, Texture2D.whiteTexture);
                    GUI.color = Color.white;

                    // Player name
                    GUIStyle nameStyle = new GUIStyle(GUI.skin.label);
                    nameStyle.fontSize = 18;
                    nameStyle.fontStyle = FontStyle.Bold;
                    nameStyle.normal.textColor = isLocal ? Color.cyan : Color.white;

                    GUI.Label(
                        new Rect(playerRect.x + 10, playerRect.y + 5, playerRect.width - 20, 25),
                              $"{player.name}{(isLocal ? " (YOU)" : "")}",
                              nameStyle
                    );

                    // ALIVE status on right side of name
                    if (playerHealth != null)
                    {
                        bool isAlive = playerHealth.IsAlive;

                        GUIStyle statusStyle = new GUIStyle(GUI.skin.label);
                        statusStyle.fontSize = 16;
                        statusStyle.fontStyle = FontStyle.Bold;
                        statusStyle.normal.textColor = isAlive ? Color.green : Color.red;
                        statusStyle.alignment = TextAnchor.MiddleRight;

                        GUI.Label(
                            new Rect(playerRect.x + playerRect.width - 90, playerRect.y + 5, 80, 25),
                                  isAlive ? "ALIVE" : "DEAD",
                                  statusStyle
                        );
                    }

                    // Health display
                    if (playerHealth != null)
                    {
                        GUIStyle healthStyle = new GUIStyle(_labelStyle);
                        healthStyle.fontSize = 16;

                        // Only show the "Health:" label
                        GUI.Label(
                            new Rect(playerRect.x + 10, playerRect.y + 35, 50, 20),
                                  "Health:",
                                  healthStyle
                        );

                        // Make the health bar bigger and more prominent
                        Rect healthBarRect = new Rect(playerRect.x + 70, playerRect.y + 35, playerRect.width - 90, 20);
                        GUI.Box(healthBarRect, "", GUI.skin.box);

                        // Calculate percentage based on integer values to avoid any decimal issues
                        float healthPercent = (int)playerHealth.CurrentHealth / (float)(int)PlayerHealth.MaxHealth;
                        Rect fillRect = new Rect(
                            healthBarRect.x + 2,
                            healthBarRect.y + 2,
                            (healthBarRect.width - 4) * healthPercent,
                                                 healthBarRect.height - 4
                        );

                        // Better color gradient from red to green
                        Color healthColor = Color.Lerp(Color.red, Color.green, healthPercent);
                        GUI.color = healthColor;
                        SafeDrawTexture(fillRect, Texture2D.whiteTexture);
                        GUI.color = Color.white;
                    }

                    // SteamID at bottom
                    var playerInfo = _onlinePlayers.FirstOrDefault(p => p.Player == player);
                    if (playerInfo != null)
                    {
                        GUIStyle idStyle = new GUIStyle(GUI.skin.label);
                        idStyle.fontSize = 16;
                        idStyle.normal.textColor = new Color(0.7f, 0.7f, 0.7f);

                        GUI.Label(
                            new Rect(playerRect.x + 10, playerRect.y + 60, 300, 20),
                                  playerInfo.SteamID,
                                  idStyle
                        );

                        // Explode Loop Toggle
                        if (!isLocal)
                        {
                            Rect toggleRect = new Rect(playerRect.x + playerRect.width - 110, playerRect.y + 60, 100, 20);

                            // Custom toggle style with white text for better visibility
                            GUIStyle toggleStyle = new GUIStyle(GUI.skin.toggle);
                            toggleStyle.normal.textColor = Color.white;
                            toggleStyle.onNormal.textColor = Color.white;

                            bool newState = GUI.Toggle(
                                toggleRect,
                                playerInfo.ExplodeLoop,
                                "Explode Loop",
                                toggleStyle
                            );

                            if (newState != playerInfo.ExplodeLoop)
                            {
                                playerInfo.ExplodeLoop = newState;
                                if (newState)
                                    StartExplodeLoop(playerInfo);
                                else
                                    StopExplodeLoop(playerInfo);
                            }
                        }
                    }

                    contentY += 95; // Space between cards
                }

                // Global Explode Loop All button
                Rect explodeLoopAllRect = new Rect(
                    containerRect.x + 10,
                    contentY + 10,
                    containerRect.width - 20,
                    30
                );

                if (GUI.Button(explodeLoopAllRect, "Explode Loop All", _buttonStyle))
                {
                    foreach (var playerInfo in _onlinePlayers)
                    {
                        if (!playerInfo.IsLocal)
                        {
                            playerInfo.ExplodeLoop = true;
                            StartExplodeLoop(playerInfo);
                        }
                    }
                    ShowNotification("Players", "Started explosion loop on all players", NotificationType.Warning);
                }
            }
            catch (Exception ex)
            {
                LoggerInstance.Error($"Error drawing horizontal player list: {ex.Message}");
            }
        }

        private void DrawTeleportManager()
        {
            try
            {
                RefreshPlayersIfStale();

                float contentWidth = _windowRect.width - ContentMargin * 2f;
                const float locationsHeight = 212f; // Fits five full rows.
                Rect locationsRect = new Rect(ContentMargin, _windowRect.height - ContentMargin - locationsHeight, contentWidth, locationsHeight);
                Rect coordinatesRect = new Rect(ContentMargin, locationsRect.y - 10f - TwoRowPanelHeight, contentWidth, TwoRowPanelHeight);
                Rect mapRect = new Rect(ContentMargin, ContentTop, contentWidth, coordinatesRect.y - 10f - ContentTop);

                if (DrawMap(mapRect, _teleportMapView, true, out var clickedPosition))
                {
                    TeleportToMapPosition(clickedPosition);
                }
                DrawCoordinatesPanel(coordinatesRect);
                DrawLocationsPanel(locationsRect);
            }
            catch (Exception ex)
            {
                LoggerInstance.Error($"Error in DrawTeleportManager: {ex.Message}");
            }
        }

        private void DrawCoordinatesPanel(Rect panelRect)
        {
            GUI.Box(panelRect, "", _panelStyle);

            var localPlayer = Il2CppScheduleOne.PlayerScripts.Player.Local;
            Vector3 position = localPlayer != null ? localPlayer.transform.position : Vector3.zero;

            float fieldsY = panelRect.y + PanelPadding;
            var xField = DrawCoordinateField(panelRect, fieldsY, 0, "X:", "teleport_x", position.x);
            var yField = DrawCoordinateField(panelRect, fieldsY, 1, "Y:", "teleport_y", position.y);
            var zField = DrawCoordinateField(panelRect, fieldsY, 2, "Z:", "teleport_z", position.z);

            float buttonsY = fieldsY + RowHeight + RowSpacing;
            GUI.Label(new Rect(panelRect.x + PanelPadding, buttonsY, 400f, RowHeight), $"Current position: {position.x:F1}, {position.y:F1}, {position.z:F1}", _labelStyle);

            if (DrawPanelButton(panelRect, buttonsY, "Teleport"))
            {
                if (float.TryParse(xField.Value, out float x) && float.TryParse(yField.Value, out float y) && float.TryParse(zField.Value, out float z))
                    TeleportPlayer(new Vector3(x, y, z));
                else
                    ShowNotification("Error", "Invalid coordinates", NotificationType.Error);
            }

            if (DrawPanelButton(panelRect, buttonsY, "Use Current", 1) && localPlayer != null)
            {
                xField.Value = position.x.ToString("F1");
                yField.Value = position.y.ToString("F1");
                zField.Value = position.z.ToString("F1");
            }
        }

        private void DrawLocationsPanel(Rect panelRect)
        {
            GUI.Box(panelRect, "", _panelStyle);
            DrawPanelTitle(panelRect, "Locations");

            if (DrawPanelButton(panelRect, panelRect.y + PanelPadding, "Refresh"))
            {
                InitializePredefinedTeleports();
                ShowNotification("Teleport", "Teleport locations refreshed", NotificationType.Info);
            }

            const int columns = 2; // Wide enough for the longest location names.
            const float spacing = 6f;
            float listY = panelRect.y + PanelPadding + RowHeight + RowSpacing;
            Rect listRect = new Rect(panelRect.x + PanelPadding, listY, panelRect.width - PanelPadding * 2f, panelRect.yMax - PanelPadding - listY);
            float rowWidth = listRect.width - 20f; // Reserved for the scrollbar.
            float buttonWidth = (rowWidth - spacing * (columns - 1)) / columns;
            int rows = Mathf.CeilToInt((float)_predefinedTeleports.Count / columns);

            _scrollPosition = GUI.BeginScrollView(listRect, _scrollPosition, new Rect(0f, 0f, rowWidth, Mathf.Max(rows * (RowHeight + spacing) - spacing, 0f)));

            int index = 0;
            foreach (var teleport in _predefinedTeleports)
            {
                Rect buttonRect = new Rect(index % columns * (buttonWidth + spacing), index / columns * (RowHeight + spacing), buttonWidth, RowHeight);
                if (GUI.Button(buttonRect, teleport.Key, _buttonStyle))
                {
                    TeleportToLocation(teleport.Value);
                    ShowNotification("Teleport", $"Teleported to {teleport.Key}", NotificationType.Success);
                }
                index++;
            }

            GUI.EndScrollView();
        }

        // Draws one of three equal columns: a label followed by its text field.
        private CustomTextField DrawCoordinateField(Rect panelRect, float y, int column, string label, string key, float initialValue)
        {
            const float labelWidth = 28f;
            const float spacing = 12f;
            float columnWidth = (panelRect.width - PanelPadding * 2f - spacing * 2f) / 3f;
            float x = panelRect.x + PanelPadding + column * (columnWidth + spacing);

            GUI.Label(new Rect(x, y, labelWidth, RowHeight), label, _labelStyle);

            if (!_textFields.TryGetValue(key, out var field))
            {
                field = new CustomTextField(initialValue.ToString("F1"), _inputFieldStyle ?? GUI.skin.textField);
                _textFields[key] = field;
            }
            field.Draw(new Rect(x + labelWidth, y, columnWidth - labelWidth, RowHeight));
            return field;
        }

        private void SaveWindowPosition()
        {
            try
            {
                if (_menuPosXEntry == null || _menuPosYEntry == null)
                {
                    LoggerInstance.Error("Menu position entries are null! Cannot save position.");
                    return;
                }

                // Set the values
                _menuPosXEntry.Value = _windowRect.x;
                _menuPosYEntry.Value = _windowRect.y;

                // Save to file
                _settingsCategory.SaveToFile(false); // Pass false to prevent triggering the OnSaved event

                LoggerInstance.Msg($"Window position saved: X={_windowRect.x}, Y={_windowRect.y}");
            }
            catch (Exception ex)
            {
                LoggerInstance.Error($"Failed to save window position: {ex.Message}");
                LoggerInstance.Error($"Stack trace: {ex.StackTrace}");
            }
        }
    }
}
