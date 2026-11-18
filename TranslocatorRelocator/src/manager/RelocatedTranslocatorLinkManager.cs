using System.Linq;
using System;
using System.Text;
using System.Collections.Generic;
using TranslocatorRelocator.src.block;
using Vintagestory.API.Server;
using Vintagestory.API.MathTools;
using Vintagestory.API.Util;
using Vintagestory.API.Common;

namespace TranslocatorRelocator.src.manager
{
    public class RelocatedTranslocatorLinkManager
    {
        public ICoreServerAPI api;
        public Dictionary<BlockPos, string> rtData; //Relocated Translocator Data
        public Dictionary<string, List<BlockPos>> links = new();
        const string RTKEY = "rtData";
        private const string MapModesSaveKey = "trfMapTravelModesV1";
        private const string TravelSettingsSaveKey = "trfNetworkTravelSettingsV1";
        private Dictionary<BlockPos, bool> mapTravelModes = new();
        private Dictionary<string, NetworkTravelSettings> travelSettings = new();

        public RelocatedTranslocatorLinkManager(ICoreServerAPI api)
        {
            this.api = api;
            RegisterCommands(api);
        }

        public void Loading()
        {
            byte[] data = api.WorldManager.SaveGame.GetData(RTKEY);
            if (data != null)
            {
                rtData = SerializerUtil.Deserialize<Dictionary<BlockPos, string>>(data);
                UpdateLinks();
            }
            else
            {
                rtData = new Dictionary<BlockPos, string>();
            }

            travelSettings = new();
            byte[] travelData = api.WorldManager.SaveGame.GetData(TravelSettingsSaveKey);
            if (travelData != null)
            {
                try
                {
                    var saved = SerializerUtil.Deserialize<Dictionary<string, NetworkTravelSettings>>(travelData);
                    if (saved != null)
                    {
                        foreach (var (key, settings) in saved)
                        {
                            if (!links.ContainsKey(key) || settings == null) continue;
                            SetTravelSettings(key, settings.ChargeUpTenths, NetworkTravelSettings.MigrateLanding(settings.Landing));
                        }
                    }
                }
                catch (Exception ex)
                {
                    api.Logger.Warning("Could not read translocator network travel settings: {0}", ex.Message);
                }
            }

            byte[] modeData = api.WorldManager.SaveGame.GetData(MapModesSaveKey);
            if (modeData == null) return;
            try
            {
                mapTravelModes = SerializerUtil.Deserialize<Dictionary<BlockPos, bool>>(modeData) ?? new();
            }
            catch (Exception ex)
            {
                api.Logger.Warning("Could not read the translocator map mode cache: {0}", ex.Message);
            }
        }

        public void Saving()
        {
            api.WorldManager.SaveGame.StoreData(RTKEY, SerializerUtil.Serialize(rtData));
            api.WorldManager.SaveGame.StoreData(MapModesSaveKey, SerializerUtil.Serialize(mapTravelModes));
            api.WorldManager.SaveGame.StoreData(TravelSettingsSaveKey, SerializerUtil.Serialize(travelSettings));
        }

        private static readonly NetworkTravelSettings DefaultTravelSettings = new();

        internal NetworkTravelSettings GetTravelSettings(string key) =>
            key != null && travelSettings.TryGetValue(key, out var settings) ? settings : DefaultTravelSettings;

        internal void SetTravelSettings(string key, int chargeUpTenths, TravelLanding landing)
        {
            travelSettings[key] = new NetworkTravelSettings
            {
                ChargeUpTenths = TranslocatorChargeUp.Validate(chargeUpTenths),
                Landing = NetworkTravelSettings.IsLanding(landing) ? landing : TravelLanding.Front
            };
        }

        internal void RecordMapTravelMode(BlockPos position, bool goHome)
        {
            if (rtData?.ContainsKey(position) == true &&
                (!mapTravelModes.TryGetValue(position, out bool savedMode) || savedMode != goHome))
                mapTravelModes[position.Copy()] = goHome;
        }

        internal bool TryGetMapTravelMode(BlockPos position, out bool goHome)
        {
            return mapTravelModes.TryGetValue(position, out goHome);
        }

        internal void BackfillMapTravelModes()
        {
            int chunkSize = api.WorldManager.ChunkSize;
            // This API reads detached saved columns before RunGame. Group nearby translocators
            // so each column is read at most once, and retain only their travel modes.
            var unknownColumns = rtData
                .Where(pair => pair.Key.dimension == 0 && !string.IsNullOrEmpty(pair.Value) &&
                    !mapTravelModes.ContainsKey(pair.Key))
                .Select(pair => pair.Key)
                .GroupBy(pos => (X: pos.X / chunkSize, Z: pos.Z / chunkSize));
            foreach (var column in unknownColumns)
            {
                IServerChunk[] chunks = null;
                try
                {
                    chunks = api.WorldManager.BlockingLoadChunkColumn(column.Key.X, column.Key.Z);
                    if (chunks == null) continue;

                    foreach (BlockPos pos in column)
                    {
                        int y = pos.Y / chunkSize;
                        if (pos.Y < 0 || y >= chunks.Length) continue;
                        if (chunks[y]?.BlockEntities?.TryGetValue(pos, out var entity) == true &&
                            entity is BlockEntityRelocatedTranslocator translocator)
                            RecordMapTravelMode(pos, translocator.TravelsHome);
                    }
                }
                catch (Exception ex)
                {
                    api.Logger.Warning("Could not read saved translocator modes in column {0}, {1}: {2}",
                        column.Key.X, column.Key.Z, ex.Message);
                }
                finally
                {
                    if (chunks != null)
                    {
                        foreach (IServerChunk chunk in chunks) chunk?.Dispose();
                    }
                }
            }
        }

