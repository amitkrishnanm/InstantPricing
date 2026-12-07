using Colossal.UI.Binding;
using Game.UI;
using Newtonsoft.Json;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine.Scripting;

namespace InstantPricing
{
    /// <summary>
    /// Exposes CS2 UI bindings and triggers for the Instant Pricing toolbar button and floating panel.
    /// </summary>
    public partial class InstantPricingUISystem : UISystemBase
    {
        private const string kGroup = "instantPricing";

        private static bool s_SettingsDirty = true;
        private static bool s_ReportDirty = true;

        private InstantPricingSystem m_PricingSystem;

        private ValueBinding<bool> m_PanelVisible;
        private ValueBinding<float> m_PanelPosX;
        private ValueBinding<float> m_PanelPosY;
        private ValueBinding<string> m_StateJson;
        private ValueBinding<string> m_ReportJson;

        public static void MarkSettingsDirty()
        {
            s_SettingsDirty = true;
        }

        public static void MarkReportDirty()
        {
            s_ReportDirty = true;
        }

        [Preserve]
        protected override void OnCreate()
        {
            base.OnCreate();

            m_PricingSystem = World.GetOrCreateSystemManaged<InstantPricingSystem>();

            AddBinding(m_PanelVisible = new ValueBinding<bool>(kGroup, "panelVisible", false));
            AddBinding(m_PanelPosX = new ValueBinding<float>(kGroup, "panelPosX", Mod.setting?.PanelPosX ?? -1f));
            AddBinding(m_PanelPosY = new ValueBinding<float>(kGroup, "panelPosY", Mod.setting?.PanelPosY ?? -1f));
            AddBinding(m_StateJson = new ValueBinding<string>(kGroup, "stateJson", "{}"));
            AddBinding(m_ReportJson = new ValueBinding<string>(kGroup, "reportJson", "{}"));

            AddBinding(new TriggerBinding(kGroup, "togglePanel", OnTogglePanel));
            AddBinding(new TriggerBinding(kGroup, "closePanel", OnClosePanel));
            AddBinding(new TriggerBinding<float, float>(kGroup, "setPanelPosition", OnSetPanelPosition));

            AddBinding(new TriggerBinding<bool>(kGroup, "setAutoApplyNew", v =>
            {
                if (Mod.setting == null) return;
                Mod.setting.AutoApplyOnNew = v;
                Mod.setting.ApplyAndSave();
                s_SettingsDirty = true;
            }));

            AddBinding(new TriggerBinding<bool>(kGroup, "setIncludeOtherParking", v =>
            {
                if (Mod.setting == null) return;
                Mod.setting.IncludeOtherBuildingsWithParking = v;
                Mod.setting.ApplyAndSave();
                m_PricingSystem?.RequestStatsRefresh();
                s_SettingsDirty = true;
            }));

            AddBinding(new TriggerBinding<string, int>(kGroup, "setPrice", OnSetPrice));
            AddBinding(new TriggerBinding<int>(kGroup, "setAllTransitPrices", OnSetAllTransitPrices));

            s_SettingsDirty = true;
            s_ReportDirty = true;
        }

        [Preserve]
        protected override void OnUpdate()
        {
            base.OnUpdate();

            if (s_SettingsDirty)
            {
                s_SettingsDirty = false;
                PushStateJson();
            }

            if (s_ReportDirty)
            {
                s_ReportDirty = false;
                PushReportJson();
            }
        }

        private void OnTogglePanel()
        {
            bool next = !m_PanelVisible.value;
            m_PanelVisible.Update(next);
            if (next)
            {
                m_PricingSystem?.RequestStatsRefresh();
                PushStateJson();
                PushReportJson();
            }
        }

        private void OnClosePanel()
        {
            m_PanelVisible.Update(false);
        }

        private void OnSetPanelPosition(float x, float y)
        {
            if (Mod.setting == null)
                return;

            Mod.setting.PanelPosX = x;
            Mod.setting.PanelPosY = y;
            Mod.setting.ApplyAndSave();
            m_PanelPosX.Update(x);
            m_PanelPosY.Update(y);
        }

        private void OnSetPrice(string key, int value)
        {
            var s = Mod.setting;
            if (s == null) return;

            var snap = m_PricingSystem?.Snapshot;
            switch (key)
            {
                case "carParking":
                    s.CarParkingLotPrice = ClampRange(value, snap?.LotParkingRange);
                    break;
                case "bikeParking":
                    s.BicycleParkingLotPrice = ClampRange(value, snap?.LotParkingRange);
                    break;
                case "districtParking":
                    s.DistrictRoadsideParkingPrice = ClampRange(value, snap?.DistrictParkingRange);
                    break;
                case "parkAdmission":
                    s.ParkAdmissionPrice = ClampRange(value, snap?.ParkAdmissionRange);
                    break;
                case "bus":
                    s.BusTicketPrice = ClampRange(value, snap?.TransitTicketRange);
                    break;
                case "tram":
                    s.TramTicketPrice = ClampRange(value, snap?.TransitTicketRange);
                    break;
                case "subway":
                    s.SubwayTicketPrice = ClampRange(value, snap?.TransitTicketRange);
                    break;
                case "train":
                    s.TrainTicketPrice = ClampRange(value, snap?.TransitTicketRange);
                    break;
                case "ferry":
                    s.FerryTicketPrice = ClampRange(value, snap?.TransitTicketRange);
                    break;
                case "ship":
                    s.ShipTicketPrice = ClampRange(value, snap?.TransitTicketRange);
                    break;
                case "airplane":
                    s.AirplaneTicketPrice = ClampRange(value, snap?.TransitTicketRange);
                    break;
            }

            s.ApplyAndSave();
            s_SettingsDirty = true;
        }

