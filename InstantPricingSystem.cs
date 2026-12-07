using System;
using System.Collections.Generic;
using Colossal.Entities;
using Colossal.Serialization.Entities;
using Game;
using Game.Areas;
using Game.Buildings;
using Game.Common;
using Game.Net;
using Game.Objects;
using Game.Policies;
using Game.Prefabs;
using Game.Routes;
using Game.Tools;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Scripting;

namespace InstantPricing
{
    [Flags]
    public enum PricingCategoryMask
    {
        None = 0,
        ParkingLots = 1 << 0,
        DistrictParking = 1 << 1,
        ParkAdmission = 1 << 2,
        TransitTickets = 1 << 3,
        All = ParkingLots | DistrictParking | ParkAdmission | TransitTickets
    }

    public struct PolicyRangeInfo
    {
        public int Min;
        public int Max;
        public int Step;
        public int Default;
        public bool Available;

        public static PolicyRangeInfo Fallback(int min = 0, int max = 50, int step = 1, int def = 10)
        {
            return new PolicyRangeInfo
            {
                Min = min,
                Max = max,
                Step = step,
                Default = def,
                Available = false
            };
        }
    }

    public struct PriceSummary
    {
        public int Count;
        public int Min;
        public int Max;
        public int Dominant;
    }

    public sealed class PricingStatsSnapshot
    {
        public int CarParkingCount => CarParking.Count;
        public int BikeParkingCount => BikeParking.Count;
        public int OtherParkingCount => OtherParking.Count;
        public int DistrictCount => DistrictParking.Count;
        public int ParkCount => ParkAdmission.Count;
        public int BusCount => Bus.Count;
        public int TramCount => Tram.Count;
        public int SubwayCount => Subway.Count;
        public int TrainCount => Train.Count;
        public int FerryCount => Ferry.Count;
        public int ShipCount => Ship.Count;
        public int AirplaneCount => Airplane.Count;
        public int TotalTransitCount => BusCount + TramCount + SubwayCount + TrainCount + FerryCount + ShipCount + AirplaneCount;

        public PriceSummary CarParking;
        public PriceSummary BikeParking;
        public PriceSummary OtherParking;
        public PriceSummary DistrictParking;
        public PriceSummary ParkAdmission;
        public PriceSummary Bus;
        public PriceSummary Tram;
        public PriceSummary Subway;
        public PriceSummary Train;
        public PriceSummary Ferry;
        public PriceSummary Ship;
        public PriceSummary Airplane;

        public PolicyRangeInfo LotParkingRange = PolicyRangeInfo.Fallback();
        public PolicyRangeInfo DistrictParkingRange = PolicyRangeInfo.Fallback();
        public PolicyRangeInfo ParkAdmissionRange = PolicyRangeInfo.Fallback();
        public PolicyRangeInfo TransitTicketRange = PolicyRangeInfo.Fallback();

        public string StatusText = string.Empty;
    }

    /// <summary>
    /// Applies global pricing policies to parking lots/garages, districts, leisure parks,
    /// and public transit routes via CS2's native <see cref="Modify"/> pipeline.
    /// </summary>
    public partial class InstantPricingSystem : GameSystemBase
    {
        private enum ParkingBuildingKind
        {
            None,
            CarFacility,
            BicycleFacility,
            OtherCarParking,
            OtherBicycleParking
        }

        private static PricingCategoryMask s_PendingAutoMask;
        private static PricingCategoryMask s_PendingManualMask;

        private PrefabSystem m_PrefabSystem;
        private EndFrameBarrier m_EndFrameBarrier;
        private EntityArchetype m_PolicyEventArchetype;

        // Live target queries
        private EntityQuery m_ParkingFacilityQuery;
        private EntityQuery m_AllPolicyBuildingsQuery;
        private EntityQuery m_DistrictQuery;
        private EntityQuery m_ParkDistrictQuery;
        private EntityQuery m_TransitLineQuery;

        // Created queries (for Auto-Apply on newly placed/drawn entities)
        private EntityQuery m_CreatedBuildingQuery;
        private EntityQuery m_CreatedDistrictQuery;
        private EntityQuery m_CreatedParkQuery;
        private EntityQuery m_CreatedTransitQuery;

        // Deleted queries (for stats refresh)
        private EntityQuery m_DeletedAnyTargetQuery;

        // Policy config queries
        private EntityQuery m_BuildingPolicyPrefabQuery;
        private EntityQuery m_DistrictPolicyPrefabQuery;
        private EntityQuery m_TransportConfigQuery;
        private EntityQuery m_LeisureConfigQuery;

        // Resolved policy entities
        private Entity m_LotParkingPolicy;
        private Entity m_DistrictParkingPolicy;
        private Entity m_RouteTicketPolicy;
        private Entity m_ParkEntryFeePolicy;
        private Entity m_ParkFreeEntryPolicy;

        private static bool s_PendingSyncFromCity;

        private bool m_PoliciesResolved;
        private bool m_StatsDirty = true;
        private int m_DelayedStatsRefreshTicks;
        private int m_StatsRefreshTicks;
        private int m_DefaultParkEntryFee = 10;

        public PricingStatsSnapshot Snapshot { get; } = new PricingStatsSnapshot();

        public static void RequestApply(PricingCategoryMask mask, bool manual)
        {
            if (mask == PricingCategoryMask.None)
                return;

            if (manual)
                s_PendingManualMask |= mask;
            else
                s_PendingAutoMask |= mask;
        }

        public static void RequestSyncFromCity()
        {
            s_PendingSyncFromCity = true;
        }

        public void RequestStatsRefresh()
        {
            m_StatsDirty = true;
        }

