/*
 * Modern Cheat Menu
 * Core.ItemCommands.cs
 */

namespace Modern_Cheat_Menu
{
    public partial class Core
    {
        private IEnumerator SpawnItemViaConsoleCoroutine(string itemId, int quantity, Il2CppScheduleOne.ItemFramework.EQuality quality)
        {
            bool success = false;
            Exception caughtException = null;

            try
            {
                // The console command has no quality argument, so quality items are added directly.
                if (!TryAddQualityItem(itemId, quantity, quality))
                {
                    var addList = new Il2CppSystem.Collections.Generic.List<string>();
                    addList.Add(itemId);
                    addList.Add(quantity.ToString());
                    new Il2CppScheduleOne.Console.AddItemToInventoryCommand().Execute(addList);
                }
            }
            catch (Exception ex)
            {
                caughtException = ex;
            }

            yield return null; // Wait one frame

            if (caughtException != null)
            {
                LoggerInstance.Error($"Add item failed: {caughtException}");
                yield break;
            }

            // Final cleanup
            try
            {
                CursorManager.Instance.SetCursorAppearance(CursorManager.ECursorType.Default);
            }
            catch (System.Exception ex)
            {
                LoggerInstance.Error($"Failed to spawn the item: {ex.Message}");
            }
        }

        // Returns false if the item has no quality, leaving it to the console command.
        private bool TryAddQualityItem(string itemId, int quantity, Il2CppScheduleOne.ItemFramework.EQuality quality)
        {
            var definition = Il2CppScheduleOne.Registry.GetItem(itemId);
            var inventory = PlayerSingleton<PlayerInventory>.Instance;
            if (definition == null || inventory == null)
                return false;

            var probe = definition.GetDefaultInstance(1);
            if (probe == null || probe.TryCast<Il2CppScheduleOne.ItemFramework.QualityItemInstance>() == null)
                return false;

            // Split into stacks so no instance exceeds the item's stack limit.
            int stackLimit = Math.Max(1, definition.StackLimit);
            int remaining = quantity;
            while (remaining > 0)
            {
                int count = Math.Min(remaining, stackLimit);
                var instance = definition.GetDefaultInstance(count);
                if (!inventory.CanItemFitInInventory(instance, count))
                {
                    ShowNotification("Spawn Item", "Inventory is full", NotificationType.Warning);
                    break;
                }

                instance.TryCast<Il2CppScheduleOne.ItemFramework.QualityItemInstance>().SetQuality(quality);
                inventory.AddItemToInventory(instance);
                remaining -= count;
            }

            return true;
        }

        // Updated spawn caller
        private void SpawnItemViaConsole(string itemId, int quantity, Il2CppScheduleOne.ItemFramework.EQuality quality)
        {
            MelonCoroutines.Start(SpawnItemViaConsoleCoroutine(itemId, quantity, quality));
        }

        private static string GetPackageTypeLabel(string packageType)
        {
            return string.IsNullOrEmpty(packageType) ? "" : char.ToUpper(packageType[0]) + packageType.Substring(1);
        }

        private static Il2CppScheduleOne.Product.ProductItemInstance GetHeldProduct(PlayerInventory inventory, out HotbarSlot slot)
        {
            slot = inventory != null ? inventory.equippedSlot : null;
            return slot != null && slot.ItemInstance != null
                ? slot.ItemInstance.TryCast<Il2CppScheduleOne.Product.ProductItemInstance>()
                : null;
        }

