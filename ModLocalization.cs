using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Colossal;
using Game.SceneFlow;
using Newtonsoft.Json;

namespace InstantPricing
{
    /// <summary>
    /// Loads embedded JSON locale files from <c>locales/&lt;localeId&gt;.json</c> and registers them
    /// with Cities: Skylines II's localization manager.
    /// </summary>
    public static class ModLocalization
    {
        private const string ResourcePrefix = "InstantPricing.locales.";
        private const string ResourceSuffix = ".json";
        private const string StatusPrefix = "InstantPricing.Status.";

        public static void RegisterAll(Setting setting)
        {
            var manager = GameManager.instance?.localizationManager;
            if (manager == null)
                return;

            var assembly = Assembly.GetExecutingAssembly();
            foreach (string resourceName in assembly.GetManifestResourceNames())
            {
                if (!resourceName.StartsWith(ResourcePrefix, StringComparison.Ordinal) ||
                    !resourceName.EndsWith(ResourceSuffix, StringComparison.Ordinal))
                    continue;

                string localeId = resourceName.Substring(
                    ResourcePrefix.Length,
                    resourceName.Length - ResourcePrefix.Length - ResourceSuffix.Length);

                Dictionary<string, string> entries = LoadJsonResource(assembly, resourceName);
                if (entries == null || entries.Count == 0)
                    continue;

                manager.AddSource(localeId, new JsonLocaleSource(setting, entries));
                Mod.log.Info($"Registered locale '{localeId}' ({entries.Count} strings).");
            }
        }

        public static string Status(string key, string fallback, params object[] args)
        {
            return Translate(StatusPrefix + key, fallback, args);
        }

        public static string Translate(string key, string fallback, params object[] args)
        {
            string template = fallback;
            try
            {
                var activeDict = GameManager.instance?.localizationManager?.activeDictionary;
                if (activeDict != null && activeDict.TryGetValue(key, out string localized) && !string.IsNullOrEmpty(localized))
                {
                    template = localized;
                }
            }
            catch
            {
                // Keep English fallback if activeDictionary isn't initialized yet.
            }

            if (args == null || args.Length == 0)
                return template;

            try
            {
                return string.Format(template, args);
            }
            catch (FormatException)
            {
                return string.Format(fallback, args);
            }
        }

        private static Dictionary<string, string> LoadJsonResource(Assembly assembly, string resourceName)
        {
            try
            {
                using (Stream stream = assembly.GetManifestResourceStream(resourceName))
                {
                    if (stream == null)
                        return null;

                    using (var reader = new StreamReader(stream))
                    {
                        return JsonConvert.DeserializeObject<Dictionary<string, string>>(reader.ReadToEnd());
                    }
                }
            }
            catch (Exception ex)
            {
                Mod.log.Error($"Failed to load locale resource '{resourceName}': {ex.Message}");
                return null;
            }
        }

        private sealed class JsonLocaleSource : IDictionarySource
        {
            private readonly Setting m_Setting;
            private readonly Dictionary<string, string> m_Entries;

            public JsonLocaleSource(Setting setting, Dictionary<string, string> entries)
            {
                m_Setting = setting;
                m_Entries = entries;
            }

            public IEnumerable<KeyValuePair<string, string>> ReadEntries(
                IList<IDictionaryEntryError> errors,
                Dictionary<string, int> indexCounts)
            {
                foreach (var entry in m_Entries)
                {
                    string mappedKey = ResolveKey(entry.Key);
                    if (mappedKey != null)
                        yield return new KeyValuePair<string, string>(mappedKey, entry.Value);
                }
            }

