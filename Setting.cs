using System;
using Colossal.IO.AssetDatabase;
using Game.Modding;
using Game.Settings;
using Game.UI;
using Unity.Mathematics;

namespace InstantPricing
{
    /// <summary>
    /// Persistent mod settings exposed in Options -> Mod Settings and mirrored in the floating UI panel.
    /// </summary>
    [FileLocation(nameof(InstantPricing))]
    [SettingsUITabOrder(kAutomationTab, kPricesTab)]
    [SettingsUIGroupOrder(kModeGroup, kActionsGroup, kInfoGroup, kTransitGroup, kParkingGroup, kDistrictGroup, kParkGroup)]
    [SettingsUIShowGroupName(kModeGroup, kActionsGroup, kInfoGroup, kTransitGroup, kParkingGroup, kDistrictGroup, kParkGroup)]
    public class Setting : ModSetting
    {
        public const string kAutomationTab = "Automation";
        public const string kPricesTab = "Prices";

        public const string kModeGroup = "SyncMode";
        public const string kActionsGroup = "Actions";
        public const string kInfoGroup = "Info";

        public const string kParkingGroup = "ParkingLots";
        public const string kDistrictGroup = "DistrictParking";
        public const string kParkGroup = "ParkAdmission";
        public const string kTransitGroup = "TransitTickets";

        private bool _autoApplyOnNew = true;

        private bool _includeOtherBuildingsWithParking = false;
        private int _carParkingLotPrice = 10;
        private int _bicycleParkingLotPrice = 0;

        private int _districtRoadsideParkingPrice = 10;

        private int _parkAdmissionPrice = 10;

        private int _busTicketPrice = 10;
        private int _tramTicketPrice = 10;
        private int _subwayTicketPrice = 10;
        private int _trainTicketPrice = 10;
        private int _ferryTicketPrice = 10;
        private int _shipTicketPrice = 10;
        private int _airplaneTicketPrice = 10;

        public Setting(IMod mod) : base(mod)
        {
            SetDefaults();
        }

        // ── Sync Mode ────────────────────────────────────────────────────────────

        [SettingsUISection(kAutomationTab, kModeGroup)]
        public bool AutoApplyOnNew
        {
            get => _autoApplyOnNew;
            set
            {
                if (_autoApplyOnNew != value)
                {
                    _autoApplyOnNew = value;
                    NotifyUiChanged();
                }
            }
        }

        // ── Actions & Info ───────────────────────────────────────────────────────

        [SettingsUIButton]
        [SettingsUISection(kAutomationTab, kActionsGroup)]
        public bool ApplyAllNowButton
        {
            set
            {
                InstantPricingSystem.RequestApply(PricingCategoryMask.All, manual: true);
            }
        }

        [SettingsUISection(kAutomationTab, kInfoGroup)]
        [SettingsUIMultilineText]
        public string HowToUse => ModLocalization.Translate(
            "InstantPricing.Settings.HowToUseText",
            "Open Instant Pricing from the Universal Mod Menu icon to adjust parking lots, district roadside parking, park entry fees, and transit tickets in one place.");

        [SettingsUISection(kAutomationTab, kInfoGroup)]
        public string ModVersion => "1.0.0";

        // ── Parking Lots & Garages ───────────────────────────────────────────────

        [SettingsUISection(kPricesTab, kParkingGroup)]
        public bool IncludeOtherBuildingsWithParking
        {
            get => _includeOtherBuildingsWithParking;
            set
            {
                if (_includeOtherBuildingsWithParking != value)
                {
                    _includeOtherBuildingsWithParking = value;
                    QueueCategorySync(PricingCategoryMask.ParkingLots);
                    NotifyUiChanged();
                }
            }
        }

        [SettingsUISection(kPricesTab, kParkingGroup)]
        [SettingsUISlider(min = 0, max = 50, step = 1, unit = Unit.kMoney)]
        public int CarParkingLotPrice
        {
            get => _carParkingLotPrice;
            set => UpdatePrice(ref _carParkingLotPrice, value, 0, 500, PricingCategoryMask.ParkingLots);
        }