        // Packages the held product stack. Done directly: the console command only supports baggie/jar.
        private void PackageProductCommand(string packageType)
        {
            try
            {
                var inventory = PlayerSingleton<PlayerInventory>.Instance;
                var product = GetHeldProduct(inventory, out var slot);
                if (product == null)
                {
                    ShowNotification("Package Product", "Hold a product to package it", NotificationType.Warning);
                    return;
                }

                var packaging = Il2CppScheduleOne.Registry.GetItem(packageType)?.TryCast<Il2CppScheduleOne.Product.Packaging.PackagingDefinition>();
                if (packaging == null)
                {
                    ShowNotification("Package Product", $"Unknown packaging: {packageType}", NotificationType.Error);
                    return;
                }

                // Work in base units so already-packaged stacks convert correctly.
                int unitsPerItem = product.AppliedPackaging != null ? product.AppliedPackaging.Quantity : 1;
                int totalUnits = product.Quantity * unitsPerItem;
                int packages = totalUnits / packaging.Quantity;
                int leftover = totalUnits % packaging.Quantity;

                if (packages == 0)
                {
                    ShowNotification("Package Product", $"A {packageType} needs {packaging.Quantity} units, holding {totalUnits}", NotificationType.Warning);
                    return;
                }

                var packaged = product.GetCopy(packages).TryCast<Il2CppScheduleOne.Product.ProductItemInstance>();
                packaged.SetPackaging(packaging);
                slot.SetStoredItem(packaged, false);

                // Units that don't fill a whole package go back to the inventory unpackaged.
                if (leftover > 0)
                {
                    var rest = product.GetCopy(leftover).TryCast<Il2CppScheduleOne.Product.ProductItemInstance>();
                    rest.SetPackaging(null);
                    inventory.AddItemToInventory(rest);
                }

                string leftoverText = leftover > 0 ? $", {leftover} left over" : "";
                ShowNotification("Package Product", $"Packaged into {packages} {packageType}(s){leftoverText}", NotificationType.Success);
            }
            catch (System.Exception ex)
            {
                LoggerInstance.Error($"Error packaging product: {ex.Message}");
                ShowNotification("Error", "Failed to package product", NotificationType.Error);
            }
        }

        // Unpackages the held product stack. Whatever doesn't fit in the inventory stays packaged in the slot.
        private void UnpackageProductCommand()
        {
            try
            {
                var inventory = PlayerSingleton<PlayerInventory>.Instance;
                var product = GetHeldProduct(inventory, out var slot);
                if (product == null || product.AppliedPackaging == null)
                {
                    ShowNotification("Unpackage Product", "Hold a packaged product to unpackage it", NotificationType.Warning);
                    return;
                }

                int unitsPerPackage = product.AppliedPackaging.Quantity;
                int packagesPerStack = Il2CppScheduleOne.Registry.GetItem(product.ID).StackLimit / unitsPerPackage;
                if (packagesPerStack < 1)
                {
                    ShowNotification("Unpackage Product", "One package holds more than a full stack", NotificationType.Warning);
                    return;
                }

                // Fill other slots first; the last stack replaces the held one.
                int total = product.Quantity;
                int remaining = total;
                while (remaining > packagesPerStack)
                {
                    var stack = CreateUnpackaged(product, packagesPerStack * unitsPerPackage);
                    if (!inventory.CanItemFitInInventory(stack, stack.Quantity))
                        break;

                    inventory.AddItemToInventory(stack);
                    remaining -= packagesPerStack;
                }

                if (remaining <= packagesPerStack)
                {
                    slot.SetStoredItem(CreateUnpackaged(product, remaining * unitsPerPackage), false);
                    ShowNotification("Unpackage Product", $"Unpackaged into {total * unitsPerPackage} units", NotificationType.Success);
                }
                else
                {
                    if (remaining < total)
                        slot.SetStoredItem(product.GetCopy(remaining), false);
                    ShowNotification("Unpackage Product", $"Inventory is full, {remaining} left packaged", NotificationType.Warning);
                }
            }
            catch (System.Exception ex)
            {
                LoggerInstance.Error($"Error unpackaging product: {ex.Message}");
                ShowNotification("Error", "Failed to unpackage product", NotificationType.Error);
            }
        }

        private static Il2CppScheduleOne.Product.ProductItemInstance CreateUnpackaged(Il2CppScheduleOne.Product.ProductItemInstance product, int quantity)
        {
            var copy = product.GetCopy(quantity).TryCast<Il2CppScheduleOne.Product.ProductItemInstance>();
            copy.SetPackaging(null);
            return copy;
        }

        private void SetItemQuality(Il2CppScheduleOne.ItemFramework.EQuality quality)
        {
            try
            {
                // Create parameter list with just the quality value
                var qualityList = new Il2CppSystem.Collections.Generic.List<string>();
                qualityList.Add(((int)quality).ToString());

                // Execute with the parameter list
                var cmd = new Il2CppScheduleOne.Console.SetQuality();
                cmd.Execute(qualityList);

                ShowNotification("Item Quality", $"Set to {quality} quality", NotificationType.Success);
            }
            catch (System.Exception ex)
            {
                LoggerInstance.Error($"Error setting item quality: {ex.Message}");
                ShowNotification("Error", "Failed to set item quality", NotificationType.Error);
            }
        }
    }
}