            private string ResolveKey(string key)
            {
                switch (key)
                {
                    case "Settings.Title":
                        return m_Setting.GetSettingsLocaleID();
                    case "Settings.Tab.Automation":
                        return m_Setting.GetOptionTabLocaleID(Setting.kAutomationTab);
                    case "Settings.Tab.Prices":
                        return m_Setting.GetOptionTabLocaleID(Setting.kPricesTab);
                    case "Settings.Group.SyncMode":
                        return m_Setting.GetOptionGroupLocaleID(Setting.kModeGroup);
                    case "Settings.Group.Actions":
                        return m_Setting.GetOptionGroupLocaleID(Setting.kActionsGroup);
                    case "Settings.Group.Info":
                        return m_Setting.GetOptionGroupLocaleID(Setting.kInfoGroup);
                    case "Settings.Group.ParkingLots":
                        return m_Setting.GetOptionGroupLocaleID(Setting.kParkingGroup);
                    case "Settings.Group.DistrictParking":
                        return m_Setting.GetOptionGroupLocaleID(Setting.kDistrictGroup);
                    case "Settings.Group.ParkAdmission":
                        return m_Setting.GetOptionGroupLocaleID(Setting.kParkGroup);
                    case "Settings.Group.TransitTickets":
                        return m_Setting.GetOptionGroupLocaleID(Setting.kTransitGroup);
                    case "Settings.AutoApplyOnNew.Label":
                        return m_Setting.GetOptionLabelLocaleID(nameof(Setting.AutoApplyOnNew));
                    case "Settings.AutoApplyOnNew.Desc":
                        return m_Setting.GetOptionDescLocaleID(nameof(Setting.AutoApplyOnNew));
                    case "Settings.ApplyAllNowButton.Label":
                        return m_Setting.GetOptionLabelLocaleID(nameof(Setting.ApplyAllNowButton));
                    case "Settings.ApplyAllNowButton.Desc":
                        return m_Setting.GetOptionDescLocaleID(nameof(Setting.ApplyAllNowButton));
                    case "Settings.HowToUse.Label":
                        return m_Setting.GetOptionLabelLocaleID(nameof(Setting.HowToUse));
                    case "Settings.ModVersion.Label":
                        return m_Setting.GetOptionLabelLocaleID(nameof(Setting.ModVersion));
                    case "Settings.ModVersion.Desc":
                        return m_Setting.GetOptionDescLocaleID(nameof(Setting.ModVersion));
                    case "Settings.IncludeOtherBuildingsWithParking.Label":
                        return m_Setting.GetOptionLabelLocaleID(nameof(Setting.IncludeOtherBuildingsWithParking));
                    case "Settings.IncludeOtherBuildingsWithParking.Desc":
                        return m_Setting.GetOptionDescLocaleID(nameof(Setting.IncludeOtherBuildingsWithParking));
                    case "Settings.CarParkingLotPrice.Label":
                        return m_Setting.GetOptionLabelLocaleID(nameof(Setting.CarParkingLotPrice));
                    case "Settings.CarParkingLotPrice.Desc":
                        return m_Setting.GetOptionDescLocaleID(nameof(Setting.CarParkingLotPrice));
                    case "Settings.BicycleParkingLotPrice.Label":
                        return m_Setting.GetOptionLabelLocaleID(nameof(Setting.BicycleParkingLotPrice));
                    case "Settings.BicycleParkingLotPrice.Desc":
                        return m_Setting.GetOptionDescLocaleID(nameof(Setting.BicycleParkingLotPrice));
                    case "Settings.DistrictRoadsideParkingPrice.Label":
                        return m_Setting.GetOptionLabelLocaleID(nameof(Setting.DistrictRoadsideParkingPrice));
                    case "Settings.DistrictRoadsideParkingPrice.Desc":
                        return m_Setting.GetOptionDescLocaleID(nameof(Setting.DistrictRoadsideParkingPrice));
                    case "Settings.ParkAdmissionPrice.Label":
                        return m_Setting.GetOptionLabelLocaleID(nameof(Setting.ParkAdmissionPrice));
                    case "Settings.ParkAdmissionPrice.Desc":
                        return m_Setting.GetOptionDescLocaleID(nameof(Setting.ParkAdmissionPrice));
                    case "Settings.BusTicketPrice.Label":
                        return m_Setting.GetOptionLabelLocaleID(nameof(Setting.BusTicketPrice));
                    case "Settings.BusTicketPrice.Desc":
                        return m_Setting.GetOptionDescLocaleID(nameof(Setting.BusTicketPrice));
                    case "Settings.TramTicketPrice.Label":
                        return m_Setting.GetOptionLabelLocaleID(nameof(Setting.TramTicketPrice));
                    case "Settings.TramTicketPrice.Desc":
                        return m_Setting.GetOptionDescLocaleID(nameof(Setting.TramTicketPrice));
                    case "Settings.SubwayTicketPrice.Label":
                        return m_Setting.GetOptionLabelLocaleID(nameof(Setting.SubwayTicketPrice));
                    case "Settings.SubwayTicketPrice.Desc":
                        return m_Setting.GetOptionDescLocaleID(nameof(Setting.SubwayTicketPrice));
                    case "Settings.TrainTicketPrice.Label":
                        return m_Setting.GetOptionLabelLocaleID(nameof(Setting.TrainTicketPrice));
                    case "Settings.TrainTicketPrice.Desc":
                        return m_Setting.GetOptionDescLocaleID(nameof(Setting.TrainTicketPrice));
                    case "Settings.FerryTicketPrice.Label":
                        return m_Setting.GetOptionLabelLocaleID(nameof(Setting.FerryTicketPrice));
                    case "Settings.FerryTicketPrice.Desc":
                        return m_Setting.GetOptionDescLocaleID(nameof(Setting.FerryTicketPrice));
                    case "Settings.ShipTicketPrice.Label":
                        return m_Setting.GetOptionLabelLocaleID(nameof(Setting.ShipTicketPrice));
                    case "Settings.ShipTicketPrice.Desc":
                        return m_Setting.GetOptionDescLocaleID(nameof(Setting.ShipTicketPrice));
                    case "Settings.AirplaneTicketPrice.Label":
                        return m_Setting.GetOptionLabelLocaleID(nameof(Setting.AirplaneTicketPrice));
                    case "Settings.AirplaneTicketPrice.Desc":
                        return m_Setting.GetOptionDescLocaleID(nameof(Setting.AirplaneTicketPrice));
                    default:
                        return key.StartsWith("Settings.", StringComparison.Ordinal) ? null : key;
                }
            }

            public void Unload()
            {
            }
        }
    }
}
