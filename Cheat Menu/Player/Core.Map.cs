/*
 * Modern Cheat Menu
 * Core.Map.cs
 */

namespace Modern_Cheat_Menu
{
    public partial class Core
    {
        // Zoom and pan state, so each tab keeps its own view of the shared map.
        private class MapView
        {
            public float Zoom = 1f;
            public Vector2 Pan = Vector2.zero;
            public int DragButton = -1;
            public Vector2 DragStartMouse;
            public Vector2 DragStartPan;
        }

        private const float MaxMapZoom = 6f;
        private readonly MapView _teleportMapView = new MapView();
        private readonly MapView _playerMapView = new MapView();
        private Texture2D _mapTexture;
        private bool _isLoadingMap = false;

        private static readonly string[] MapSpriteNames = { "Map_Full", "DesertMap" };

        private Sprite ResolveMapSprite()
        {
            Sprite fromApp = null;
            foreach (var app in FindAllOfType<Il2CppScheduleOne.UI.Phone.Map.MapApp>())
            {
                if (app == null)
                    continue;
                var sp = app.MainMapSprite;
                //LoggerInstance.Msg($"[MapSprite] MapApp '{app.name}' MainMapSprite={(sp == null ? "null" : sp.name)}");
                if (sp != null && fromApp == null)
                    fromApp = sp;
            }
            if (fromApp != null)
                return fromApp;

            var sprites = Resources.FindObjectsOfTypeAll(Il2CppInterop.Runtime.Il2CppType.Of<Sprite>());
            if (sprites == null)
            {
                LoggerInstance.Error("[MapSprite] sprite enumeration returned null");
                return null;
            }

            foreach (string wanted in MapSpriteNames)
            {
                for (int i = 0; i < sprites.Length; i++)
                {
                    var sp = sprites[i]?.TryCast<Sprite>();
                    if (sp != null && string.Equals(sp.name, wanted, StringComparison.Ordinal))
                    {
                        //LoggerInstance.Msg($"[MapSprite] resolved by asset name '{wanted}' ({sp.rect.width}x{sp.rect.height})");
                        return sp;
                    }
                }
            }

            LoggerInstance.Error("[MapSprite] no candidate found");
            return null;
        }

        private IEnumerator LoadMapCoroutine()
        {
            yield return new WaitForSeconds(0.5f);

            try
            {
                var sprite = ResolveMapSprite();
                var texture = sprite != null ? CreateReadableTexture(sprite.texture) : null;
                if (texture != null)
                {
                    texture.hideFlags = HideFlags.HideAndDontSave;
                    _mapTexture = texture;
                    InitializePredefinedTeleports();
                }
            }
            catch (Exception ex)
            {
                LoggerInstance.Error($"Error loading map: {ex}");
            }

            // Wait before another attempt if it failed.
            if (_mapTexture == null)
                yield return new WaitForSeconds(5f);

            _isLoadingMap = false;
        }

        // Draws the map with player markers. Returns true if it was clicked, with the position from 0 to 1.
        private bool DrawMap(Rect frameRect, MapView view, bool clickable, out Vector2 clickedPosition)
        {
            clickedPosition = Vector2.zero;
            GUI.Box(frameRect, "", _panelStyle);

            if (_mapTexture == null)
            {
                if (!_isLoadingMap)
                {
                    _isLoadingMap = true;
                    MelonCoroutines.Start(LoadMapCoroutine());
                }
                DrawTintedLabel(frameRect, "Loading map...", _cardTitleStyle, _dimTextColor);
                return false;
            }

            const float inset = 6f;
            Rect viewRect = new Rect(frameRect.x + inset, frameRect.y + inset, frameRect.width - inset * 2f, frameRect.height - inset * 2f);
            Rect mapRect = GetMapRect(viewRect, view);

            GUI.BeginClip(viewRect);
            try
            {
                Rect clippedRect = new Rect(mapRect.x - viewRect.x, mapRect.y - viewRect.y, mapRect.width, mapRect.height);
                SafeDrawTexture(clippedRect, _mapTexture);
                DrawPlayerMarkers(clippedRect);
            }
            finally
            {
                GUI.EndClip();
            }

            // Drawn before handling input, so clicks on the buttons don't reach the map.
            DrawMapControls(viewRect, mapRect, view, clickable);
            return HandleMapInput(viewRect, mapRect, view, clickable, out clickedPosition);
        }

        // Fits the map in the view, then applies zoom and pan without leaving the view's edges.
        private Rect GetMapRect(Rect viewRect, MapView view)
        {
            float fit = Mathf.Min(viewRect.width / _mapTexture.width, viewRect.height / _mapTexture.height);
            float width = _mapTexture.width * fit * view.Zoom;
            float height = _mapTexture.height * fit * view.Zoom;

            float maxPanX = Mathf.Max(0f, (width - viewRect.width) / 2f);
            float maxPanY = Mathf.Max(0f, (height - viewRect.height) / 2f);
            view.Pan = new Vector2(Mathf.Clamp(view.Pan.x, -maxPanX, maxPanX), Mathf.Clamp(view.Pan.y, -maxPanY, maxPanY));

            return new Rect(
                viewRect.x + (viewRect.width - width) / 2f + view.Pan.x,
                viewRect.y + (viewRect.height - height) / 2f + view.Pan.y,
                width,
                height);
        }