        private void OnSetAllTransitPrices(int value)
        {
            var s = Mod.setting;
            if (s == null) return;

            int clamped = ClampRange(value, m_PricingSystem?.Snapshot?.TransitTicketRange);
            s.BusTicketPrice = clamped;
            s.TramTicketPrice = clamped;
            s.SubwayTicketPrice = clamped;
            s.TrainTicketPrice = clamped;
            s.FerryTicketPrice = clamped;
            s.ShipTicketPrice = clamped;
            s.AirplaneTicketPrice = clamped;

            s.ApplyAndSave();
            s_SettingsDirty = true;
        }

        private static int ClampRange(int value, PolicyRangeInfo? range)
        {
            int min = range?.Min ?? 0;
            int max = range?.Max ?? 50;
            return math.clamp(value, min, math.max(min, max));
        }

        private void PushStateJson()
        {
            var s = Mod.setting;
            if (s == null)
                return;

            var payload = new
            {
                autoApplyNew = s.AutoApplyOnNew,
                includeOtherParking = s.IncludeOtherBuildingsWithParking,
                carParking = s.CarParkingLotPrice,
                bikeParking = s.BicycleParkingLotPrice,
                districtParking = s.DistrictRoadsideParkingPrice,
                parkAdmission = s.ParkAdmissionPrice,
                bus = s.BusTicketPrice,
                tram = s.TramTicketPrice,
                subway = s.SubwayTicketPrice,
                train = s.TrainTicketPrice,
                ferry = s.FerryTicketPrice,
                ship = s.ShipTicketPrice,
                airplane = s.AirplaneTicketPrice,
                modVersion = s.ModVersion
            };

            m_StateJson?.Update(JsonConvert.SerializeObject(payload));
            m_PanelPosX?.Update(s.PanelPosX);
            m_PanelPosY?.Update(s.PanelPosY);
        }

        private void PushReportJson()
        {
            var snap = m_PricingSystem?.Snapshot ?? new PricingStatsSnapshot();
            var payload = new
            {
                carParkingCount = snap.CarParkingCount,
                bikeParkingCount = snap.BikeParkingCount,
                otherParkingCount = snap.OtherParkingCount,
                districtCount = snap.DistrictCount,
                parkCount = snap.ParkCount,
                busCount = snap.BusCount,
                tramCount = snap.TramCount,
                subwayCount = snap.SubwayCount,
                trainCount = snap.TrainCount,
                ferryCount = snap.FerryCount,
                shipCount = snap.ShipCount,
                airplaneCount = snap.AirplaneCount,
                totalTransitCount = snap.TotalTransitCount,
                carParkingSummary = ToSummaryDto(snap.CarParking),
                bikeParkingSummary = ToSummaryDto(snap.BikeParking),
                otherParkingSummary = ToSummaryDto(snap.OtherParking),
                districtParkingSummary = ToSummaryDto(snap.DistrictParking),
                parkAdmissionSummary = ToSummaryDto(snap.ParkAdmission),
                busSummary = ToSummaryDto(snap.Bus),
                tramSummary = ToSummaryDto(snap.Tram),
                subwaySummary = ToSummaryDto(snap.Subway),
                trainSummary = ToSummaryDto(snap.Train),
                ferrySummary = ToSummaryDto(snap.Ferry),
                shipSummary = ToSummaryDto(snap.Ship),
                airplaneSummary = ToSummaryDto(snap.Airplane),
                lotParkingRange = new
                {
                    min = snap.LotParkingRange.Min,
                    max = snap.LotParkingRange.Max,
                    step = snap.LotParkingRange.Step,
                    available = snap.LotParkingRange.Available
                },
                districtParkingRange = new
                {
                    min = snap.DistrictParkingRange.Min,
                    max = snap.DistrictParkingRange.Max,
                    step = snap.DistrictParkingRange.Step,
                    available = snap.DistrictParkingRange.Available
                },
                parkAdmissionRange = new
                {
                    min = snap.ParkAdmissionRange.Min,
                    max = snap.ParkAdmissionRange.Max,
                    step = snap.ParkAdmissionRange.Step,
                    available = snap.ParkAdmissionRange.Available
                },
                transitTicketRange = new
                {
                    min = snap.TransitTicketRange.Min,
                    max = snap.TransitTicketRange.Max,
                    step = snap.TransitTicketRange.Step,
                    available = snap.TransitTicketRange.Available
                },
                statusText = snap.StatusText
            };

            m_ReportJson?.Update(JsonConvert.SerializeObject(payload));
        }

        private static object ToSummaryDto(PriceSummary s) => new
        {
            count = s.Count,
            min = s.Min,
            max = s.Max,
            dominant = s.Dominant
        };
    }
}