        [Preserve]
        protected override void OnCreate()
        {
            base.OnCreate();

            m_PrefabSystem = World.GetOrCreateSystemManaged<PrefabSystem>();
            m_EndFrameBarrier = World.GetOrCreateSystemManaged<EndFrameBarrier>();
            m_PolicyEventArchetype = EntityManager.CreateArchetype(
                ComponentType.ReadWrite<Event>(),
                ComponentType.ReadWrite<Modify>());

            m_ParkingFacilityQuery = GetEntityQuery(new EntityQueryDesc
            {
                All = new[]
                {
                    ComponentType.ReadOnly<Building>(),
                    ComponentType.ReadOnly<Game.Buildings.ParkingFacility>(),
                    ComponentType.ReadOnly<Policy>()
                },
                None = new[]
                {
                    ComponentType.ReadOnly<Deleted>(),
                    ComponentType.ReadOnly<Temp>(),
                    ComponentType.ReadOnly<Game.Prefabs.OutsideConnection>()
                }
            });

            m_AllPolicyBuildingsQuery = GetEntityQuery(new EntityQueryDesc
            {
                All = new[]
                {
                    ComponentType.ReadOnly<Building>(),
                    ComponentType.ReadOnly<Policy>()
                },
                None = new[]
                {
                    ComponentType.ReadOnly<Deleted>(),
                    ComponentType.ReadOnly<Temp>(),
                    ComponentType.ReadOnly<Game.Prefabs.OutsideConnection>()
                }
            });

            m_DistrictQuery = GetEntityQuery(new EntityQueryDesc
            {
                All = new[]
                {
                    ComponentType.ReadOnly<District>(),
                    ComponentType.ReadOnly<Policy>()
                },
                None = new[]
                {
                    ComponentType.ReadOnly<OverlayDistrict>(),
                    ComponentType.ReadOnly<Deleted>(),
                    ComponentType.ReadOnly<Temp>()
                }
            });

            m_ParkDistrictQuery = GetEntityQuery(new EntityQueryDesc
            {
                All = new[]
                {
                    ComponentType.ReadOnly<OverlayDistrict>(),
                    ComponentType.ReadOnly<LeisureDistrict>(),
                    ComponentType.ReadOnly<Policy>()
                },
                None = new[]
                {
                    ComponentType.ReadOnly<Deleted>(),
                    ComponentType.ReadOnly<Temp>()
                }
            });

            m_TransitLineQuery = GetEntityQuery(new EntityQueryDesc
            {
                All = new[]
                {
                    ComponentType.ReadOnly<TransportLine>(),
                    ComponentType.ReadOnly<RouteNumber>(),
                    ComponentType.ReadOnly<Policy>()
                },
                None = new[]
                {
                    ComponentType.ReadOnly<Deleted>(),
                    ComponentType.ReadOnly<Temp>(),
                    ComponentType.ReadOnly<Game.Prefabs.OutsideConnection>()
                }
            });

            m_CreatedBuildingQuery = GetEntityQuery(new EntityQueryDesc
            {
                All = new[]
                {
                    ComponentType.ReadOnly<Created>(),
                    ComponentType.ReadOnly<Building>(),
                    ComponentType.ReadOnly<Policy>()
                },
                None = new[]
                {
                    ComponentType.ReadOnly<Deleted>(),
                    ComponentType.ReadOnly<Temp>(),
                    ComponentType.ReadOnly<Game.Prefabs.OutsideConnection>()
                }
            });

            m_CreatedDistrictQuery = GetEntityQuery(new EntityQueryDesc
            {
                All = new[]
                {
                    ComponentType.ReadOnly<Created>(),
                    ComponentType.ReadOnly<District>(),
                    ComponentType.ReadOnly<Policy>()
                },
                None = new[]
                {
                    ComponentType.ReadOnly<OverlayDistrict>(),
                    ComponentType.ReadOnly<Deleted>(),
                    ComponentType.ReadOnly<Temp>()
                }
            });

            m_CreatedParkQuery = GetEntityQuery(new EntityQueryDesc
            {
                All = new[]
                {
                    ComponentType.ReadOnly<Created>(),
                    ComponentType.ReadOnly<OverlayDistrict>(),
                    ComponentType.ReadOnly<LeisureDistrict>(),
                    ComponentType.ReadOnly<Policy>()
                },
                None = new[]
                {
                    ComponentType.ReadOnly<Deleted>(),
                    ComponentType.ReadOnly<Temp>()
                }
            });

            m_CreatedTransitQuery = GetEntityQuery(new EntityQueryDesc
            {
                All = new[]
                {
                    ComponentType.ReadOnly<Created>(),
                    ComponentType.ReadOnly<TransportLine>(),
                    ComponentType.ReadOnly<RouteNumber>(),
                    ComponentType.ReadOnly<Policy>()
                },
                None = new[]
                {
                    ComponentType.ReadOnly<Deleted>(),
                    ComponentType.ReadOnly<Temp>(),
                    ComponentType.ReadOnly<Game.Prefabs.OutsideConnection>()
                }
            });

            m_DeletedAnyTargetQuery = GetEntityQuery(new EntityQueryDesc
            {
                All = new[] { ComponentType.ReadOnly<Deleted>() },
                Any = new[]
                {
                    ComponentType.ReadOnly<Game.Buildings.ParkingFacility>(),
                    ComponentType.ReadOnly<District>(),
                    ComponentType.ReadOnly<LeisureDistrict>(),
                    ComponentType.ReadOnly<TransportLine>()
                },
                None = new[] { ComponentType.ReadOnly<Temp>() }
            });

            m_BuildingPolicyPrefabQuery = GetEntityQuery(
                ComponentType.ReadOnly<PolicyData>(),
                ComponentType.ReadOnly<BuildingOptionData>(),
                ComponentType.ReadOnly<PolicySliderData>());

            m_DistrictPolicyPrefabQuery = GetEntityQuery(
                ComponentType.ReadOnly<PolicyData>(),
                ComponentType.ReadOnly<DistrictModifierData>(),
                ComponentType.ReadOnly<PolicySliderData>());

            m_TransportConfigQuery = GetEntityQuery(ComponentType.ReadOnly<UITransportConfigurationData>());
            m_LeisureConfigQuery = GetEntityQuery(ComponentType.ReadOnly<LeisureDistrictConfigData>());

            Snapshot.StatusText = ModLocalization.Status("Ready", "Ready to apply prices.");
        }

