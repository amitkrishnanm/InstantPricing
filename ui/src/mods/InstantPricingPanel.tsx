import React, { useEffect, useRef, useState } from "react";
import { bindValue, trigger, useValue } from "cs2/api";
import { Scrollable } from "cs2/ui";
import pricingIcon from "../assets/pricing.svg";
import { useTranslation } from "./useTranslation";
import styles from "./InstantPricingPanel.module.scss";

const stateJsonBinding = bindValue<string>("instantPricing", "stateJson", "{}");
const reportJsonBinding = bindValue<string>("instantPricing", "reportJson", "{}");
const panelPosXBinding = bindValue<number>("instantPricing", "panelPosX", -1);
const panelPosYBinding = bindValue<number>("instantPricing", "panelPosY", -1);

const MASK_PARKING_LOTS = 1;
const MASK_DISTRICT_PARKING = 2;
const MASK_PARK_ADMISSION = 4;
const MASK_TRANSIT_TICKETS = 8;
const MASK_ALL = 15;

interface PolicyRange {
    min: number;
    max: number;
    step: number;
    available: boolean;
}

interface PriceSummary {
    count: number;
    min: number;
    max: number;
    dominant: number;
}

interface PricingState {
    autoApplyNew?: boolean;
    includeOtherParking?: boolean;
    carParking?: number;
    bikeParking?: number;
    districtParking?: number;
    parkAdmission?: number;
    bus?: number;
    tram?: number;
    subway?: number;
    train?: number;
    ferry?: number;
    ship?: number;
    airplane?: number;
    modVersion?: string;
}

interface PricingReport {
    carParkingCount?: number;
    bikeParkingCount?: number;
    otherParkingCount?: number;
    districtCount?: number;
    parkCount?: number;
    busCount?: number;
    tramCount?: number;
    subwayCount?: number;
    trainCount?: number;
    ferryCount?: number;
    shipCount?: number;
    airplaneCount?: number;
    totalTransitCount?: number;
    carParkingSummary?: PriceSummary;
    bikeParkingSummary?: PriceSummary;
    otherParkingSummary?: PriceSummary;
    districtParkingSummary?: PriceSummary;
    parkAdmissionSummary?: PriceSummary;
    busSummary?: PriceSummary;
    tramSummary?: PriceSummary;
    subwaySummary?: PriceSummary;
    trainSummary?: PriceSummary;
    ferrySummary?: PriceSummary;
    shipSummary?: PriceSummary;
    airplaneSummary?: PriceSummary;
    lotParkingRange?: PolicyRange;
    districtParkingRange?: PolicyRange;
    parkAdmissionRange?: PolicyRange;
    transitTicketRange?: PolicyRange;
    statusText?: string;
}

interface InstantPricingPanelProps {
    onClose: () => void;
}

interface PriceSliderProps {
    label: string;
    countLabel?: string;
    mixed?: boolean;
    value: number;
    range?: PolicyRange;
    freeLabel: string;
    onChange: (next: number) => void;
}

