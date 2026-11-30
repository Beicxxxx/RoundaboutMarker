using Colossal.Logging;
using Game;
using Game.Common;
using Game.Modding;
using Game.Net;
using Game.Rendering;
using Game.SceneFlow;
using RoundaboutMarker.Rendering;
using RoundaboutMarker.Systems;
using RoundaboutMarker.Tools;
using RoundaboutMarker.UISystems;

namespace RoundaboutMarker
{
    public class Mod : IMod
    {
        public static readonly ILog Log = LogManager.GetLogger(nameof(RoundaboutMarker));
        private RoundaboutMarkerSettings _settings;

        public void OnLoad(UpdateSystem updateSystem)
        {
            Log.Info($"{nameof(Mod)}.{nameof(OnLoad)}");
            _settings = new RoundaboutMarkerSettings(this);
            _settings.RegisterKeyBindings();
            _settings.RegisterInOptionsUI();
            GameManager.instance.localizationManager.AddSource("en-US", new RoundaboutMarkerLocaleEN(_settings));
            GameManager.instance.localizationManager.AddSource("zh-HANS", new RoundaboutMarkerLocaleZH(_settings));
            Colossal.IO.AssetDatabase.AssetDatabase.global.LoadSettings(RoundaboutMarkerSettings.SettingsAssetName, _settings, new RoundaboutMarkerSettings(this, asDefault: true));
            updateSystem.UpdateAt<RoundaboutFlagSystem>(SystemUpdatePhase.Modification4B);
            updateSystem.UpdateBefore<RoundaboutFlagSystem, LaneOverlapSystem>(SystemUpdatePhase.Modification4B);
            updateSystem.UpdateAt<RoundaboutMarkerToolSystem>(SystemUpdatePhase.ToolUpdate);
            updateSystem.UpdateAfter<RoundaboutMarkerOverlaySystem, AreaRenderSystem>(SystemUpdatePhase.Rendering);
            updateSystem.UpdateAt<RoundaboutMarkerUISystem>(SystemUpdatePhase.UIUpdate);
        }

        public void OnDispose()
        {
            Log.Info($"{nameof(Mod)}.{nameof(OnDispose)}");
            _settings?.UnregisterInOptionsUI();
            _settings = null;
        }
    }
}