        protected override void OnGameLoaded(Context serializationContext)
        {
            base.OnGameLoaded(serializationContext);

            m_PoliciesResolved = false;
            m_LotParkingPolicy = Entity.Null;
            m_DistrictParkingPolicy = Entity.Null;
            m_RouteTicketPolicy = Entity.Null;
            m_ParkEntryFeePolicy = Entity.Null;
            m_ParkFreeEntryPolicy = Entity.Null;

            s_PendingAutoMask = PricingCategoryMask.None;
            s_PendingManualMask = PricingCategoryMask.None;

            ResolvePolicies();
            m_StatsDirty = true;
            m_DelayedStatsRefreshTicks = 0;
            s_PendingSyncFromCity = true;

            Snapshot.StatusText = ModLocalization.Status("Ready", "Ready to apply prices.");
            InstantPricingUISystem.MarkReportDirty();
        }

        [Preserve]
        protected override void OnUpdate()
        {
            var setting = Mod.setting;
            if (setting == null)
                return;

            if (!m_PoliciesResolved)
            {
                ResolvePolicies();
            }

            bool hasCreatedBuildings = !m_CreatedBuildingQuery.IsEmptyIgnoreFilter;
            bool hasCreatedDistricts = !m_CreatedDistrictQuery.IsEmptyIgnoreFilter;
            bool hasCreatedParks = !m_CreatedParkQuery.IsEmptyIgnoreFilter;
            bool hasCreatedTransit = !m_CreatedTransitQuery.IsEmptyIgnoreFilter;

            if (hasCreatedBuildings || hasCreatedDistricts || hasCreatedParks || hasCreatedTransit || !m_DeletedAnyTargetQuery.IsEmptyIgnoreFilter)
            {
                m_StatsDirty = true;
            }

            PricingCategoryMask manualMask = s_PendingManualMask;
            PricingCategoryMask autoMask = s_PendingAutoMask;
            s_PendingManualMask = PricingCategoryMask.None;
            s_PendingAutoMask = PricingCategoryMask.None;

            EntityCommandBuffer ecb = default;
            bool hasEcb = false;
            EntityCommandBuffer GetEcb()
            {
                if (!hasEcb)
                {
                    ecb = m_EndFrameBarrier.CreateCommandBuffer();
                    hasEcb = true;
                }
                return ecb;
            }

            int totalUpdated = 0;
            int parkingUpdated = 0;
            int districtUpdated = 0;
            int parkUpdated = 0;
            int transitUpdated = 0;
            bool anyExplicitAction = manualMask != PricingCategoryMask.None || autoMask != PricingCategoryMask.None;

            // 1. Full category passes when manually triggered or when sliders changed with Auto-Apply
            PricingCategoryMask fullPassMask = manualMask | autoMask;
            if ((fullPassMask & PricingCategoryMask.ParkingLots) != 0)
            {
                parkingUpdated += ApplyParkingLotsQuery(
                    setting.IncludeOtherBuildingsWithParking ? m_AllPolicyBuildingsQuery : m_ParkingFacilityQuery,
                    setting,
                    GetEcb);
            }
            if ((fullPassMask & PricingCategoryMask.DistrictParking) != 0)
            {
                districtUpdated += ApplyDistrictParkingQuery(m_DistrictQuery, setting, GetEcb);
            }
            if ((fullPassMask & PricingCategoryMask.ParkAdmission) != 0)
            {
                parkUpdated += ApplyParkAdmissionQuery(m_ParkDistrictQuery, setting, GetEcb);
            }
            if ((fullPassMask & PricingCategoryMask.TransitTickets) != 0)
            {
                transitUpdated += ApplyTransitTicketsQuery(m_TransitLineQuery, setting, GetEcb);
            }

            // 2. Newly created entities when Auto-Apply on New is active
            if (setting.AutoApplyOnNew)
            {
                if (hasCreatedBuildings && (fullPassMask & PricingCategoryMask.ParkingLots) == 0)
                    parkingUpdated += ApplyParkingLotsQuery(m_CreatedBuildingQuery, setting, GetEcb);

                if (hasCreatedDistricts && (fullPassMask & PricingCategoryMask.DistrictParking) == 0)
                    districtUpdated += ApplyDistrictParkingQuery(m_CreatedDistrictQuery, setting, GetEcb);

                if (hasCreatedParks && (fullPassMask & PricingCategoryMask.ParkAdmission) == 0)
                    parkUpdated += ApplyParkAdmissionQuery(m_CreatedParkQuery, setting, GetEcb);

                if (hasCreatedTransit && (fullPassMask & PricingCategoryMask.TransitTickets) == 0)
                    transitUpdated += ApplyTransitTicketsQuery(m_CreatedTransitQuery, setting, GetEcb);
            }

            totalUpdated = parkingUpdated + districtUpdated + parkUpdated + transitUpdated;

            if (anyExplicitAction)
            {
                if (totalUpdated > 0)
                {
                    Snapshot.StatusText = ModLocalization.Status(
                        "AppliedSummary",
                        "Updated {0} item(s): {1} parking, {2} districts, {3} parks, {4} lines.",
                        totalUpdated, parkingUpdated, districtUpdated, parkUpdated, transitUpdated);
                    m_DelayedStatsRefreshTicks = 2;
                }
                else
                {
                    Snapshot.StatusText = ModLocalization.Status(
                        "AlreadySynced",
                        "All matching prices are already at the selected values.");
                }
                InstantPricingUISystem.MarkReportDirty();
            }
            else if (totalUpdated > 0)
            {
                Snapshot.StatusText = ModLocalization.Status(
                    "AutoSynced",
                    "Auto-applied prices to {0} item(s).",
                    totalUpdated);
                m_DelayedStatsRefreshTicks = 2;
                InstantPricingUISystem.MarkReportDirty();
            }

            if (m_DelayedStatsRefreshTicks > 0 && --m_DelayedStatsRefreshTicks == 0)
            {
                m_StatsDirty = true;
            }

            bool syncFromCity = s_PendingSyncFromCity;
            s_PendingSyncFromCity = false;

            if (syncFromCity || m_StatsDirty || ++m_StatsRefreshTicks >= 120)
            {
                m_StatsRefreshTicks = 0;
                m_StatsDirty = false;
                RefreshStatsSnapshot(setting);
                if (syncFromCity)
                {
                    setting.SyncFromCitySnapshot(Snapshot);
                    Snapshot.StatusText = ModLocalization.Status("SyncedFromCity", "Synced sliders with current city prices.");
                }
                InstantPricingUISystem.MarkReportDirty();
            }
        }