        [SettingsUISection(kPricesTab, kParkingGroup)]
        [SettingsUISlider(min = 0, max = 50, step = 1, unit = Unit.kMoney)]
        public int BicycleParkingLotPrice
        {
            get => _bicycleParkingLotPrice;
            set => UpdatePrice(ref _bicycleParkingLotPrice, value, 0, 500, PricingCategoryMask.ParkingLots);
        }

        // ── District Roadside Parking ────────────────────────────────────────────

        [SettingsUISection(kPricesTab, kDistrictGroup)]
        [SettingsUISlider(min = 0, max = 50, step = 1, unit = Unit.kMoney)]
        public int DistrictRoadsideParkingPrice
        {
            get => _districtRoadsideParkingPrice;
            set => UpdatePrice(ref _districtRoadsideParkingPrice, value, 0, 500, PricingCategoryMask.DistrictParking);
        }

        // ── Park & Leisure Admission ─────────────────────────────────────────────

        [SettingsUISection(kPricesTab, kParkGroup)]
        [SettingsUISlider(min = 0, max = 50, step = 1, unit = Unit.kMoney)]
        public int ParkAdmissionPrice
        {
            get => _parkAdmissionPrice;
            set => UpdatePrice(ref _parkAdmissionPrice, value, 0, 500, PricingCategoryMask.ParkAdmission);
        }

        // ── Public Transit Tickets ───────────────────────────────────────────────

        [SettingsUISection(kPricesTab, kTransitGroup)]
        [SettingsUISlider(min = 0, max = 50, step = 1, unit = Unit.kMoney)]
        public int BusTicketPrice
        {
            get => _busTicketPrice;
            set => UpdatePrice(ref _busTicketPrice, value, 0, 500, PricingCategoryMask.TransitTickets);
        }

        [SettingsUISection(kPricesTab, kTransitGroup)]
        [SettingsUISlider(min = 0, max = 50, step = 1, unit = Unit.kMoney)]
        public int TramTicketPrice
        {
            get => _tramTicketPrice;
            set => UpdatePrice(ref _tramTicketPrice, value, 0, 500, PricingCategoryMask.TransitTickets);
        }

        [SettingsUISection(kPricesTab, kTransitGroup)]
        [SettingsUISlider(min = 0, max = 50, step = 1, unit = Unit.kMoney)]
        public int SubwayTicketPrice
        {
            get => _subwayTicketPrice;
            set => UpdatePrice(ref _subwayTicketPrice, value, 0, 500, PricingCategoryMask.TransitTickets);
        }

        [SettingsUISection(kPricesTab, kTransitGroup)]
        [SettingsUISlider(min = 0, max = 50, step = 1, unit = Unit.kMoney)]
        public int TrainTicketPrice
        {
            get => _trainTicketPrice;
            set => UpdatePrice(ref _trainTicketPrice, value, 0, 500, PricingCategoryMask.TransitTickets);
        }

        [SettingsUISection(kPricesTab, kTransitGroup)]
        [SettingsUISlider(min = 0, max = 50, step = 1, unit = Unit.kMoney)]
        public int FerryTicketPrice
        {
            get => _ferryTicketPrice;
            set => UpdatePrice(ref _ferryTicketPrice, value, 0, 500, PricingCategoryMask.TransitTickets);
        }

        [SettingsUISection(kPricesTab, kTransitGroup)]
        [SettingsUISlider(min = 0, max = 50, step = 1, unit = Unit.kMoney)]
        public int ShipTicketPrice
        {
            get => _shipTicketPrice;
            set => UpdatePrice(ref _shipTicketPrice, value, 0, 500, PricingCategoryMask.TransitTickets);
        }

        [SettingsUISection(kPricesTab, kTransitGroup)]
        [SettingsUISlider(min = 0, max = 50, step = 1, unit = Unit.kMoney)]
        public int AirplaneTicketPrice
        {
            get => _airplaneTicketPrice;
            set => UpdatePrice(ref _airplaneTicketPrice, value, 0, 500, PricingCategoryMask.TransitTickets);
        }