        // Keeps the point under the focus in place.
        private static void ZoomMap(Rect viewRect, Rect mapRect, MapView view, Vector2 focus, float factor)
        {
            float newZoom = Mathf.Clamp(view.Zoom * factor, 1f, MaxMapZoom);
            float scale = newZoom / view.Zoom;
            Vector2 mapCenter = new Vector2(mapRect.x + mapRect.width / 2f, mapRect.y + mapRect.height / 2f);
            Vector2 viewCenter = new Vector2(viewRect.x + viewRect.width / 2f, viewRect.y + viewRect.height / 2f);

            view.Pan = focus + (mapCenter - focus) * scale - viewCenter;
            view.Zoom = newZoom;
        }

        private void DrawMapControls(Rect viewRect, Rect mapRect, MapView view, bool clickable)
        {
            const float padding = 6f;
            const float spacing = 4f;
            float y = viewRect.y + padding;
            Rect resetRect = new Rect(viewRect.xMax - padding - 60f, y, 60f, RowHeight);
            Rect zoomInRect = new Rect(resetRect.x - spacing - 30f, y, 30f, RowHeight);
            Rect zoomOutRect = new Rect(zoomInRect.x - spacing - 30f, y, 30f, RowHeight);
            Vector2 center = new Vector2(viewRect.x + viewRect.width / 2f, viewRect.y + viewRect.height / 2f);

            if (GUI.Button(zoomOutRect, "-", _buttonStyle))
                ZoomMap(viewRect, mapRect, view, center, 0.8f);

            if (GUI.Button(zoomInRect, "+", _buttonStyle))
                ZoomMap(viewRect, mapRect, view, center, 1.25f);

            if (GUI.Button(resetRect, "Reset", _buttonStyle))
            {
                view.Zoom = 1f;
                view.Pan = Vector2.zero;
            }

            // Only shown beside the map, not over it.
            Rect hintRect = new Rect(viewRect.x + padding, y, 200f, 60f);
            if (mapRect.x >= hintRect.xMax)
            {
                string hint = clickable ? "Click to teleport\nScroll to zoom\nMiddle-drag to move" : "Scroll to zoom\nDrag to move";
                DrawTintedLabel(hintRect, hint, _mapHintStyle, _dimTextColor);
            }
        }

        private static bool HandleMapInput(Rect viewRect, Rect mapRect, MapView view, bool clickable, out Vector2 clickedPosition)
        {
            clickedPosition = Vector2.zero;
            Event current = Event.current;
            Vector2 mouse = current.mousePosition;

            if (view.DragButton >= 0)
            {
                if (!Input.GetMouseButton(view.DragButton))
                {
                    view.DragButton = -1;
                }
                else if (current.type == EventType.MouseDrag)
                {
                    view.Pan = view.DragStartPan + (mouse - view.DragStartMouse);
                    current.Use();
                }
                return false;
            }

            if (!viewRect.Contains(mouse))
                return false;

            if (current.type == EventType.ScrollWheel)
            {
                ZoomMap(viewRect, mapRect, view, mouse, current.delta.y < 0f ? 1.15f : 1f / 1.15f);
                current.Use();
            }
            else if (current.type == EventType.MouseDown)
            {
                if (current.button == 2 || (current.button == 0 && !clickable))
                {
                    view.DragButton = current.button;
                    view.DragStartMouse = mouse;
                    view.DragStartPan = view.Pan;
                    current.Use();
                }
                else if (current.button == 0 && mapRect.Contains(mouse))
                {
                    clickedPosition = new Vector2((mouse.x - mapRect.x) / mapRect.width, (mouse.y - mapRect.y) / mapRect.height);
                    current.Use();
                    return true;
                }
            }

            return false;
        }

        private void DrawPlayerMarkers(Rect mapRect)
        {
            foreach (var playerInfo in _onlinePlayers)
            {
                if (playerInfo != null && !playerInfo.IsLocal)
                    DrawPlayerMarker(mapRect, playerInfo);
            }

            // Drawn last to stay on top.
            foreach (var playerInfo in _onlinePlayers)
            {
                if (playerInfo != null && playerInfo.IsLocal)
                    DrawPlayerMarker(mapRect, playerInfo);
            }
        }