        private void ResolvePolicies()
        {
            // 1. Lot Parking Fee
            m_LotParkingPolicy = Entity.Null;
            if (!m_BuildingPolicyPrefabQuery.IsEmptyIgnoreFilter)
            {
                using var entities = m_BuildingPolicyPrefabQuery.ToEntityArray(Allocator.Temp);
                for (int i = 0; i < entities.Length; i++)
                {
                    Entity candidate = entities[i];
                    if (EntityManager.TryGetComponent(candidate, out BuildingOptionData opt) &&
                        BuildingUtils.HasOption(opt, BuildingOption.PaidParking))
                    {
                        m_LotParkingPolicy = candidate;
                        break;
                    }
                }
            }
            if (m_LotParkingPolicy == Entity.Null &&
                m_PrefabSystem.TryGetPrefab(new PrefabID("PolicySliderPrefab", "Lot Parking Fee"), out var lotPrefab))
            {
                m_PrefabSystem.TryGetEntity(lotPrefab, out m_LotParkingPolicy);
            }
            Snapshot.LotParkingRange = ReadSliderRange(m_LotParkingPolicy, def: 10);

            // 2. District Roadside Parking Fee
            m_DistrictParkingPolicy = Entity.Null;
            if (!m_DistrictPolicyPrefabQuery.IsEmptyIgnoreFilter)
            {
                using var entities = m_DistrictPolicyPrefabQuery.ToEntityArray(Allocator.Temp);
                for (int i = 0; i < entities.Length; i++)
                {
                    Entity candidate = entities[i];
                    if (EntityManager.HasComponent<OverlayDistrictPolicyData>(candidate))
                        continue;

                    if (EntityManager.TryGetBuffer(candidate, true, out DynamicBuffer<DistrictModifierData> mods))
                    {
                        for (int j = 0; j < mods.Length; j++)
                        {
                            if (mods[j].m_Type == DistrictModifierType.ParkingFee)
                            {
                                m_DistrictParkingPolicy = candidate;
                                break;
                            }
                        }
                    }
                    if (m_DistrictParkingPolicy != Entity.Null)
                        break;
                }
            }
            if (m_DistrictParkingPolicy == Entity.Null &&
                m_PrefabSystem.TryGetPrefab(new PrefabID("PolicySliderPrefab", "Roadside Parking Fee"), out var distPrefab))
            {
                m_PrefabSystem.TryGetEntity(distPrefab, out m_DistrictParkingPolicy);
            }
            Snapshot.DistrictParkingRange = ReadSliderRange(m_DistrictParkingPolicy, def: 10);

            // 3. Route Ticket Price
            m_RouteTicketPolicy = Entity.Null;
            if (!m_TransportConfigQuery.IsEmptyIgnoreFilter)
            {
                try
                {
                    var cfg = m_PrefabSystem.GetSingletonPrefab<UITransportConfigurationPrefab>(m_TransportConfigQuery);
                    if (cfg != null && cfg.m_TicketPricePolicy != null)
                    {
                        m_PrefabSystem.TryGetEntity(cfg.m_TicketPricePolicy, out m_RouteTicketPolicy);
                    }
                }
                catch (Exception ex)
                {
                    Mod.log.Warn($"UITransportConfigurationPrefab lookup fallback: {ex.Message}");
                }
            }
            if (m_RouteTicketPolicy == Entity.Null &&
                m_PrefabSystem.TryGetPrefab(new PrefabID("PolicySliderPrefab", "Route Ticket Price"), out var routePrefab))
            {
                m_PrefabSystem.TryGetEntity(routePrefab, out m_RouteTicketPolicy);
            }
            Snapshot.TransitTicketRange = ReadSliderRange(m_RouteTicketPolicy, def: 10);

            // 4. Park & Leisure District Entry Fee
            m_ParkEntryFeePolicy = Entity.Null;
            m_ParkFreeEntryPolicy = Entity.Null;
            int parkDefault = 10;
            if (!m_LeisureConfigQuery.IsEmptyIgnoreFilter && m_LeisureConfigQuery.TryGetSingleton(out LeisureDistrictConfigData leisureCfg))
            {
                m_ParkEntryFeePolicy = leisureCfg.m_EntryFeePolicy;
                m_ParkFreeEntryPolicy = leisureCfg.m_FreeEntryPolicy;
                parkDefault = math.max(0, leisureCfg.m_DefaultEntryFee);
            }
            m_DefaultParkEntryFee = parkDefault;
            Snapshot.ParkAdmissionRange = ReadSliderRange(m_ParkEntryFeePolicy, minOverride: 0, def: parkDefault);

            Mod.log.Info(
                $"Policies resolved: lot={m_LotParkingPolicy} [{Snapshot.LotParkingRange.Min}..{Snapshot.LotParkingRange.Max}], " +
                $"district={m_DistrictParkingPolicy} [{Snapshot.DistrictParkingRange.Min}..{Snapshot.DistrictParkingRange.Max}], " +
                $"transit={m_RouteTicketPolicy} [{Snapshot.TransitTicketRange.Min}..{Snapshot.TransitTicketRange.Max}], " +
                $"parkEntry={m_ParkEntryFeePolicy} (free={m_ParkFreeEntryPolicy}, default={m_DefaultParkEntryFee}) [{Snapshot.ParkAdmissionRange.Min}..{Snapshot.ParkAdmissionRange.Max}]");

            m_PoliciesResolved =
                m_LotParkingPolicy != Entity.Null &&
                m_DistrictParkingPolicy != Entity.Null &&
                m_RouteTicketPolicy != Entity.Null &&
                m_ParkEntryFeePolicy != Entity.Null;
        }