const PriceSlider: React.FC<PriceSliderProps> = ({
    label,
    countLabel,
    mixed,
    value,
    range,
    freeLabel,
    onChange,
}) => {
    const min = 0;
    const max = Math.max(1, range?.max ?? 50);
    const step = 1;
    const clamped = Math.max(min, Math.min(max, value));
    const pct = Math.max(0, Math.min(100, ((clamped - min) / (max - min)) * 100));

    const barRef = useRef<HTMLDivElement | null>(null);
    const draggingRef = useRef(false);
    const lastSentRef = useRef<number>(clamped);
    lastSentRef.current = clamped;

    const updateFromClientX = (clientX: number) => {
        const el = barRef.current;
        if (!el) return;
        const rect = el.getBoundingClientRect();
        if (rect.width <= 0) return;
        const ratio = Math.max(0, Math.min(1, (clientX - rect.left) / rect.width));
        const raw = min + ratio * (max - min);
        const snapped = ratio <= 0.015 ? min : Math.round(raw / step) * step;
        const next = Math.max(min, Math.min(max, snapped));
        if (next !== lastSentRef.current) {
            lastSentRef.current = next;
            onChange(next);
        }
    };

    useEffect(() => {
        const onMouseMove = (ev: MouseEvent) => {
            if (!draggingRef.current) return;
            updateFromClientX(ev.clientX);
        };
        const onMouseUp = () => {
            draggingRef.current = false;
        };
        window.addEventListener("mousemove", onMouseMove);
        window.addEventListener("mouseup", onMouseUp);
        return () => {
            window.removeEventListener("mousemove", onMouseMove);
            window.removeEventListener("mouseup", onMouseUp);
        };
    });

    const handleMouseDown = (e: React.MouseEvent<HTMLDivElement>) => {
        e.preventDefault();
        draggingRef.current = true;
        updateFromClientX(e.clientX);
    };

    return (
        <div className={styles.sliderBlock}>
            <div className={styles.sliderHeader}>
                <div className={styles.sliderLabelGroup}>
                    <span className={styles.labelStrong}>{label}</span>
                    {countLabel && (
                        <span className={`${styles.modeCountTag} ${mixed ? styles.modeCountMixed : ""}`}>
                            {countLabel}
                        </span>
                    )}
                </div>
                <span className={`${styles.sliderValue} ${clamped === 0 ? styles.sliderValueFree : ""}`}>
                    {clamped === 0 ? freeLabel : `₡${clamped}`}
                </span>
            </div>
            <div className={styles.sliderTrackRow}>
                <button
                    type="button"
                    className={styles.stepBtn}
                    onClick={() => onChange(Math.max(min, clamped - step))}
                >
                    -
                </button>
                <div ref={barRef} className={styles.barContainer} onMouseDown={handleMouseDown}>
                    <div className={styles.barFill} style={{ width: `${pct}%` }} />
                    <div className={styles.barThumb} style={{ left: `${pct}%` }} />
                </div>
                <button
                    type="button"
                    className={styles.stepBtn}
                    onClick={() => onChange(Math.min(max, clamped + step))}
                >
                    +
                </button>
            </div>
        </div>
    );
};

interface SwitchToggleProps {
    checked: boolean;
    onToggle: (next: boolean) => void;
}

const SwitchToggle: React.FC<SwitchToggleProps> = ({ checked, onToggle }) => (
    <button
        type="button"
        className={`${styles.switchBtn} ${checked ? styles.switchOn : ""}`}
        onClick={() => onToggle(!checked)}
    >
        <div className={styles.switchKnob} />
    </button>
);