        private void RegisterCommands(ICoreServerAPI api)
        {
            CommandArgumentParsers parsers = new(api);
            api.ChatCommands

                .Create("translocatorRelocator")
                .WithAlias("tr")
                .RequiresPrivilege(Privilege.root)

                .BeginSubCommand("printAllData")
                .WithAlias("pad")
                .WithDescription("Print all translocator to the chat and to the log file. Used for debugging.")
                .HandleWith(OnRequestPrintAllData)
                .EndSubCommand()

                .BeginSubCommand("wipeAllData")
                .WithDescription("Wipes all translocator linking data. Should only be used for debugging or in case the mod's data is broken for any reasons, e.g, destroying relocated translocators after uninstalling the mod and then reinstalling the mod. Ask mod author (Windows98) for help!")
                .HandleWith(OnCleanAllDataRequest)
                .EndSubCommand();
        }

        private TextCommandResult OnRequestPrintAllData(TextCommandCallingArgs args)
        {
            StringBuilder stringBuilder = new();
            if (rtData.Count > 0)
            {
                stringBuilder.AppendLine("Here is all the data:");
                for (int i = 0; i < rtData.Count; i++)
                {
                    stringBuilder.AppendLine(string.Format("Entry {0} = (Pos = ({1}), Key = {2})", i.ToString(), rtData.ElementAt(i).Key, rtData.ElementAt(i).Value));
                }
                stringBuilder.AppendLine("That's it.");
            }
            else
            {
                stringBuilder.AppendLine("No data found.");
            }
            string builtString = stringBuilder.ToString();
            Print(builtString);
            return TextCommandResult.Success(builtString);
        }

        private TextCommandResult OnCleanAllDataRequest(TextCommandCallingArgs args)
        {
            rtData.Clear();
            mapTravelModes.Clear();
            travelSettings.Clear();
            UpdateLinks();
            return TextCommandResult.Success("Wiped all translocator data, hope this was intentional!");
        }

        // Bulk rename changes the authoritative registry. Unloaded block entities will
        // reconcile their own saved linkKey on the next server tick after loading.
        public int CountForNetwork(string linkKey)
        {
            if (rtData == null || string.IsNullOrEmpty(linkKey)) return 0;
            return rtData.Values.Count(value => value == linkKey);
        }

        public bool NetworkExists(string linkKey)
        {
            return rtData != null && rtData.Values.Any(value =>
                string.Equals(value, linkKey, System.StringComparison.OrdinalIgnoreCase));
        }

        public int RenameNetwork(string oldKey, string newKey)
        {
            if (string.IsNullOrWhiteSpace(oldKey) || string.IsNullOrWhiteSpace(newKey))
                throw new System.ArgumentException("Both network names must be non-empty.");
            if (newKey.Length > 16) throw new System.ArgumentException("Network names must be 16 characters or fewer.");
            if (NetworkExists(newKey)) throw new System.InvalidOperationException("Destination network already exists.");
            BlockPos[] positions = rtData.Where(pair => pair.Value == oldKey)
                .Select(pair => pair.Key).ToArray();
            if (positions.Length == 0) throw new System.InvalidOperationException("Source network no longer exists.");
            foreach (BlockPos position in positions) rtData[position] = newKey;
            if (travelSettings.Remove(oldKey, out var settings)) travelSettings[newKey] = settings;
            UpdateLinks();
            return positions.Length;
        }

        public void AddOrSetKey(BlockPos key, string linkKey = "")
        {
            rtData.TryGetValue(key, out string previousNetwork);
            if (HasKey(key))
            {
                rtData[key] = linkKey;
            }
            else
            {
                rtData.Add(key, linkKey);
            }
            UpdateLinks();
            RemoveOrphanedTravelSettings(previousNetwork);
        }

        public void RemoveKey(BlockPos key)
        {
            mapTravelModes.Remove(key);
            if (rtData.Remove(key, out string network))
            {
                UpdateLinks();
                RemoveOrphanedTravelSettings(network);
            }
        }

        private void RemoveOrphanedTravelSettings(string network)
        {
            if (!string.IsNullOrEmpty(network) && !links.ContainsKey(network)) travelSettings.Remove(network);
        }

        public void UpdateLinks()
        {
            links.Clear();

            foreach (BlockPos blockPos in rtData.Keys)
            {
                string linkKey = rtData.Get(blockPos, "");
                if (linkKey.Length > 0)
                {
                    if (links.TryGetValue(linkKey, out List<BlockPos> list))
                    {
                        list.Add(blockPos);
                    }
                    else
                    {
                        list = new List<BlockPos>()
                        {
                            blockPos
                        };
                        links.Add(linkKey, list);
                    }
                }
            }
        }

        public BlockPos[] GetLinksForKey(BlockPos key, string linkKey)
        {
            List<BlockPos> matchLinks = links.Get(linkKey);
            if (matchLinks != null && matchLinks.Contains(key))
            {
                return matchLinks.ToArray().Remove(key);
            }
            return null;
        }

        private bool HasKey(BlockPos key)
        {
            return rtData.ContainsKey(key);
        }

        private static void Print(string text)
        {
            Core.Print(string.Format("Relocated Translocator Manager: {0}", text));
        }

        private void PrintAllData()
        {
            for (int i = 0; i < rtData.Count; i++)
            {
                Print(string.Format("Entry {0}: Pos = {1}, Key = {2}", i.ToString(), rtData.ElementAt(i).Key, rtData.ElementAt(i).Value));
            }
        }
    }
}
