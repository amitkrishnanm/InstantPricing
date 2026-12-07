import { ModRegistrar } from "cs2/modding";
import { InstantPricingMenuButton, InstantPricingPanelHost } from "./mods/InstantPricingMenu";

const register: ModRegistrar = (moduleRegistry) => {
    moduleRegistry.append("UniversalModMenu", InstantPricingMenuButton);
    moduleRegistry.append("Game", InstantPricingPanelHost);
};

export default register;
