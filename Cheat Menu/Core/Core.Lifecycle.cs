/*
 * Modern Cheat Menu
 * Core.Lifecycle.cs
 */

namespace Modern_Cheat_Menu
{
    public partial class Core : MelonMod
    {
        private void PatchMethod(Type targetType, string methodName, HarmonyMethod prefix)
        {
            try
            {
                // Get method with explicit flags for Il2Cpp methods
                var method = targetType.GetMethod(methodName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

                if (method == null)
                {
                    LoggerInstance.Error($"Method {methodName} not found!");
                    return;
                }
                _harmony.Patch(method, prefix: prefix);
            }
            catch (Exception ex)
            {
                LoggerInstance.Error($"Error patching {methodName}: {ex.Message}");
            }
        }

        public override void OnInitializeMelon()
        {
            try
            {
                _harmony = new HarmonyLib.Harmony($"{Modern_Cheat_Menu.ModInfo.ComName}");
                _harmony.PatchAll(typeof(Core).Assembly);

                InitializeKeybindConfig();
                InitializeSettingsSystem();
                InitializeHwidPatch();
                InitializeInputPatch();
                RegisterCommands();

                LoggerInstance.Msg($"{Modern_Cheat_Menu.ModInfo.Name} successfully initialized.");
            }
            catch (Exception ex)
            {
                LoggerInstance.Error($"Failed to initialize mod: {ex.Message}");
            }
        }

        public override void OnSceneWasLoaded(int buildIndex, string sceneName)
        {
            if (sceneName == "Main")
            {
                LoggerInstance.Msg("Main scene loaded, initializing cheat menu.");
                _discoveredServerSocket = FindBestServerSocket();
                MelonCoroutines.Start(SetupUI());
            }
        }

        private IEnumerator SetupUI()
        {
            yield return new WaitForSeconds(1f);

            try
            {
                CreateTextures();
                CreateButtonTextures();
                ProtectUIResources();
                CacheGameItems();
                SubscribeToPlayerDeathEvent();
                InitializePlayerMap();

                _isInitialized = true;

                ShowNotification($"{ModInfo.Name} Loaded", $"Press {CurrentMenuToggleKey} to toggle menu visibility", NotificationType.Success);
            }
            catch (Exception ex)
            {
                LoggerInstance.Error($"UI SETUP FAILED: {ex}");
                _isInitialized = false;
                ShowNotification("Initialization Failed", ex.Message, NotificationType.Error);
            }
        }

        public override void OnUpdate()
        {
            if (!_isInitialized)
                return;

            // Toggle menu visibility
            if (Input.GetKeyDown(CurrentMenuToggleKey) && !_freeCamEnabled)
            {
                ToggleUI(!_uiVisible);
            }

            // Handle ESC key for exiting freecam
            if (_freeCamEnabled && Input.GetKeyDown(KeyCode.Escape))
            {
                // Disable freecam and restore normal controls
                _freeCamEnabled = false;
                togglePlayerControllable(true);
                ShowNotification("Free Camera", "Disabled", NotificationType.Info);
            }

            // Disable explosion key if we're in freecam mode as well as when the menu is open
            if (_explosionAtCrosshairEnabled && !((_freeCamEnabled) || (_uiVisible)))
            {
                if (Input.GetKeyDown(CurrentExplosionAtCrosshairKey))
                {
                    Ray ray = Camera.main.ScreenPointToRay(new Vector3(Screen.width / 2, Screen.height / 2, 0));
                    RaycastHit hit;
                    Vector3 explosionPosition;
                    if (Physics.Raycast(ray, out hit, 100f))
                    {
                        explosionPosition = hit.point;
                    }
                    else
                    {
                        explosionPosition = Camera.main.transform.position + Camera.main.transform.forward * 5f;
                    }
                    CreateServerSideExplosion(explosionPosition, 99999999999999f, 2f);
                }
            }

            // Update animations for menu
            if (_uiVisible)
            {
                // Menu animation
                _menuAnimationTime += Time.deltaTime * (_enableAnimations ? 1.0f : 10.0f);
                if (_menuAnimationTime > 1.0f)
                    _menuAnimationTime = 1.0f;

                // Update fade in animation
                _fadeInProgress += Time.deltaTime * 5f; // Adjust speed as needed
                if (_fadeInProgress > 1.0f)
                    _fadeInProgress = 1.0f;

                // Update tooltip timer
                if (_showTooltip)
                {
                    _tooltipTimer += Time.deltaTime;
                    if (_tooltipTimer > 0.5f) // Show tooltip after 0.5 sec hover
                    {
                        _showTooltip = true;
                    }
                }

                // Update button hover animations
                List<string> keysToRemove = new List<string>();
                foreach (var key in _buttonHoverAnimations.Keys)
                {
                    float value = _buttonHoverAnimations[key];
                    if (value > 0)
                    {
                        value -= Time.deltaTime * 4f;
                        if (value <= 0)
                        {
                            value = 0;
                            keysToRemove.Add(key);
                        }
                        _buttonHoverAnimations[key] = value;
                    }
                }

                // Clean up completed animations
                foreach (var key in keysToRemove)
                {
                    _buttonHoverAnimations.Remove(key);
                }

                // Update toggle animations
                keysToRemove.Clear();
                foreach (var key in _toggleAnimations.Keys)
                {
                    bool isOn = false;

                    // Determine if toggle is on based on key
                    if (key == "Godmode")
                        isOn = _playerGodmodeEnabled;
                    else if (key == "NeverWanted")
                        isOn = _playerNeverWantedEnabled;
                    else if (key == "FreeCamera")
                        isOn = _freeCamEnabled;

                    float targetValue = isOn ? 1.0f : 0.0f;
                    float currentValue = _toggleAnimations[key];

                    if (currentValue != targetValue)
                    {
                        if (isOn)
                            currentValue += Time.deltaTime * 4f;
                        else
                            currentValue -= Time.deltaTime * 4f;

                        currentValue = Mathf.Clamp01(currentValue);
                        _toggleAnimations[key] = currentValue;

                        if (currentValue == targetValue)
                            keysToRemove.Add(key);
                    }
                }

                // Clean up completed animations
                foreach (var key in keysToRemove)
                {
                    _toggleAnimations.Remove(key);
                }

                // Update notification animations
                UpdateNotifications();
            }
            else
            {
                // Reset menu animation when hidden
                _menuAnimationTime = 0f;
                _fadeInProgress = 0f;

                // Update notification animations even when menu is hidden
                UpdateNotifications();
            }

            // Key capture logic for settings
            if (_isCapturingKey && Input.anyKeyDown)
            {
                foreach (KeyCode key in System.Enum.GetValues(typeof(KeyCode)))
                {
                    if (Input.GetKeyDown(key))
                    {
                        // Prevent capturing Escape or other special keys
                        if (key != KeyCode.Escape)
                        {
                            SaveKeybind(_currentKeyCaptureEntry, key);
                        }

                        _isCapturingKey = false;
                        _currentKeyCaptureEntry = null;
                        break;
                    }
                }
            }
        }

        private void InitializeSettingsSystem()
        {
            try
            {
                _settingsCategory = MelonPreferences.CreateCategory("CheatMenu_Settings");
                _uiScaleEntry = _settingsCategory.CreateEntry("UIScale", 1.0f, "UI Scale", "Scale factor for the cheat menu UI");
                _uiOpacityEntry = _settingsCategory.CreateEntry("UIOpacity", 0.95f, "UI Opacity", "Opacity level for the cheat menu UI");
                _enableAnimationsEntry = _settingsCategory.CreateEntry("EnableAnimations", true, "Enable Animations", "Toggle animations in the cheat menu");
                _enableGlowEntry = _settingsCategory.CreateEntry("EnableGlow", true, "Enable Glow Effects", "Toggle glow effects in the cheat menu");
                _enableBlurEntry = _settingsCategory.CreateEntry("EnableBlur", true, "Enable Background Blur", "Toggle background blur in the cheat menu");
                _darkThemeEntry = _settingsCategory.CreateEntry("DarkTheme", true, "Dark Theme", "Use dark theme for the cheat menu");
                _explosionEnabledEntry = _settingsCategory.CreateEntry("ExplosionEnabled", true, "Explosion At Crosshair", "Enable the explosion-at-crosshair keybind feature");
                _menuPosXEntry = _settingsCategory.CreateEntry("MenuPosX", 20f, is_hidden: true);
                _menuPosYEntry = _settingsCategory.CreateEntry("MenuPosY", 20f, is_hidden: true);
                LoadSettings();
                LoggerInstance.Msg("Settings system initialized successfully.");
            }
            catch (Exception ex)
            {
                LoggerInstance.Error($"Error initializing settings system: {ex.Message}");
                ShowNotification("Error", "Failed to initialize settings", NotificationType.Error);
            }
        }

        private void LoadSettings()
        {
            try
            {
                _uiScale = _uiScaleEntry.Value;
                _uiOpacity = _uiOpacityEntry.Value;
                _enableAnimations = _enableAnimationsEntry.Value;
                _enableGlow = _enableGlowEntry.Value;
                _enableBlur = _enableBlurEntry.Value;
                _darkTheme = _darkThemeEntry.Value;
                _explosionAtCrosshairEnabled = _explosionEnabledEntry.Value;
                if (_menuPosXEntry != null && _menuPosYEntry != null)
                {
                    LoggerInstance.Msg($"Loading saved window position: X={_menuPosXEntry.Value}, Y={_menuPosYEntry.Value}");
                    _windowRect.x = _menuPosXEntry.Value;
                    _windowRect.y = _menuPosYEntry.Value;
                }
                else
                {
                    LoggerInstance.Error("Menu position entries are null! Cannot load position.");
                }
                if (_windowRect.x < 0 || _windowRect.x > Screen.width - 100 || _windowRect.y < 0 || _windowRect.y > Screen.height - 100)
                {
                    LoggerInstance.Error($"Menu position out of bounds! Debug info:");
                    LoggerInstance.Error($"Screen resolution: {Screen.width}x{Screen.height}, DPI: {Screen.dpi}");
                    LoggerInstance.Error($"Saved position: X={_windowRect.x}, Y={_windowRect.y}, Width={_windowRect.width}, Height={_windowRect.height}");
                    _windowRect.x = (Screen.width - _windowRect.width) / 2;
                    _windowRect.y = (Screen.height - _windowRect.height) / 2;
                    LoggerInstance.Msg($"Repositioned menu to center: X={_windowRect.x}, Y={_windowRect.y}");
                }
                UpdateKeybinds();
            }
            catch (Exception ex)
            {
                LoggerInstance.Error($"Error loading settings: {ex.Message}");
            }
        }

        private void SaveSettings()
        {
            try
            {
                _uiScaleEntry.Value = _uiScale;
                _uiOpacityEntry.Value = _uiOpacity;
                _enableAnimationsEntry.Value = _enableAnimations;
                _enableGlowEntry.Value = _enableGlow;
                _enableBlurEntry.Value = _enableBlur;
                _darkThemeEntry.Value = _darkTheme;
                _explosionEnabledEntry.Value = _explosionAtCrosshairEnabled;
                _settingsCategory.SaveToFile();
                _keybindCategory.SaveToFile();
                if (_menuPosXEntry != null && _menuPosYEntry != null)
                {
                    _menuPosXEntry.Value = _windowRect.x;
                    _menuPosYEntry.Value = _windowRect.y;
                }
                ShowNotification("Settings", "Settings saved successfully", NotificationType.Success);
            }
            catch (Exception ex)
            {
                LoggerInstance.Error($"Error saving settings: {ex.Message}");
                ShowNotification("Error", "Failed to save settings", NotificationType.Error);
            }
        }

        private unsafe void CacheGameItems()
        {
            try
            {
                // Create dictionaries to store discovered items
                var discoveredItems = new Dictionary<string, string>();
                var qualitySupportCache = new Dictionary<string, bool>();
                var qualityItemCache = new Dictionary<string, List<string>>();

                // Get the registry
                var registry = Registry.Instance;
                if (registry == null)
                {
                    LoggerInstance.Error("Registry instance is NULL!");
                    return;
                }

                // Get quality names for reference
                var qualityNames = Enum.GetNames(typeof(EQuality)).ToList();

                // Get ProductManager instance to access drug product definitions
                var productManager = ProductManager.Instance;
                if (productManager == null)
                {
                    LoggerInstance.Error("ProductManager instance is NULL!");
                }

                // Create a managed list to store all products
                var allProducts = new List<ProductDefinition>();
                if (productManager != null)
                {
                    // Add all products from different sources to our local list
                    // Handle Il2Cpp collections properly
                    if (productManager.AllProducts != null)
                    {
                        for (int i = 0; i < productManager.AllProducts.Count; i++)
                        {
                            allProducts.Add(productManager.AllProducts[i]);
                        }
                    }

                    if (ProductManager.DiscoveredProducts != null)
                    {
                        for (int i = 0; i < ProductManager.DiscoveredProducts.Count; i++)
                        {
                            allProducts.Add(ProductManager.DiscoveredProducts[i]);
                        }
                    }

                    if (productManager.DefaultKnownProducts != null)
                    {
                        for (int i = 0; i < productManager.DefaultKnownProducts.Count; i++)
                        {
                            allProducts.Add(productManager.DefaultKnownProducts[i]);
                        }
                    }

                    // Remove duplicates - using a dictionary to track unique items by ID
                    var uniqueProducts = new Dictionary<string, ProductDefinition>();
                    foreach (var product in allProducts)
                    {
                        if (!uniqueProducts.ContainsKey(product.ID))
                        {
                            uniqueProducts[product.ID] = product;
                        }
                    }

                    allProducts = uniqueProducts.Values.ToList();
                    LoggerInstance.Msg($"Found {allProducts.Count} product definitions from ProductManager");
                }

                // Enumerate all items in the registry
                foreach (var entry in registry.ItemDictionary)
                {
                    try
                    {
                        var itemDefinition = entry.Value.Definition;

                        // Skip null definitions
                        if (itemDefinition == null) continue;

                        // Try to get item ID and name
                        string itemId = itemDefinition.ID;
                        string itemName = itemDefinition.Name;

                        if (IsBlacklistedItem(itemId))
                            continue;

                        // Determine if thQis is a quality item
                        bool isQualityItem = false;
                        List<string> supportedQualities = null;

                        // Check 1: Explicit QualityItemDefinition type
                        var qualityDef = itemDefinition as QualityItemDefinition;
                        if (qualityDef != null)
                        {
                            isQualityItem = true;
                            supportedQualities = qualityNames;
                        }

                        // Check 2: Check if this is a drug product by comparing with ProductManager items
                        if (!isQualityItem && productManager != null)
                        {
                            // Try to find matching product in the product list
                            ProductDefinition matchingProduct = null;
                            foreach (var product in allProducts)
                            {
                                if (product.ID.Equals(itemId, StringComparison.OrdinalIgnoreCase) ||
                                    product.Name.Equals(itemName, StringComparison.OrdinalIgnoreCase))
                                {
                                    matchingProduct = product;
                                    break;
                                }
                            }

                            if (matchingProduct != null)
                            {
                                isQualityItem = true;

                                // Determine drug type and available qualities based on product type
                                string drugType = matchingProduct.DrugType.ToString();

                                // Log product properties if available
                                if (matchingProduct.Properties != null && matchingProduct.Properties.Count > 0)
                                {
                                    // Handle Il2Cpp List without using LINQ
                                    var propertyNames = new List<string>();
                                    for (int i = 0; i < matchingProduct.Properties.Count; i++)
                                    {
                                        var property = matchingProduct.Properties[i];
                                        propertyNames.Add(property.Name);
                                    }

                                }

                                // For now, we'll use all quality levels, but this could be refined based on the product type
                                supportedQualities = qualityNames;
                            }
                        }

                        var baseDef = itemDefinition.TryCast<Il2CppScheduleOne.Core.Items.Framework.BaseItemDefinition>();
                        if (baseDef != null)
                        {
                            _itemCategories[itemId] = baseDef.Category;
                            if (baseDef.Icon != null)
                            {
                                Texture2D iconTex = SpriteToTexture2D(baseDef.Icon);
                                if (iconTex != null)
                                    _itemIcons[itemId] = iconTex;
                            }
                        }
                        else
                        {
                            LoggerInstance.Warning($"No icon cast for {itemId} (TryCast returned {(baseDef == null ? "null" : "def, null icon")})");
                        }

                        if (!string.IsNullOrEmpty(itemId) && !string.IsNullOrEmpty(itemName))
                        {
                            // Add to main dictionary (display name => ID)
                            discoveredItems[itemName] = itemId;

                            // Track quality support
                            qualitySupportCache[itemId] = isQualityItem;

                            // If it's a quality item, cache quality levels
                            if (isQualityItem)
                            {
                                qualityItemCache[itemId] = supportedQualities ?? qualityNames;
                            }
                        }
                    }
                    catch (Exception innerEx)
                    {
                        LoggerInstance.Error($"Error processing item entry: {innerEx.Message}");
                    }
                }

                // Update class-level caches
                _itemDictionary = discoveredItems;
                _qualitySupportCache = qualitySupportCache;
                _itemQualityCache = qualityItemCache;

                // Prepare standard caches
                _itemCache["qualities"] = qualityNames;
                _itemCache["items"] = discoveredItems.Keys.OrderBy(k => k).ToList();
                _itemCache["slots"] = Enumerable.Range(1, 9).Select(x => x.ToString()).ToList();

                // Count quality items using standard .NET method
                int qualityItemCount = 0;
                foreach (var kvp in qualitySupportCache)
                {
                    if (kvp.Value) qualityItemCount++;
                }

                LoggerInstance.Msg($"Item Discovery Complete:");
                LoggerInstance.Msg($"- Total Items: {discoveredItems.Count}");
                LoggerInstance.Msg($"- Quality Items: {qualityItemCount}");

            }
            catch (Exception ex)
            {
                LoggerInstance.Error($"Critical error in item discovery: {ex}");
                ShowNotification("Error", "Failed to discover game items", NotificationType.Error);
            }
        }

        private void SubscribeToPlayerDeathEvent()
        {
            try
            {
                var localPlayer = FindLocalPlayer();
                if (localPlayer != null)
                {
                    var playerHealth = GetPlayerHealth(localPlayer);
                    if (playerHealth != null && playerHealth.onDie != null)
                    {
                        // Create a Unity action that will be called when the player dies
                        playerHealth.onDie.AddListener(new Action(OnPlayerDeath));
                        LoggerInstance.Msg("Successfully subscribed to player death event");
                    }
                    else
                    {
                        LoggerInstance.Error("Player health or onDie event is null");
                    }
                }
                else
                {
                    LoggerInstance.Error("Local player not found for death event subscription");
                }
            }
            catch (Exception ex)
            {
                LoggerInstance.Error($"Failed to subscribe to player death event: {ex.Message}");
            }
        }

        private void OnPlayerDeath()
        {
            // Disable freecam on death.
            if (_freeCamEnabled)
            {
                togglePlayerControllable(true);
                _freeCamEnabled = false;
            }

            // Close the menu if it's open.
            if(_uiVisible)
            {
                ToggleUI(false);
            }

            _needsStyleRecreation = true;
            _needsStyleRecreation = true;
        }
    }
}
