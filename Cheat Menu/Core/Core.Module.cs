/*
 * Modern Cheat Menu
 * Core.Module.cs
 * ---------- Commands To Implement ----------
 * setowned, setqueststate, setquestentrystate, setemotion, setunlocked, setrelationship, addemployee
 * setdiscovered
 * ---------- Function Ideas ----------
 * Make every ATM spit out cash of any quantity and dollar amount. (Call it make it rain)
 * Make everyone/person puke
 * Tase everyone/person
 * Arrest everyone/person
 * Give everyone/person wanted level
 * Spam throw cars at people/everyone
 * Control vehicles on the map, maybe remote control someone's.
 * Trash Tornado around player/everyone?
 * Freeze their inputs/character controls
 */

[assembly: MelonInfo(typeof(Modern_Cheat_Menu.Core), Modern_Cheat_Menu.ModInfo.Name, Modern_Cheat_Menu.ModInfo.Version, Modern_Cheat_Menu.ModInfo.Author, null)]
[assembly: MelonGame(Modern_Cheat_Menu.ModInfo.GameDevelopers, Modern_Cheat_Menu.ModInfo.NameOfGame)]
[assembly: HarmonyDontPatchAll]

namespace Modern_Cheat_Menu
{
    public partial class Core
    {

        // HarmonyLib initialization.
        private HarmonyLib.Harmony _harmony;

        // Add dictionary for text fields
        private Dictionary<string, CustomTextField> _textFields = new Dictionary<string, CustomTextField>();

        // Commands
        private List<CommandCategory> _categories = new List<CommandCategory>();

        // Items
        private Dictionary<string, string> _itemDictionary = new Dictionary<string, string>();
        private Dictionary<string, Texture2D> _itemIcons = new Dictionary<string, Texture2D>();
        private Dictionary<string, List<string>> _itemCache = new Dictionary<string, List<string>>();
        private Dictionary<string, bool> _qualitySupportCache = new Dictionary<string, bool>();
        private Dictionary<string, List<string>> _itemQualityCache = new Dictionary<string, List<string>>();
        private Dictionary<string, EItemCategory> _itemCategories = new Dictionary<string, EItemCategory>();
        private int _selectedItemCategoryIndex = -1;
        private Vector2 _itemCategoryScroll = Vector2.zero;
        private GUIStyle _itemNameStyle;
        private GUIStyle _itemCategoryStyle;
        private GUIStyle _itemCategoryActiveStyle;


        // Vehicles
        private Dictionary<string, List<string>> _vehicleCache = new Dictionary<string, List<string>>();

        // Network
        private Il2CppFishySteamworks.Server.ServerSocket _discoveredServerSocket;

        // Keybinds & Menu
        private MelonPreferences_Category _keybindCategory;
        private MelonPreferences_Entry<string> _menuToggleKeyEntry;
        private MelonPreferences_Entry<string> _explosionKeyEntry;
        private static bool _isCapturingKey = false;
        private MelonPreferences_Entry<string> _currentKeyCaptureEntry;

        // Static fields to be used across the class
        private static KeyCode _currentMenuToggleKey = KeyCode.F10;
        private static KeyCode _currentExplosionAtCrosshairKey = KeyCode.LeftAlt;
        private KeyCode CurrentMenuToggleKey => _currentMenuToggleKey;
        private KeyCode CurrentExplosionAtCrosshairKey => _currentExplosionAtCrosshairKey;
        private Vector2 _playerScrollPosition = Vector2.zero;
        private Vector2 _settingsScrollPosition = Vector2.zero;

        // UI settings
        private bool _uiVisible = false;
        private Rect _windowRect = new Rect(20, 20, 900, 650);
        private Vector2 _scrollPosition = Vector2.zero;
        private int _selectedCategoryIndex = 0;
        private float _fadeInProgress = 0f;
        private bool _isInitialized = false;
        private float _uiScale = 1.0f;
        private bool _showSettings = false;
        private bool _isDragging = false;
        private Vector2 _dragOffset;
        private bool _stylesInitialized = false;
        private bool _needsTextureRecreation = false;
        private bool _needsStyleRecreation = false;
        private MelonPreferences_Entry<float> _menuPosXEntry;
        private MelonPreferences_Entry<float> _menuPosYEntry;

        // Animation timers
        private float _menuAnimationTime = 0f;
        private Dictionary<string, float> _commandAnimations = new Dictionary<string, float>();
        private Dictionary<string, float> _buttonHoverAnimations = new Dictionary<string, float>();
        private Dictionary<string, float> _toggleAnimations = new Dictionary<string, float>();
        private Dictionary<string, Vector2> _itemGridAnimations = new Dictionary<string, Vector2>();

        // Player booleans & shit
        private static bool _staticPlayerGodmodeEnabled = false;
        private bool _playerGodmodeEnabled = false;
        private object _godModeCoroutine = null;
        private bool _playerNeverWantedEnabled = false;
        private object _neverWantedCoroutine = null;
        private static string _localPlayerName = ""; // Store the local player name for checking

