/*
 * Modern Cheat Menu
 * Core.LobbyPatch.cs
 */

namespace Modern_Cheat_Menu
{
    public partial class Core
    {
        private void ApplyLobbyPatch()
        {
            try
            {
                // Find the FishySteamworks transport
                var fishyTransports = Resources.FindObjectsOfTypeAll<Il2CppFishySteamworks.FishySteamworks>();
                if (fishyTransports != null && fishyTransports.Length > 0)
                {
                    var fishyTransport = fishyTransports[0];
                    if (fishyTransport != null)
                    {
                        // Directly change the maximum clients value
                        LoggerInstance.Msg($"Current maximum clients: {fishyTransport._maximumClients}");
                        fishyTransport._maximumClients = 16; // Change to your desired value
                        LoggerInstance.Msg($"Changed maximum clients to: {fishyTransport._maximumClients}");

                        // Also modify server socket if available
                        if (fishyTransport._server != null)
                        {
                            fishyTransport._server._maximumClients = 16;
                            LoggerInstance.Msg("Also updated server socket maximum clients");
                        }

                        ShowNotification("Lobby Size", "Maximum players increased to 16", NotificationType.Success);
                    }
                }
                else
                {
                    LoggerInstance.Error("Could not find FishySteamworks transport");
                    ShowNotification("Lobby Size", "Failed to modify - transport not found", NotificationType.Error);
                }
            }
            catch (Exception ex)
            {
                LoggerInstance.Error($"Error applying lobby size patch: {ex.Message}");
                ShowNotification("Lobby Size", "Failed to modify - " + ex.Message, NotificationType.Error);
            }
        }
    }
}