        private PolicyRangeInfo ReadSliderRange(Entity policyEntity, int? minOverride = 0, int def = 10)
        {
            if (policyEntity == Entity.Null || !EntityManager.Exists(policyEntity))
                return PolicyRangeInfo.Fallback(def: def);

            if (EntityManager.TryGetComponent(policyEntity, out PolicySliderData slider))
            {
                int min = minOverride ?? Mathf.RoundToInt(slider.m_Range.min);
                int max = math.max(1, Mathf.RoundToInt(slider.m_Range.max));
                int step = 1;
                int clampedDef = math.clamp(Mathf.RoundToInt(slider.m_Default), min, max);
                return new PolicyRangeInfo
                {
                    Min = min,
                    Max = max,
                    Step = step,
                    Default = clampedDef,
                    Available = true
                };
            }

            var fb = PolicyRangeInfo.Fallback(def: def);
            fb.Available = true;
            return fb;
        }

        private int ApplyParkingLotsQuery(EntityQuery query, Setting setting, Func<EntityCommandBuffer> getEcb)
        {
            if (m_LotParkingPolicy == Entity.Null || query.IsEmptyIgnoreFilter)
                return 0;

            int updated = 0;
            using var entities = query.ToEntityArray(Allocator.Temp);
            for (int i = 0; i < entities.Length; i++)
            {
                Entity entity = entities[i];
                ParkingBuildingKind kind = ClassifyParkingBuilding(entity);
                if (kind == ParkingBuildingKind.None)
                    continue;

                if (!setting.IncludeOtherBuildingsWithParking &&
                    (kind == ParkingBuildingKind.OtherCarParking || kind == ParkingBuildingKind.OtherBicycleParking))
                {
                    continue;
                }

                int targetPrice = (kind == ParkingBuildingKind.BicycleFacility || kind == ParkingBuildingKind.OtherBicycleParking)
                    ? setting.BicycleParkingLotPrice
                    : setting.CarParkingLotPrice;

                if (TryEnqueueSliderPolicy(entity, m_LotParkingPolicy, targetPrice, Snapshot.LotParkingRange, getEcb))
                {
                    updated++;
                }
            }
            return updated;
        }

        private int ApplyDistrictParkingQuery(EntityQuery query, Setting setting, Func<EntityCommandBuffer> getEcb)
        {
            if (m_DistrictParkingPolicy == Entity.Null || query.IsEmptyIgnoreFilter)
                return 0;

            int updated = 0;
            using var entities = query.ToEntityArray(Allocator.Temp);
            for (int i = 0; i < entities.Length; i++)
            {
                if (TryEnqueueSliderPolicy(
                    entities[i],
                    m_DistrictParkingPolicy,
                    setting.DistrictRoadsideParkingPrice,
                    Snapshot.DistrictParkingRange,
                    getEcb))
                {
                    updated++;
                }
            }
            return updated;
        }

        private int ApplyParkAdmissionQuery(EntityQuery query, Setting setting, Func<EntityCommandBuffer> getEcb)
        {
            if ((m_ParkEntryFeePolicy == Entity.Null && m_ParkFreeEntryPolicy == Entity.Null) || query.IsEmptyIgnoreFilter)
                return 0;

            int updated = 0;
            int targetPrice = math.clamp(setting.ParkAdmissionPrice, Snapshot.ParkAdmissionRange.Min, Snapshot.ParkAdmissionRange.Max);

            using var entities = query.ToEntityArray(Allocator.Temp);
            for (int i = 0; i < entities.Length; i++)
            {
                Entity park = entities[i];
                if (!EntityManager.TryGetBuffer(park, true, out DynamicBuffer<Policy> policies))
                    continue;

                bool freeEntryActive = IsPolicyActive(policies, m_ParkFreeEntryPolicy);
                bool entryPolicyFound = TryGetPolicyState(policies, m_ParkEntryFeePolicy, out bool entryPolicyActive, out int currentEntryPrice);

                if (targetPrice <= 0)
                {
                    bool changed = false;
                    if (m_ParkFreeEntryPolicy != Entity.Null && !freeEntryActive && CanActivateParkPolicy(park, m_ParkFreeEntryPolicy))
                    {
                        EnqueueModify(getEcb(), park, m_ParkFreeEntryPolicy, true, 0f);
                        changed = true;
                    }
                    else if (m_ParkEntryFeePolicy != Entity.Null && entryPolicyActive)
                    {
                        // Deactivate or zero out entry fee when Free Entry isn't unlocked/used
                        bool sliderAllowsZero = EntityManager.TryGetComponent(m_ParkEntryFeePolicy, out PolicySliderData sliderData) && sliderData.m_Range.min <= 0.001f;
                        if (sliderAllowsZero)
                        {
                            if (currentEntryPrice != 0)
                            {
                                EnqueueModify(getEcb(), park, m_ParkEntryFeePolicy, true, 0f);
                                changed = true;
                            }
                        }
                        else if (!entryPolicyFound || entryPolicyActive)
                        {
                            EnqueueModify(getEcb(), park, m_ParkEntryFeePolicy, false, 0f);
                            changed = true;
                        }
                    }

                    if (changed)
                        updated++;
                }
                else
                {
                    int sliderMin = EntityManager.TryGetComponent(m_ParkEntryFeePolicy, out PolicySliderData sliderData)
                        ? Mathf.RoundToInt(sliderData.m_Range.min)
                        : 0;
                    int sliderMax = EntityManager.TryGetComponent(m_ParkEntryFeePolicy, out PolicySliderData sliderMaxData)
                        ? math.max(1, Mathf.RoundToInt(sliderMaxData.m_Range.max))
                        : Snapshot.ParkAdmissionRange.Max;
                    int clampedAdjustment = math.clamp(targetPrice, sliderMin, sliderMax);

                    bool changed = false;
                    if (m_ParkEntryFeePolicy != Entity.Null && (!entryPolicyActive || currentEntryPrice != clampedAdjustment))
                    {
                        EnqueueModify(getEcb(), park, m_ParkEntryFeePolicy, true, clampedAdjustment);
                        changed = true;
                    }
                    else if (m_ParkFreeEntryPolicy != Entity.Null && freeEntryActive)
                    {
                        EnqueueModify(getEcb(), park, m_ParkFreeEntryPolicy, false, 0f);
                        changed = true;
                    }

                    if (changed)
                        updated++;
                }
            }
            return updated;
        }

