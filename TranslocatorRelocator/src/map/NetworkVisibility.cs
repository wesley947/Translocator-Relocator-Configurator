using System;
using System.Collections.Generic;
using System.Linq;
using Vintagestory.API.Client;

namespace TranslocatorRelocator.src.map
{
    internal sealed class NetworkVisibility
    {
        private readonly ISettingsClass<List<string>> settings;
        private readonly string key;
        private readonly HashSet<string> hidden;

        internal NetworkVisibility(ISettingsClass<List<string>> settings, string worldId, string playerId)
        {
            this.settings = settings;
            key = $"translocatorconfiguratorHiddenNetworks:{worldId}:{playerId}";
            hidden = new HashSet<string>(settings.Get(key) ?? new List<string>(), StringComparer.Ordinal);
        }

        internal bool IsVisible(string name) => !hidden.Contains(name);

        internal void SetVisible(string name, bool visible)
        {
            if (visible ? hidden.Remove(name) : hidden.Add(name)) Save();
        }

        internal void SetAllVisible(IEnumerable<string> networks, bool visible)
        {
            if (visible) hidden.ExceptWith(networks);
            else hidden.UnionWith(networks);
            Save();
        }

        internal void ShowOnly(IEnumerable<string> networks, string selected)
        {
            hidden.UnionWith(networks);
            hidden.Remove(selected);
            Save();
        }

        private void Save() => settings.Set(key, hidden.Order(StringComparer.Ordinal).ToList(), false);
    }
}