        // New weapon cheat settings
        private bool _unlimitedAmmoEnabled = false;
        private object _unlimitedAmmoCoroutine = null;
        private object _perfectAccuracyCoroutine = null;
        private bool _aimbotEnabled = false;
        private object _aimbotCoroutine = null;
        private float _aimbotRange = 50f; // Maximum range to detect enemies
        private bool _autoFireEnabled = false;
        private float _autoFireDelay = 0.5f; // Delay between auto shots
        private bool _perfectAccuracyEnabled = false;
        private bool _noRecoilEnabled = false;
        private object _noRecoilCoroutine = null;
        private bool _oneHitKillEnabled = false;
        private bool _npcsPacifiedEnabled = false;
        private object _pacifyNPCsCoroutine = null;
        private bool _forceCrosshairAlwaysVisible = false;
        private bool _explosionAtCrosshairEnabled = true;
        private MelonPreferences_Entry<bool> _explosionEnabledEntry;

        // Free camera settings
        private bool _freeCamEnabled = false;

        // IMGUI Styling
        private GUISkin _customSkin;
        private Texture2D _backgroundTexture;
        private Texture2D _panelTexture;
        private Texture2D _buttonNormalTexture;
        private Texture2D _buttonHoverTexture;
        private Texture2D _buttonActiveTexture;
        private Texture2D _toggleOnTexture;
        private Texture2D _toggleOffTexture;
        private Texture2D _sliderThumbTexture;
        private Texture2D _sliderTrackTexture;
        private Texture2D _inputFieldTexture;
        private Texture2D _inputFieldFocusedTexture;
        private Texture2D _clearTexture;
        private Texture2D _headerTexture;
        private Texture2D _categoryTabTexture;
        private Texture2D _categoryTabActiveTexture;
        private Texture2D _checkmarkTexture;
        private Texture2D _closeIconTexture;
        private Texture2D _glowTexture;
        private GUIStyle _labelStyle;
        private Texture2D _warningTexture;

        // Styles
        private GUIStyle _windowStyle;
        private GUIStyle _titleStyle;
        private GUIStyle _subHeaderStyle;
        private GUIStyle _categoryButtonStyle;
        private GUIStyle _categoryButtonActiveStyle;
        private GUIStyle _commandLabelStyle;
        private GUIStyle _buttonStyle;
        private GUIStyle _iconButtonStyle;
        private GUIStyle _iconButtonActiveStyle;
        private GUIStyle _toggleButtonStyle;
        private GUIStyle _toggleButtonActiveStyle;
        private GUIStyle _sliderStyle;
        private GUIStyle _sliderThumbStyle;
        private GUIStyle _inputFieldStyle;
        private GUIStyle _searchBoxStyle;
        private GUIStyle _tooltipStyle;
        private GUIStyle _itemButtonStyle;
        private GUIStyle _itemSelectedStyle;
        private GUIStyle _closeButtonStyle;
        private GUIStyle _statusStyle;
        private GUIStyle _panelStyle;
        private GUIStyle _contentStyle;
        private GUIStyle _separatorStyle;

        // Colors
        private Color _backgroundColor = new Color(0.08f, 0.08f, 0.12f, 0.95f);
        private Color _panelColor = new Color(0.12f, 0.12f, 0.16f, 0.95f);
        private Color _accentColor = new Color(0.15f, 0.55f, 0.95f, 1f); // Blue accent
        private Color _secondaryAccentColor = new Color(0.15f, 0.85f, 0.55f); // Green accent
        private Color _warningColor = new Color(0.95f, 0.55f, 0.15f); // Orange warning
        private Color _dangerColor = new Color(0.95f, 0.25f, 0.25f); // Red danger
        private Color _textColor = new Color(0.9f, 0.9f, 0.9f);
        private Color _dimTextColor = new Color(0.7f, 0.7f, 0.75f);
        private Color _headerColor = new Color(0.15f, 0.15f, 0.2f, 0.8f);
        private Color _borderColor = new Color(0.22f, 0.22f, 0.3f, 0.95f);
        private Color _inputFieldColor = new Color(0.05f, 0.05f, 0.08f, 1f);

        // Layout, in pixels. Corner radii double as the 9-slice borders of the matching styles.
        private const float HeaderHeight = 40f;
        private const float HeaderButtonSize = 28f;
        private const int IconSize = 18;
        private const int WindowRadius = 10;
        private const int PanelRadius = 8;
        private const int ControlRadius = 6;
        private const float ContentMargin = 20f;
        private const float ContentTop = 90f;
        private const float PanelPadding = 12f;
        private const float RowHeight = 26f;
        private const float RowSpacing = 8f;
        private const float TwoRowPanelHeight = PanelPadding * 2f + RowHeight * 2f + RowSpacing;