        private bool CanActivateParkPolicy(Entity park, Entity policy)
        {
            if (policy == Entity.Null)
                return false;

            if (!EntityManager.TryGetComponent(policy, out MinimumParkVisitorsData minVisitors))
                return true;

            return EntityManager.TryGetComponent(park, out LeisureDistrict leisure) &&
                   leisure.m_EnterEvents >= minVisitors.m_MinVisitors;
        }

        private int ApplyTransitTicketsQuery(EntityQuery query, Setting setting, Func<EntityCommandBuffer> getEcb)
        {
            if (m_RouteTicketPolicy == Entity.Null || query.IsEmptyIgnoreFilter)
                return 0;

            int updated = 0;
            using var entities = query.ToEntityArray(Allocator.Temp);
            for (int i = 0; i < entities.Length; i++)
            {
                Entity line = entities[i];
                if (!TryGetPassengerTransportType(line, out TransportType transportType))
                    continue;

                if (!TryGetConfiguredTransitPrice(setting, transportType, out int targetPrice))
                    continue;

                if (TryEnqueueSliderPolicy(line, m_RouteTicketPolicy, targetPrice, Snapshot.TransitTicketRange, getEcb))
                {
                    updated++;
                }
            }
            return updated;
        }

        private static bool TryGetConfiguredTransitPrice(Setting setting, TransportType type, out int price)
        {
            switch (type)
            {
                case TransportType.Bus:
                    price = setting.BusTicketPrice;
                    return true;
                case TransportType.Tram:
                    price = setting.TramTicketPrice;
                    return true;
                case TransportType.Subway:
                    price = setting.SubwayTicketPrice;
                    return true;
                case TransportType.Train:
                    price = setting.TrainTicketPrice;
                    return true;
                case TransportType.Ferry:
                    price = setting.FerryTicketPrice;
                    return true;
                case TransportType.Ship:
                    price = setting.ShipTicketPrice;
                    return true;
                case TransportType.Airplane:
                    price = setting.AirplaneTicketPrice;
                    return true;
                default:
                    price = 0;
                    return false;
            }
        }

        private bool TryEnqueueSliderPolicy(
            Entity target,
            Entity policyEntity,
            int targetPrice,
            PolicyRangeInfo range,
            Func<EntityCommandBuffer> getEcb)
        {
            if (policyEntity == Entity.Null || !EntityManager.TryGetBuffer(target, true, out DynamicBuffer<Policy> policies))
                return false;

            int clamped = math.clamp(targetPrice, range.Min, range.Max);
            bool wantActive = clamped > 0;
            float wantAdjustment = wantActive ? clamped : 0f;

            TryGetPolicyState(policies, policyEntity, out bool curActive, out int curPrice);

            if (wantActive == curActive && (!wantActive || curPrice == clamped))
                return false;

            EnqueueModify(getEcb(), target, policyEntity, wantActive, wantAdjustment);
            return true;
        }

        private void EnqueueModify(EntityCommandBuffer ecb, Entity target, Entity policy, bool active, float adjustment)
        {
            Entity evt = ecb.CreateEntity(m_PolicyEventArchetype);
            ecb.SetComponent(evt, new Modify(target, policy, active, adjustment));
        }

        private static bool IsPolicyActive(DynamicBuffer<Policy> policies, Entity policyEntity)
        {
            if (policyEntity == Entity.Null)
                return false;

            for (int i = 0; i < policies.Length; i++)
            {
                if (policies[i].m_Policy == policyEntity)
                    return (policies[i].m_Flags & PolicyFlags.Active) != 0;
            }
            return false;
        }

        private static bool TryGetPolicyState(DynamicBuffer<Policy> policies, Entity policyEntity, out bool isActive, out int adjustment)
        {
            isActive = false;
            adjustment = 0;
            if (policyEntity == Entity.Null)
                return false;

            for (int i = 0; i < policies.Length; i++)
            {
                if (policies[i].m_Policy == policyEntity)
                {
                    isActive = (policies[i].m_Flags & PolicyFlags.Active) != 0;
                    adjustment = Mathf.RoundToInt(policies[i].m_Adjustment);
                    return true;
                }
            }
            return false;
        }

        private bool TryGetPassengerTransportType(Entity line, out TransportType type)
        {
            type = TransportType.None;
            if (!EntityManager.TryGetComponent(line, out PrefabRef prefabRef) ||
                !EntityManager.TryGetComponent(prefabRef.m_Prefab, out TransportLineData lineData) ||
                lineData.m_CargoTransport)
            {
                return false;
            }

            type = lineData.m_TransportType;
            return true;
        }

