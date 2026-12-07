using Colossal.IO.AssetDatabase;
using Colossal.Logging;
using Game;
using Game.Modding;
using Game.SceneFlow;

namespace InstantPricing
{
    /// <summary>
    /// Entry point for the Instant Pricing mod. Registers settings, localization, and ECS pricing systems.
    /// </summary>
    public class Mod : IMod
    {
        public static readonly ILog log = LogManager.GetLogger($"{nameof(InstantPricing)}.{nameof(Mod)}").SetShowsErrorsInUI(false);
        public static Setting setting { get; private set; }

        public void OnLoad(UpdateSystem updateSystem)
        {
            log.Info(nameof(OnLoad));

            if (GameManager.instance.modManager.TryGetExecutableAsset(this, out var asset))
                log.Info($"Current mod asset at {asset.path}");

            setting = new Setting(this);
            setting.RegisterInOptionsUI();
            ModLocalization.RegisterAll(setting);
            AssetDatabase.global.LoadSettings(nameof(InstantPricing), setting, new Setting(this));

            updateSystem.UpdateAt<InstantPricingSystem>(SystemUpdatePhase.GameSimulation);
            updateSystem.UpdateAt<InstantPricingUISystem>(SystemUpdatePhase.UIUpdate);

            log.Info("InstantPricing loaded.");
        }

        public void OnDispose()
        {
            log.Info(nameof(OnDispose));
            if (setting != null)
            {
                setting.UnregisterInOptionsUI();
                setting = null;
            }
        }
    }
}
