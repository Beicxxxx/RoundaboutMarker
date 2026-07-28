using Colossal.IO.AssetDatabase;
using Game;
using Game.Input;
using Game.Modding;
using Game.SceneFlow;
using Game.Settings;
using Game.UI;
using RoundaboutMarker.Tools;
using Unity.Entities;

namespace RoundaboutMarker
{
    /// <summary>
    /// Las acciones integradas del juego ("Apply"/"Secondary Apply") no se pueden activar
    /// directamente para una herramienta de un mod de terceros -- hace falta declarar acciones
    /// propias con estos atributos (parte del SDK de modding, no específico de ningún mod) y
    /// asignarlas vía applyActionOverride/cancelActionOverride en la herramienta.
    /// </summary>
    [FileLocation("RoundaboutMarker")]
    [SettingsUITabOrder(RoundaboutMarkerSettings.GeneralTab, RoundaboutMarkerSettings.KeybindingsTab)]
    [SettingsUIMouseAction(
        RoundaboutMarkerSettings.ApplyToolAction,
        ActionType.Button,
        SettingsUIInputActionAttribute.kDefaultRebindOptions,
        ModifierOptions.Disallow,
        false,
        usages: new[] { RoundaboutMarkerSettings.ToolActiveUsage })]
    [SettingsUIMouseAction(
        RoundaboutMarkerSettings.CancelToolAction,
        ActionType.Button,
        SettingsUIInputActionAttribute.kDefaultRebindOptions,
        ModifierOptions.Disallow,
        false,
        usages: new[] { RoundaboutMarkerSettings.ToolActiveUsage })]
    // A diferencia de ApplyToolAction/CancelToolAction (solo activas mientras la herramienta ya está
    // en marcha, de ahí ToolActiveUsage), este atajo tiene que funcionar para ENCENDER la herramienta
    // desde fuera -- con el juego en modo normal (kDefaultUsage), en el editor (kEditorUsage), o con
    // otra herramienta activa (kToolUsage). Mismo patrón exacto que usa Traffic para su propio
    // Ctrl+R (ToggleLaneConnectorTool).
    [SettingsUIKeyboardAction(RoundaboutMarkerSettings.ToggleToolAction, Usages.kDefaultUsage, Usages.kEditorUsage, Usages.kToolUsage)]
    public class RoundaboutMarkerSettings : ModSetting
    {
        public const string GeneralTab = "General";
        public const string KeybindingsTab = "Keybindings";
        public const string ApplyToolAction = "ApplyToolAction";
        public const string CancelToolAction = "CancelToolAction";
        public const string ToggleToolAction = "ToggleToolAction";
        public const string ToolActiveUsage = "RoundaboutMarker.Tool";
        public const string SettingsAssetName = "RoundaboutMarker Settings";

        public static RoundaboutMarkerSettings Instance { get; private set; }

        [SettingsUISection(KeybindingsTab, "Keybindings")]
        [SettingsUIMouseBinding(BindingMouse.Left, ApplyToolAction, ctrl: false)]
        public ProxyBinding ApplyToolBinding { get; set; }

        [SettingsUISection(KeybindingsTab, "Keybindings")]
        [SettingsUIMouseBinding(BindingMouse.Right, CancelToolAction, ctrl: false)]
        public ProxyBinding CancelToolBinding { get; set; }

        // Ctrl+R ya lo usa el mod Traffic para su propia herramienta (LaneConnectorToolAction) --
        // con Traffic instalado esa acción se lleva la pulsación y la nuestra nunca llega a
        // activarse. Ctrl+G no choca con ningún atajo conocido de Traffic ni del juego base.
        [SettingsUISection(KeybindingsTab, "Keybindings")]
        [SettingsUIKeyboardBinding(BindingKeyboard.G, ToggleToolAction, ctrl: true)]
        public ProxyBinding ToggleToolBinding { get; set; }

        [SettingsUISection(GeneralTab, "Sound")]
        [SettingsUISlider(min = 0f, max = 1f, step = 0.05f, unit = Unit.kFloatSingleFraction)]
        public float ConnectionSoundVolume { get; set; }

        [SettingsUISection(GeneralTab, "Help")]
        public bool ShowUsageInstructions { get; set; }

