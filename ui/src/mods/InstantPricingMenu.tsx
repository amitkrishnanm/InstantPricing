import React from "react";
import { bindValue, trigger, useValue } from "cs2/api";
import { Button, Portal, Tooltip } from "cs2/ui";
import pricingIcon from "../assets/pricing.svg";
import { InstantPricingPanel } from "./InstantPricingPanel";
import { useTranslation } from "./useTranslation";
import styles from "./InstantPricingMenu.module.scss";

const panelVisibleBinding = bindValue<boolean>("instantPricing", "panelVisible", false);

export const InstantPricingMenuButton: React.FC = () => {
    const t = useTranslation();
    const panelVisible = useValue(panelVisibleBinding);

    return (
        <Tooltip tooltip={t("ToolbarTooltip", "Instant Pricing — Global Fee & Ticket Control")}>
            <Button
                variant="floating"
                src={pricingIcon}
                selected={panelVisible}
                onSelect={() => trigger("instantPricing", "togglePanel")}
                className={styles.toolbarButton}
            />
        </Tooltip>
    );
};

export const InstantPricingPanelHost: React.FC = () => {
    const panelVisible = useValue(panelVisibleBinding);
    if (!panelVisible) return null;

    return (
        <Portal>
            <InstantPricingPanel onClose={() => trigger("instantPricing", "closePanel")} />
        </Portal>
    );
};