export const InstantPricingPanel: React.FC<InstantPricingPanelProps> = ({ onClose }) => {
    const t = useTranslation();
    const stateJson = useValue(stateJsonBinding);
    const reportJson = useValue(reportJsonBinding);
    const savedX = useValue(panelPosXBinding);
    const savedY = useValue(panelPosYBinding);

    const [pos, setPos] = useState<{ x: number; y: number }>(() => {
        const defaultX = typeof window !== "undefined" ? Math.max(20, window.innerWidth - 500) : 820;
        return {
            x: savedX >= 0 ? savedX : defaultX,
            y: savedY >= 0 ? savedY : 72,
        };
    });

    const dragOffsetRef = useRef<{ dx: number; dy: number; active: boolean }>({ dx: 0, dy: 0, active: false });
    const latestPosRef = useRef(pos);
    latestPosRef.current = pos;

    useEffect(() => {
        if (savedX >= 0 && savedY >= 0 && !dragOffsetRef.current.active) {
            setPos({ x: savedX, y: savedY });
        }
    }, [savedX, savedY]);

    useEffect(() => {
        const onMouseMove = (ev: MouseEvent) => {
            if (!dragOffsetRef.current.active) return;
            const maxX = Math.max(20, window.innerWidth - 120);
            const maxY = Math.max(20, window.innerHeight - 60);
            const nx = Math.max(8, Math.min(maxX, ev.clientX - dragOffsetRef.current.dx));
            const ny = Math.max(8, Math.min(maxY, ev.clientY - dragOffsetRef.current.dy));
            setPos({ x: nx, y: ny });
        };

        const onMouseUp = () => {
            if (!dragOffsetRef.current.active) return;
            dragOffsetRef.current.active = false;
            trigger("instantPricing", "setPanelPosition", latestPosRef.current.x, latestPosRef.current.y);
        };

        window.addEventListener("mousemove", onMouseMove);
        window.addEventListener("mouseup", onMouseUp);
        return () => {
            window.removeEventListener("mousemove", onMouseMove);
            window.removeEventListener("mouseup", onMouseUp);
        };
    }, []);

    let state: PricingState = {};
    try {
        state = JSON.parse(stateJson || "{}") as PricingState;
    } catch {
        state = {};
    }

    let report: PricingReport = {};
    try {
        report = JSON.parse(reportJson || "{}") as PricingReport;
    } catch {
        report = {};
    }

    const autoApplyNew = state.autoApplyNew ?? true;
    const includeOtherParking = state.includeOtherParking ?? false;

    const freeText = t("Free", "Free (₡0)");

    const transitPresets = [0, 5, 10, 15, 20, 30];

    const startDrag = (e: React.MouseEvent<HTMLDivElement>) => {
        if ((e.target as HTMLElement).closest("button")) return;
        e.preventDefault();
        dragOffsetRef.current = {
            dx: e.clientX - pos.x,
            dy: e.clientY - pos.y,
            active: true,
        };
    };

    const totalParkingCount = (report.carParkingCount ?? 0) + (report.bikeParkingCount ?? 0) + (report.otherParkingCount ?? 0);

    const formatSummary = (summary?: PriceSummary): { text: string; mixed: boolean } => {
        if (!summary || summary.count <= 0)
            return { text: "0", mixed: false };

        if (summary.min === summary.max) {
            const valStr = summary.min === 0 ? t("ShortFree", "Free") : `₡${summary.min}`;
            return { text: `${summary.count} · ${valStr}`, mixed: false };
        }

        return { text: `${summary.count} · ₡${summary.min}–₡${summary.max}`, mixed: true };
    };

    const carSummary = formatSummary(report.carParkingSummary);
    const bikeSummary = formatSummary(report.bikeParkingSummary);
    const districtSummary = formatSummary(report.districtParkingSummary);
    const parkSummary = formatSummary(report.parkAdmissionSummary);
    const busSummary = formatSummary(report.busSummary);
    const tramSummary = formatSummary(report.tramSummary);
    const subwaySummary = formatSummary(report.subwaySummary);
    const trainSummary = formatSummary(report.trainSummary);
    const ferrySummary = formatSummary(report.ferrySummary);
    const shipSummary = formatSummary(report.shipSummary);
    const airplaneSummary = formatSummary(report.airplaneSummary);

    return (
        <div
            className={styles.panel}
            style={{ left: `${pos.x}px`, top: `${pos.y}px` }}
        >
            <div className={styles.header} onMouseDown={startDrag}>
                <div className={styles.headerLeft}>
                    <img src={pricingIcon} className={styles.headerIcon} alt="" />
                    <span className={styles.headerTitle}>{t("Title", "Instant Pricing")}</span>
                    <span className={styles.versionTag}>v{state.modVersion ?? "1.0.0"}</span>
                </div>
                <button type="button" className={styles.closeBtn} onClick={onClose}>
                    ×
                </button>
            </div>

            <div className={styles.bodyWrapper}>
                <Scrollable vertical trackVisibility="always" className={styles.scrollArea}>
                    <div className={styles.scrollInner}>
                        {/* Auto-Apply on New */}
                        <div className={styles.modeCard}>
                            <div className={styles.toggleRow}>
                                <div className={styles.toggleTextWrap}>
                                    <span className={styles.labelStrong}>
                                        {t("Mode.AutoApplyNew", "Auto-Apply on New")}
                                    </span>
                                    <span className={styles.labelSub}>
                                        {t("Mode.AutoApplyNewDesc", "Moving any slider updates prices right away. When enabled, newly built lots, districts, parks, and lines also receive these prices.")}
                                    </span>
                                </div>
                                <SwitchToggle
                                    checked={autoApplyNew}
                                    onToggle={(next) => trigger("instantPricing", "setAutoApplyNew", next)}
                                />
                            </div>
                        </div>

                        {/* Public Transit Ticket Prices */}
                        <div className={styles.sectionCard}>
                            <div className={styles.sectionHeader}>
                                <div className={styles.sectionTitleRow}>
                                    <span className={styles.sectionTitle}>
                                        {t("Section.TransitTickets", "Public Transit Tickets")}
                                    </span>
                                    <span className={styles.countPill}>{report.totalTransitCount ?? 0}</span>
                                </div>
                            </div>

                            <div className={styles.presetRow}>
                                <span className={styles.labelSub}>{t("Transit.SetAll", "Set All Modes:")}</span>
                                <div className={styles.presetButtons}>
                                    {transitPresets.map((p) => (
                                        <button
                                            key={p}
                                            type="button"
                                            className={styles.presetBtn}
                                            onClick={() => trigger("instantPricing", "setAllTransitPrices", p)}
                                        >
                                            {p === 0 ? t("Preset.Free", "Free") : `₡${p}`}
                                        </button>
                                    ))}
                                </div>
                            </div>

                            <PriceSlider
                                label={t("Price.Bus", "Bus")}
                                countLabel={busSummary.text}
                                mixed={busSummary.mixed}
                                value={state.bus ?? 10}
                                range={report.transitTicketRange}
                                freeLabel={freeText}
                                onChange={(val) => trigger("instantPricing", "setPrice", "bus", val)}
                            />
                            <PriceSlider
                                label={t("Price.Tram", "Tram")}
                                countLabel={tramSummary.text}
                                mixed={tramSummary.mixed}
                                value={state.tram ?? 10}
                                range={report.transitTicketRange}
                                freeLabel={freeText}
                                onChange={(val) => trigger("instantPricing", "setPrice", "tram", val)}
                            />
                            <PriceSlider
                                label={t("Price.Subway", "Subway")}
                                countLabel={subwaySummary.text}
                                mixed={subwaySummary.mixed}
                                value={state.subway ?? 10}
                                range={report.transitTicketRange}
                                freeLabel={freeText}
                                onChange={(val) => trigger("instantPricing", "setPrice", "subway", val)}
                            />
                            <PriceSlider
                                label={t("Price.Train", "Train")}
                                countLabel={trainSummary.text}
                                mixed={trainSummary.mixed}
                                value={state.train ?? 10}
                                range={report.transitTicketRange}
                                freeLabel={freeText}
                                onChange={(val) => trigger("instantPricing", "setPrice", "train", val)}
                            />
                            <PriceSlider
                                label={t("Price.Ferry", "Ferry")}
                                countLabel={ferrySummary.text}
                                mixed={ferrySummary.mixed}
                                value={state.ferry ?? 10}
                                range={report.transitTicketRange}
                                freeLabel={freeText}
                                onChange={(val) => trigger("instantPricing", "setPrice", "ferry", val)}
                            />
                            <PriceSlider
                                label={t("Price.Ship", "Ship")}
                                countLabel={shipSummary.text}
                                mixed={shipSummary.mixed}
                                value={state.ship ?? 10}
                                range={report.transitTicketRange}
                                freeLabel={freeText}
                                onChange={(val) => trigger("instantPricing", "setPrice", "ship", val)}
                            />
                            <PriceSlider
                                label={t("Price.Airplane", "Airplane")}
                                countLabel={airplaneSummary.text}
                                mixed={airplaneSummary.mixed}
                                value={state.airplane ?? 10}
                                range={report.transitTicketRange}
                                freeLabel={freeText}
                                onChange={(val) => trigger("instantPricing", "setPrice", "airplane", val)}
                            />
                        </div>

                        {/* Parking Lots & District Roadside Parking */}
                        <div className={styles.sectionCard}>
                                    <div className={styles.sectionHeader}>
                                        <div className={styles.sectionTitleRow}>
                                            <span className={styles.sectionTitle}>
                                                {t("Section.ParkingLots", "Parking Lots & Garages")}
                                            </span>
                                            <span className={styles.countPill}>{totalParkingCount}</span>
                                        </div>
                                    </div>

                                    <PriceSlider
                                        label={t("Price.CarParking", "Car Parking Lots & Garages")}
                                        countLabel={carSummary.text}
                                        mixed={carSummary.mixed}
                                        value={state.carParking ?? 10}
                                        range={report.lotParkingRange}
                                        freeLabel={freeText}
                                        onChange={(val) => trigger("instantPricing", "setPrice", "carParking", val)}
                                    />

                                    <PriceSlider
                                        label={t("Price.BikeParking", "Bicycle Parking Lots & Racks")}
                                        countLabel={bikeSummary.text}
                                        mixed={bikeSummary.mixed}
                                        value={state.bikeParking ?? 0}
                                        range={report.lotParkingRange}
                                        freeLabel={freeText}
                                        onChange={(val) => trigger("instantPricing", "setPrice", "bikeParking", val)}
                                    />

                                    <div className={styles.toggleRow}>
                                        <div className={styles.toggleTextWrap}>
                                            <span className={styles.labelStrong}>
                                                {t("Parking.IncludeOther", "Include Other Buildings With Parking")}
                                            </span>
                                            <span className={styles.labelSub}>
                                                {t(
                                                    "Parking.IncludeOtherDesc",
                                                    "Also sets parking fees on stations, hubs, and service buildings with parking lanes."
                                                )}
                                            </span>
                                        </div>
                                        <SwitchToggle
                                            checked={includeOtherParking}
                                            onToggle={(next) => trigger("instantPricing", "setIncludeOtherParking", next)}
                                        />
                                    </div>
                                </div>

                                <div className={styles.sectionCard}>
                                    <div className={styles.sectionHeader}>
                                        <div className={styles.sectionTitleRow}>
                                            <span className={styles.sectionTitle}>
                                                {t("Section.DistrictParking", "District Roadside Parking")}
                                            </span>
                                            <span className={styles.countPill}>{report.districtCount ?? 0}</span>
                                        </div>
                                    </div>

                                    <PriceSlider
                                        label={t("Price.DistrictParking", "Roadside Parking Fee (All Districts)")}
                                        countLabel={districtSummary.text}
                                        mixed={districtSummary.mixed}
                                        value={state.districtParking ?? 10}
                                        range={report.districtParkingRange}
                                        freeLabel={freeText}
                                        onChange={(val) => trigger("instantPricing", "setPrice", "districtParking", val)}
                                    />
                                </div>

                        {/* Park & Leisure Admission Fees (auto-hidden when no Park Areas exist) */}
                        {(report.parkCount ?? 0) > 0 && (
                            <div className={styles.sectionCard}>
                                <div className={styles.sectionHeader}>
                                    <div className={styles.sectionTitleRow}>
                                        <span className={styles.sectionTitle}>
                                            {t("Section.ParkAdmission", "Park & Leisure Admission")}
                                        </span>
                                        <span className={styles.countPill}>{report.parkCount ?? 0}</span>
                                    </div>
                                </div>

                                <PriceSlider
                                    label={t("Price.ParkAdmission", "Park Entry Fee")}
                                    countLabel={parkSummary.text}
                                    mixed={parkSummary.mixed}
                                    value={state.parkAdmission ?? 10}
                                    range={report.parkAdmissionRange}
                                    freeLabel={t("FreeEntry", "Free Entry (₡0)")}
                                    onChange={(val) => trigger("instantPricing", "setPrice", "parkAdmission", val)}
                                />

                                <span className={styles.noteText}>
                                    {t(
                                        "Note.ParkTier",
                                        "Setting ₡0 enables Free Entry (once unlocked). Higher values are automatically capped by each park's tier limit."
                                    )}
                                </span>
                            </div>
                        )}
                    </div>
                </Scrollable>
            </div>

            <div className={styles.footer}>
                <span className={styles.statusText}>
                    {report.statusText || t("Status.Ready", "Ready to apply prices.")}
                </span>
            </div>
        </div>
    );
};