        /// <summary>
        /// El widget MultilineText del propio juego no tiene ningún campo de "valor"/"descripción" --
        /// solo etiqueta (displayName) e icono (confirmado descompilando
        /// Game.UI.Widgets.MultilineTextSettingItemData). El texto real que se ve sale de la
        /// ETIQUETA vía GetOptionLabelLocaleID (ver RoundaboutMarkerLocaleEN); el valor que devuelve
        /// este getter no se usa para nada, solo satisface el tipo string que exige la propiedad.
        /// </summary>
        [SettingsUISection(GeneralTab, "Help")]
        [SettingsUIMultilineText]
        [SettingsUIHideByCondition(typeof(RoundaboutMarkerSettings), nameof(HideUsageInstructions))]
        public string UsageInstructions => string.Empty;

        /// <summary>
        /// Probadas 16 sintaxis distintas (etiquetas HTML de color, BBCode, enlaces Markdown,
        /// cursiva...) contra este campo -- el saneador del propio juego las descarta todas menos
        /// **negrita**, que sí funciona. No hay forma de conseguir color real aquí sin construir un
        /// panel de UI propio.
        /// </summary>
        internal const string UsageInstructionsText =
            "1. Click the toolbar button to turn on the tool. Nearby intersections light up as " +
            "**blue** circles.\n\n" +
            "2. Click your way around the ring, one intersection at a time. Each one you touch " +
            "switches to **yellow**.\n\n" +
            "3. Once you've gone all the way around and the loop closes on itself, every circle in " +
            "that ring flips to **green** and the roundabout behavior is actually applied.\n\n" +
            "4. If a circle turns **red** instead, the automatic detection latched onto the wrong pair " +
            "of lanes at that intersection -- usually an entrance or exit ramp that curves too gently " +
            "to tell apart from the ring itself. Click it again: it tries the next best guess, so keep " +
            "clicking until it settles on **yellow** or **green**. Run out of guesses and it gives up " +
            "and unmarks itself, ready for you to start over.\n\n" +
            "5. **Right-click** walks back through your last clicks one at a time if you change your " +
            "mind. **Escape**, or the toolbar button, closes the tool whenever you're done.";

        public bool HideUsageInstructions()
        {
            return !ShowUsageInstructions;
        }

        /// <summary>
        /// Quita la marca de anillo de TODOS los tramos del mapa -- cada rotonda marcada vuelve a su
        /// comportamiento normal. Botón de tipo acción (propiedad solo con setter): el valor en sí no
        /// importa, pulsar el botón dispara el setter.
        /// </summary>
        [SettingsUISection(GeneralTab, "Actions")]
        [SettingsUIButton]
        [SettingsUIConfirmation]
        [SettingsUIDisableByCondition(typeof(RoundaboutMarkerSettings), nameof(IsNotGameOrEditor))]
        [SettingsUIHideByCondition(typeof(RoundaboutMarkerSettings), nameof(IsNotGameOrEditor))]
        public bool ResetAllRoundabouts
        {
            set
            {
                World.DefaultGameObjectInjectionWorld?
                    .GetExistingSystemManaged<RoundaboutMarkerToolSystem>()?
                    .ResetAllRoundabouts();
            }
        }

        /// <summary>
        /// AssetDatabase.LoadSettings pide una segunda instancia "de repuesto" solo para leer sus
        /// valores por defecto -- si su constructor también hiciera "Instance = this", pisaría la
        /// instancia real (la registrada en RegisterInOptionsUI, la que la UI de opciones edita de
        /// verdad), dejando Instance apuntando para siempre a un objeto congelado en los valores por
        /// defecto. Por eso asDefault evita tocar Instance en ese caso -- mismo patrón que usa Traffic.
        /// </summary>
        public RoundaboutMarkerSettings(IMod mod, bool asDefault = false) : base(mod)
        {
            if (!asDefault)
            {
                Instance = this;
            }
            SetDefaults();
        }

        public override void SetDefaults()
        {
            ConnectionSoundVolume = 0.5f;
            ShowUsageInstructions = true;
        }

        /// <summary>
        /// El botón de reset necesita un mundo de partida cargado (con RoundaboutMarkerToolSystem
        /// activo) para hacer nada útil -- se oculta en el menú principal, donde no hay ninguna
        /// rotonda que restablecer.
        /// </summary>
        public bool IsNotGameOrEditor()
        {
            return (GameManager.instance.gameMode & GameMode.GameOrEditor) == 0;
        }
    }
}