        // ── Floating Panel Position Persistence ──────────────────────────────────

        [SettingsUIHidden]
        public float PanelPosX { get; set; } = -1f;

        [SettingsUIHidden]
        public float PanelPosY { get; set; } = -1f;

        public override void SetDefaults()
        {
            _autoApplyOnNew = true;

            _includeOtherBuildingsWithParking = false;
            _carParkingLotPrice = 10;
            _bicycleParkingLotPrice = 0;

            _districtRoadsideParkingPrice = 10;

            _parkAdmissionPrice = 10;

            _busTicketPrice = 10;
            _tramTicketPrice = 10;
            _subwayTicketPrice = 10;
            _trainTicketPrice = 10;
            _ferryTicketPrice = 10;
            _shipTicketPrice = 10;
            _airplaneTicketPrice = 10;
        }

        public void SyncFromCitySnapshot(PricingStatsSnapshot snapshot)
        {
            if (snapshot == null)
                return;

            if (snapshot.CarParking.Count > 0)
                _carParkingLotPrice = ClampSnapshotPrice(snapshot.CarParking.Dominant, snapshot.LotParkingRange);
            if (snapshot.BikeParking.Count > 0)
                _bicycleParkingLotPrice = ClampSnapshotPrice(snapshot.BikeParking.Dominant, snapshot.LotParkingRange);
            if (snapshot.DistrictParking.Count > 0)
                _districtRoadsideParkingPrice = ClampSnapshotPrice(snapshot.DistrictParking.Dominant, snapshot.DistrictParkingRange);
            if (snapshot.ParkAdmission.Count > 0)
                _parkAdmissionPrice = ClampSnapshotPrice(snapshot.ParkAdmission.Dominant, snapshot.ParkAdmissionRange);

            if (snapshot.Bus.Count > 0)
                _busTicketPrice = ClampSnapshotPrice(snapshot.Bus.Dominant, snapshot.TransitTicketRange);
            if (snapshot.Tram.Count > 0)
                _tramTicketPrice = ClampSnapshotPrice(snapshot.Tram.Dominant, snapshot.TransitTicketRange);
            if (snapshot.Subway.Count > 0)
                _subwayTicketPrice = ClampSnapshotPrice(snapshot.Subway.Dominant, snapshot.TransitTicketRange);
            if (snapshot.Train.Count > 0)
                _trainTicketPrice = ClampSnapshotPrice(snapshot.Train.Dominant, snapshot.TransitTicketRange);
            if (snapshot.Ferry.Count > 0)
                _ferryTicketPrice = ClampSnapshotPrice(snapshot.Ferry.Dominant, snapshot.TransitTicketRange);
            if (snapshot.Ship.Count > 0)
                _shipTicketPrice = ClampSnapshotPrice(snapshot.Ship.Dominant, snapshot.TransitTicketRange);
            if (snapshot.Airplane.Count > 0)
                _airplaneTicketPrice = ClampSnapshotPrice(snapshot.Airplane.Dominant, snapshot.TransitTicketRange);

            NotifyUiChanged();
        }

        private static int ClampSnapshotPrice(int value, PolicyRangeInfo range)
        {
            int max = math.max(range.Min, range.Max);
            return math.clamp(value, range.Min, max);
        }

        private void UpdatePrice(ref int field, int value, int min, int max, PricingCategoryMask category)
        {
            int clamped = math.clamp(value, min, math.max(min, max));
            if (field == clamped)
                return;

            field = clamped;
            QueueCategorySync(category);
            NotifyUiChanged();
        }

        private static void QueueCategorySync(PricingCategoryMask category)
        {
            InstantPricingSystem.RequestApply(category, manual: false);
        }

        private static void NotifyUiChanged()
        {
            InstantPricingUISystem.MarkSettingsDirty();
        }
    }
}
