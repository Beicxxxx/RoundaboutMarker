using System.Collections.Generic;
using Colossal;

namespace RoundaboutMarker
{
    /// <summary>
    /// Fuente de localización mínima, solo inglés -- no hace falta el sistema completo
    /// multi-idioma de Traffic para un mod tan pequeño. Sin esto las etiquetas de las opciones se ven
    /// bien igualmente (el propio juego genera una a partir del nombre de la propiedad); esta fuente
    /// solo hace falta para las etiquetas que sí queremos personalizar (como "How to use").
    /// </summary>
    public class RoundaboutMarkerLocaleEN : IDictionarySource
    {
        private readonly RoundaboutMarkerSettings _settings;

        public RoundaboutMarkerLocaleEN(RoundaboutMarkerSettings settings)
        {
            _settings = settings;
        }

        public IEnumerable<KeyValuePair<string, string>> ReadEntries(IList<IDictionaryEntryError> errors, Dictionary<string, int> indexCounts)
        {
            return new Dictionary<string, string>
            {
                // Nombre del mod tal y como aparece en la lista de la izquierda del menú de opciones
                // (junto a Traffic y los demás) -- sin esto se ve la clave sin traducir.
                { _settings.GetSettingsLocaleID(), "Roundabout Marker" },
                { _settings.GetOptionTabLocaleID(RoundaboutMarkerSettings.GeneralTab), "General" },
                { _settings.GetOptionTabLocaleID(RoundaboutMarkerSettings.KeybindingsTab), "Keybindings" },
                { _settings.GetOptionGroupLocaleID("Keybindings"), "Keybindings" },
                { _settings.GetOptionGroupLocaleID("Sound"), "Sound" },
                { _settings.GetOptionGroupLocaleID("Actions"), "Actions" },
                { _settings.GetOptionGroupLocaleID("Help"), "Help" },
                { _settings.GetOptionLabelLocaleID(nameof(RoundaboutMarkerSettings.ApplyToolBinding)), "Mark / Unmark Intersection" },
                { _settings.GetOptionDescLocaleID(nameof(RoundaboutMarkerSettings.ApplyToolBinding)), "Click an intersection to mark it as part of the roundabout ring, or click it again to unmark it." },
                { _settings.GetOptionLabelLocaleID(nameof(RoundaboutMarkerSettings.CancelToolBinding)), "Undo Last Click" },
                { _settings.GetOptionDescLocaleID(nameof(RoundaboutMarkerSettings.CancelToolBinding)), "Steps back through your last clicks, one at a time." },
                { _settings.GetOptionLabelLocaleID(nameof(RoundaboutMarkerSettings.ToggleToolBinding)), "Toggle Roundabout Marker Tool" },
                { _settings.GetOptionDescLocaleID(nameof(RoundaboutMarkerSettings.ToggleToolBinding)), "Activates or deactivates the Roundabout Marker tool, same as clicking its toolbar button." },
                { _settings.GetOptionLabelLocaleID(nameof(RoundaboutMarkerSettings.ConnectionSoundVolume)), "Connection Sound Volume" },
                { _settings.GetOptionDescLocaleID(nameof(RoundaboutMarkerSettings.ConnectionSoundVolume)), "Volume of the sound played when a roundabout ring closes. Set to 0 to mute it." },
                { _settings.GetOptionLabelLocaleID(nameof(RoundaboutMarkerSettings.ResetAllRoundabouts)), "Reset All Roundabouts" },
                { _settings.GetOptionDescLocaleID(nameof(RoundaboutMarkerSettings.ResetAllRoundabouts)), "Removes the ring marking from every intersection on the map. All roundabouts you've marked go back to normal behavior. This cannot be undone." },
                { _settings.GetOptionWarningLocaleID(nameof(RoundaboutMarkerSettings.ResetAllRoundabouts)), "This will remove every roundabout ring you've marked on the map. Are you sure?" },
                { _settings.GetOptionLabelLocaleID(nameof(RoundaboutMarkerSettings.ShowUsageInstructions)), "Show usage instructions" },
                { _settings.GetOptionDescLocaleID(nameof(RoundaboutMarkerSettings.ShowUsageInstructions)), "Shows a quick how-to guide below, including what to do if a circle turns red." },
                { _settings.GetOptionLabelLocaleID(nameof(RoundaboutMarkerSettings.UsageInstructions)), RoundaboutMarkerSettings.UsageInstructionsText },
            };
        }

        public void Unload()
        {
        }
    }
}