        private ParkingBuildingKind ClassifyParkingBuilding(Entity building)
        {
            if (!EntityManager.TryGetComponent(building, out PrefabRef prefabRef) ||
                !EntityManager.TryGetComponent(prefabRef.m_Prefab, out BuildingData buildingData) ||
                (buildingData.m_Flags & (Game.Prefabs.BuildingFlags.RestrictedPedestrian | Game.Prefabs.BuildingFlags.RestrictedCar)) != 0)
            {
                return ParkingBuildingKind.None;
            }

            if (EntityManager.HasComponent<Game.Buildings.ParkingFacility>(building))
            {
                if (EntityManager.TryGetComponent(prefabRef.m_Prefab, out ParkingFacilityData facilityData))
                {
                    bool hasBike = (facilityData.m_RoadTypes & RoadTypes.Bicycle) != 0;
                    bool hasCar = (facilityData.m_RoadTypes & RoadTypes.Car) != 0;
                    if (hasBike && !hasCar)
                        return ParkingBuildingKind.BicycleFacility;
                    if (hasCar)
                        return ParkingBuildingKind.CarFacility;
                }

                if (m_PrefabSystem.TryGetPrefab<PrefabBase>(prefabRef.m_Prefab, out var prefab) &&
                    prefab != null &&
                    (prefab.name.IndexOf("Bicycle", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     prefab.name.IndexOf("Bike", StringComparison.OrdinalIgnoreCase) >= 0))
                {
                    return ParkingBuildingKind.BicycleFacility;
                }

                return ParkingBuildingKind.CarFacility;
            }

            RoadTypes laneRoadTypes = DetectBuildingParkingRoadTypes(building);
            if (laneRoadTypes == RoadTypes.None)
                return ParkingBuildingKind.None;

            if ((laneRoadTypes & RoadTypes.Bicycle) != 0 && (laneRoadTypes & RoadTypes.Car) == 0)
                return ParkingBuildingKind.OtherBicycleParking;

            return ParkingBuildingKind.OtherCarParking;
        }

        private RoadTypes DetectBuildingParkingRoadTypes(Entity building)
        {
            RoadTypes result = RoadTypes.None;

            if (EntityManager.TryGetBuffer(building, true, out DynamicBuffer<Game.Net.SubLane> subLanes))
                result |= DetectParkingRoadTypes(subLanes);

            if (EntityManager.TryGetBuffer(building, true, out DynamicBuffer<Game.Net.SubNet> subNets))
            {
                for (int i = 0; i < subNets.Length; i++)
                {
                    if (EntityManager.TryGetBuffer(subNets[i].m_SubNet, true, out DynamicBuffer<Game.Net.SubLane> netLanes))
                        result |= DetectParkingRoadTypes(netLanes);
                }
            }

            if (EntityManager.TryGetBuffer(building, true, out DynamicBuffer<Game.Objects.SubObject> subObjects))
                result |= DetectSubObjectParkingRoadTypes(subObjects, depth: 0);

            return result;
        }

        private RoadTypes DetectSubObjectParkingRoadTypes(DynamicBuffer<Game.Objects.SubObject> subObjects, int depth)
        {
            if (depth > 3)
                return RoadTypes.None;

            RoadTypes result = RoadTypes.None;
            for (int i = 0; i < subObjects.Length; i++)
            {
                Entity sub = subObjects[i].m_SubObject;
                if (EntityManager.TryGetBuffer(sub, true, out DynamicBuffer<Game.Net.SubLane> subLanes))
                    result |= DetectParkingRoadTypes(subLanes);

                if (EntityManager.TryGetBuffer(sub, true, out DynamicBuffer<Game.Objects.SubObject> nested))
                    result |= DetectSubObjectParkingRoadTypes(nested, depth + 1);
            }
            return result;
        }

        private RoadTypes DetectParkingRoadTypes(DynamicBuffer<Game.Net.SubLane> subLanes)
        {
            RoadTypes result = RoadTypes.None;
            for (int i = 0; i < subLanes.Length; i++)
            {
                Entity lane = subLanes[i].m_SubLane;
                if (EntityManager.TryGetComponent(lane, out Game.Net.ParkingLane parkingLane))
                {
                    if ((parkingLane.m_Flags & ParkingLaneFlags.VirtualLane) != 0)
                        continue;

                    if (EntityManager.TryGetComponent(lane, out PrefabRef lanePrefab) &&
                        EntityManager.TryGetComponent(lanePrefab.m_Prefab, out ParkingLaneData laneData) &&
                        laneData.m_RoadTypes != RoadTypes.None)
                    {
                        result |= laneData.m_RoadTypes;
                    }
                    else
                    {
                        result |= RoadTypes.Car;
                    }
                }
                else if (EntityManager.TryGetComponent(lane, out Game.Net.ConnectionLane connLane) &&
                         (connLane.m_Flags & ConnectionLaneFlags.Parking) != 0)
                {
                    result |= RoadTypes.Car;
                }
            }
            return result;
        }

        private sealed class PriceAccumulator
        {
            private int m_Count;
            private int m_Min = int.MaxValue;
            private int m_Max = int.MinValue;
            private readonly Dictionary<int, int> m_Frequency = new Dictionary<int, int>();

            public void Add(int price)
            {
                int safe = math.max(0, price);
                m_Count++;
                if (safe < m_Min) m_Min = safe;
                if (safe > m_Max) m_Max = safe;
                m_Frequency[safe] = m_Frequency.TryGetValue(safe, out int existing) ? existing + 1 : 1;
            }

            public PriceSummary ToSummary()
            {
                if (m_Count == 0)
                    return default;

                int dominant = m_Min;
                int bestFreq = -1;
                foreach (var kv in m_Frequency)
                {
                    if (kv.Value > bestFreq || (kv.Value == bestFreq && kv.Key < dominant))
                    {
                        bestFreq = kv.Value;
                        dominant = kv.Key;
                    }
                }

                return new PriceSummary
                {
                    Count = m_Count,
                    Min = m_Min,
                    Max = m_Max,
                    Dominant = dominant
                };
            }
        }

        private int ReadEffectiveSliderPrice(Entity entity, Entity policyEntity)
        {
            if (policyEntity != Entity.Null &&
                EntityManager.TryGetBuffer(entity, true, out DynamicBuffer<Policy> policies) &&
                TryGetPolicyState(policies, policyEntity, out bool active, out int adjustment))
            {
                return active ? math.max(0, adjustment) : 0;
            }
            return 0;
        }

        private int ReadEffectiveParkPrice(Entity park)
        {
            if (!EntityManager.TryGetBuffer(park, true, out DynamicBuffer<Policy> policies))
                return m_DefaultParkEntryFee;

            if (IsPolicyActive(policies, m_ParkFreeEntryPolicy))
                return 0;

            if (TryGetPolicyState(policies, m_ParkEntryFeePolicy, out bool active, out int adjustment))
                return active ? math.max(0, adjustment) : m_DefaultParkEntryFee;

            return m_DefaultParkEntryFee;
        }

        private int ReadEffectiveTransitPrice(Entity line)
        {
            if (m_RouteTicketPolicy != Entity.Null &&
                EntityManager.TryGetBuffer(line, true, out DynamicBuffer<Policy> policies) &&
                TryGetPolicyState(policies, m_RouteTicketPolicy, out bool active, out int adjustment))
            {
                return active ? math.max(0, adjustment) : 0;
            }

            if (EntityManager.TryGetComponent(line, out TransportLine transportLine))
                return transportLine.m_TicketPrice;

            return 0;
        }

        private void RefreshStatsSnapshot(Setting setting)
        {
            var carLots = new PriceAccumulator();
            var bikeLots = new PriceAccumulator();
            var otherParking = new PriceAccumulator();

            EntityQuery parkingCountQuery = setting.IncludeOtherBuildingsWithParking
                ? m_AllPolicyBuildingsQuery
                : m_ParkingFacilityQuery;

            if (!parkingCountQuery.IsEmptyIgnoreFilter)
            {
                using var buildings = parkingCountQuery.ToEntityArray(Allocator.Temp);
                for (int i = 0; i < buildings.Length; i++)
                {
                    Entity building = buildings[i];
                    ParkingBuildingKind kind = ClassifyParkingBuilding(building);
                    if (kind == ParkingBuildingKind.None)
                        continue;

                    int price = ReadEffectiveSliderPrice(building, m_LotParkingPolicy);
                    switch (kind)
                    {
                        case ParkingBuildingKind.CarFacility:
                            carLots.Add(price);
                            break;
                        case ParkingBuildingKind.BicycleFacility:
                            bikeLots.Add(price);
                            break;
                        case ParkingBuildingKind.OtherCarParking:
                        case ParkingBuildingKind.OtherBicycleParking:
                            otherParking.Add(price);
                            break;
                    }
                }
            }

            Snapshot.CarParking = carLots.ToSummary();
            Snapshot.BikeParking = bikeLots.ToSummary();
            Snapshot.OtherParking = otherParking.ToSummary();

            var districts = new PriceAccumulator();
            if (!m_DistrictQuery.IsEmptyIgnoreFilter)
            {
                using var districtEntities = m_DistrictQuery.ToEntityArray(Allocator.Temp);
                for (int i = 0; i < districtEntities.Length; i++)
                    districts.Add(ReadEffectiveSliderPrice(districtEntities[i], m_DistrictParkingPolicy));
            }
            Snapshot.DistrictParking = districts.ToSummary();

            var parks = new PriceAccumulator();
            if (!m_ParkDistrictQuery.IsEmptyIgnoreFilter)
            {
                using var parkEntities = m_ParkDistrictQuery.ToEntityArray(Allocator.Temp);
                for (int i = 0; i < parkEntities.Length; i++)
                    parks.Add(ReadEffectiveParkPrice(parkEntities[i]));
            }
            Snapshot.ParkAdmission = parks.ToSummary();

            var bus = new PriceAccumulator();
            var tram = new PriceAccumulator();
            var subway = new PriceAccumulator();
            var train = new PriceAccumulator();
            var ferry = new PriceAccumulator();
            var ship = new PriceAccumulator();
            var airplane = new PriceAccumulator();

            if (!m_TransitLineQuery.IsEmptyIgnoreFilter)
            {
                using var lines = m_TransitLineQuery.ToEntityArray(Allocator.Temp);
                for (int i = 0; i < lines.Length; i++)
                {
                    Entity line = lines[i];
                    if (!TryGetPassengerTransportType(line, out TransportType type))
                        continue;

                    int price = ReadEffectiveTransitPrice(line);
                    switch (type)
                    {
                        case TransportType.Bus: bus.Add(price); break;
                        case TransportType.Tram: tram.Add(price); break;
                        case TransportType.Subway: subway.Add(price); break;
                        case TransportType.Train: train.Add(price); break;
                        case TransportType.Ferry: ferry.Add(price); break;
                        case TransportType.Ship: ship.Add(price); break;
                        case TransportType.Airplane: airplane.Add(price); break;
                    }
                }
            }

            Snapshot.Bus = bus.ToSummary();
            Snapshot.Tram = tram.ToSummary();
            Snapshot.Subway = subway.ToSummary();
            Snapshot.Train = train.ToSummary();
            Snapshot.Ferry = ferry.ToSummary();
            Snapshot.Ship = ship.ToSummary();
            Snapshot.Airplane = airplane.ToSummary();
        }
    }
}