        private void DrawPlayerMarker(Rect mapRect, OnlinePlayerInfo playerInfo)
        {
            if (playerInfo.Player == null || !TryGetMapPosition(playerInfo.Player.transform.position, out var position))
                return;

            const float size = 12f;
            float x = mapRect.x + position.x * mapRect.width;
            float y = mapRect.y + position.y * mapRect.height;

            Color originalColor = GUI.color;
            GUI.color = originalColor * (playerInfo.IsLocal ? _accentColor : _warningColor);
            SafeDrawTexture(new Rect(x - size / 2f, y - size / 2f, size, size), _markerTexture);
            GUI.color = originalColor;

            // The local label goes above the marker and others below, so they stay readable when close together.
            string name = playerInfo.IsLocal ? "You" : playerInfo.Name;
            Rect labelRect = new Rect(x - 75f, playerInfo.IsLocal ? y - size / 2f - 16f : y + size / 2f, 150f, 16f);
            DrawTintedLabel(new Rect(labelRect.x + 1f, labelRect.y + 1f, labelRect.width, labelRect.height), name, _markerLabelStyle, Color.black);
            DrawTintedLabel(labelRect, name, _markerLabelStyle, Color.white);
        }

        // Converts a world position to a map position, from 0 to 1 with the origin at the top left.
        private static bool TryGetMapPosition(Vector3 worldPosition, out Vector2 position)
        {
            position = Vector2.zero;
            var utility = MapPositionUtility.Instance;
            if (utility == null)
                return false;

            Vector2 offset = utility.GetMapPosition(worldPosition);
            position = new Vector2(0.5f + offset.x / utility.MapDimensions, 0.5f - offset.y / utility.MapDimensions);
            return true;
        }

        // The inverse of TryGetMapPosition.
        private void TeleportToMapPosition(Vector2 position)
        {
            var utility = MapPositionUtility.Instance;
            if (utility == null || utility.OriginPoint == null)
            {
                ShowNotification("Teleport", "Map position is not available", NotificationType.Error);
                return;
            }

            Vector3 origin = utility.OriginPoint.position;
            float mapSize = utility.MapDimensions / utility.conversionFactor; // In meters.
            float x = origin.x + (position.x - 0.5f) * mapSize;
            float z = origin.z + (0.5f - position.y) * mapSize;

            if (TryFindGround(new Vector3(x, 1000f, z), 2000f, out var ground))
                TeleportPlayer(ground, true);
            else
                ShowNotification("Teleport", "No ground found there", NotificationType.Warning);
        }

        private void InitializePredefinedTeleports()
        {
            _predefinedTeleports.Clear();

            try
            {
                var mapInstance = Map.Instance;
                if (mapInstance == null) return;

                // Add special locations
                if (mapInstance.PoliceStation != null)
                {
                    _predefinedTeleports["Police Station"] = mapInstance.PoliceStation.transform.position;
                }

                if (mapInstance.MedicalCentre != null)
                {
                    _predefinedTeleports["Medical Centre"] = mapInstance.MedicalCentre.transform.position;
                }

                // Add region-based teleports
                var regions = mapInstance.Regions;
                if (regions != null)
                {
                    foreach (var region in regions)
                    {
                        if (region != null && !string.IsNullOrEmpty(region.Name))
                        {
                            // For regions with delivery locations, add those as teleport points
                            var deliveryLocations = region.RegionDeliveryLocations;
                            if (deliveryLocations != null && deliveryLocations.Length > 0)
                            {
                                int count = 0;
                                foreach (var location in deliveryLocations)
                                {
                                    if (location != null && location.transform != null)
                                    {
                                        count++;
                                        string locationName = !string.IsNullOrEmpty(location.name) ?
                                        location.name : $"Location {count}";

                                        _predefinedTeleports[$"{region.Name} - {locationName}"] = location.transform.position;

                                        // Limit to 5 locations per region to avoid cluttering the list
                                        if (count >= 5) break;
                                    }
                                }
                            }
                        }
                    }
                }

                // Add other players' positions
                var playerList = Il2CppScheduleOne.PlayerScripts.Player.PlayerList;
                if (playerList != null && playerList.Count > 0)
                {
                    foreach (var player in playerList)
                    {
                        if (player != null && !IsLocalPlayer(player))
                        {
                            _predefinedTeleports[$"Player: {player.name}"] = player.transform.position;
                        }
                    }
                }

                LoggerInstance.Msg($"Initialized {_predefinedTeleports.Count} predefined teleport locations");
            }
            catch (Exception ex)
            {
                LoggerInstance.Error($"Error initializing predefined teleports: {ex.Message}");
            }
        }

        // Locations can be slightly above or below the floor, so look for it around them.
        private void TeleportToLocation(Vector3 location)
        {
            bool found = TryFindGround(location + Vector3.up * 2f, 5f, out var ground);
            TeleportPlayer(found ? ground : location, true);
        }

        // Finds the first solid surface below a point, preferring ground layers and ignoring trigger zones.
        private static bool TryFindGround(Vector3 start, float distance, out Vector3 ground)
        {
            int groundLayers = LayerMask.GetMask("Ground", "Terrain", "Default");
            bool found = Physics.Raycast(start, Vector3.down, out var hit, distance, groundLayers, QueryTriggerInteraction.Ignore)
                || Physics.Raycast(start, Vector3.down, out hit, distance, ~0, QueryTriggerInteraction.Ignore);

            ground = found ? hit.point : Vector3.zero;
            return found;
        }
    }
}