        // Item manager state
        private string _itemSearchText = "";
        private Vector2 _itemScrollPosition = Vector2.zero;
        private int _itemsPerRow = 5;
        private int _selectedItemIndex = -1;
        private int _heldQualityIndex = 4; // Default to Heavenly (4)
        private int _spawnQualityIndex = 4;
        private string _selectedItemId = "";
        private string _quantityInput = "1";
        private float _timeScaleValue = 1.0f;
        private float _timeHours = 12.0f;
        private float _timeMinutes = 0.0f;
        private bool _showTooltip = false;
        private string _currentTooltip = "";
        private Vector2 _tooltipPosition;
        private float _tooltipTimer = 0f;
        private int _tooltipItemId = -1;
        private bool _itemListHovered = false;

        // Settings
        private bool _enableBlur = true;
        private bool _enableAnimations = true;
        private bool _enableGlow = true;
        private bool _darkTheme = true;
        private float _uiOpacity = 0.95f;

        // Player Window
        public class OnlinePlayerInfo
        {
            public Il2CppScheduleOne.PlayerScripts.Player Player { get; set; }
            public string Name { get; set; }
            public string SteamID { get; set; }
            public string ServerBindAddress { get; set; }
            public string ClientAddress { get; set; }
            public PlayerHealth Health { get; set; }
            public bool IsLocal { get; set; }
            public bool ExplodeLoop { get; set; }
        }

        private List<OnlinePlayerInfo> _onlinePlayers = new List<OnlinePlayerInfo>();
        private float _lastPlayerRefreshTime = 0f;
        private const float PLAYER_REFRESH_INTERVAL = 7f; // Refresh every 7 seconds
        private NetworkObject _cachedPlayerObject = null;
        private Equippable_RangedWeapon _cachedWeapon = null;
        private float _lastWeaponCheckTime = 0f;
        private const float WEAPON_CACHE_INTERVAL = 1f; // Check weapon cache every second
        private string _packageType = "baggie";
        // Packaging item IDs, listed in the held item panel.
        private static readonly string[] PackageTypes = { "baggie", "jar", "brick" };

        private GameObject mapTeleportObject;
        private Texture2D _mapTexture;
        private EMapRegion _hoveredRegion = EMapRegion.Downtown; // Default value
        private Dictionary<EMapRegion, Color> _regionColors = new Dictionary<EMapRegion, Color>();
        private Dictionary<EMapRegion, Rect> _regionRects = new Dictionary<EMapRegion, Rect>();
        private Dictionary<string, Vector3> _predefinedTeleports = new Dictionary<string, Vector3>();
        private Rect _mapRect;
        private Vector2 _lastClickPosition = Vector2.zero;
        private Vector2 _dragStartOffset;
        private Vector2 _dragStartPos;
        private Vector2 _mapPanOffset = Vector2.zero;
        private bool _mapInitialized = false;
        private bool _isCapturingMap = false;
        private bool _isDraggingMap = false;
        private float _mapZoom = 1.0f;
        private float _maxZoom = 2.5f;
        private bool _mapBoundsResolved = false;
        private Vector3 _mapOriginWorld = Vector3.zero;
        private Vector3 _mapEdgeWorld = Vector3.zero;
        private static bool _drawTextureStubbed = false;
        private readonly Dictionary<Texture, GUIStyle> _textureStyles = new Dictionary<Texture, GUIStyle>();

        public enum EQuality
        {
            Trash = 0,
            Poor = 1,
            Standard = 2,
            Premium = 3,
            Heavenly = 4
        }

        public enum ParameterType
        {
            Input,
            Dropdown
        }

        public class CommandParameter
        {
            public string Name { get; set; }
            public string Placeholder { get; set; }
            public ParameterType Type { get; set; }
            public string ItemCacheKey { get; set; }
            public string Value { get; set; }
        }

        public class Command
        {
            public string Name { get; set; }
            public string Description { get; set; }
            public System.Action<string[]> Handler { get; set; }
            public List<CommandParameter> Parameters { get; set; } = new List<CommandParameter>();
        }

        public class CommandCategory
        {
            public string Name { get; set; }
            public List<Command> Commands { get; set; } = new List<Command>();
        }

        public class NetworkPlayerCategory
        {
            public string Name { get; set; }
            public List<Command> Commands { get; set; } = new List<Command>();
        }

        // public class OnlinePlayerInfo
        // {
        //     public Il2CppScheduleOne.PlayerScripts.Player Player { get; set; }
        //     public string Name { get; set; }
        //     public string SteamID { get; set; }
        //     public string ServerBindAddress { get; set; }
        //     public string ClientAddress { get; set; }
        //     public PlayerHealth Health { get; set; }
        //     public bool IsLocal { get; set; }
        //     public bool ExplodeLoop { get; set; }
        //     public bool HasHealth { get; set; }
        //     public bool IsAlive { get; set; }
        //     public float CurrentHealth { get; set; }
        //     public float MaxHealth { get; set; }
        //     public float HealthPercent { get; set; }
        // }
    }
}
