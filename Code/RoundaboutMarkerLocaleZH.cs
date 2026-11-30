using System.Collections.Generic;
using Colossal;

namespace RoundaboutMarker
{
    // Simplified Chinese (zh-HANS) strings, translated from the en-US source.
    public class RoundaboutMarkerLocaleZH : IDictionarySource
    {
        private readonly RoundaboutMarkerSettings _settings;

        public RoundaboutMarkerLocaleZH(RoundaboutMarkerSettings settings)
        {
            _settings = settings;
        }

        public IEnumerable<KeyValuePair<string, string>> ReadEntries(IList<IDictionaryEntryError> errors, Dictionary<string, int> indexCounts)
        {
            return new Dictionary<string, string>
            {
                // Nombre del mod tal y como aparece en la lista de la izquierda del menú de opciones
                // (junto a Traffic y los demás) -- sin esto se ve la clave sin traducir.
                { _settings.GetSettingsLocaleID(), "环岛标记" },
                { _settings.GetOptionTabLocaleID(RoundaboutMarkerSettings.GeneralTab), "常规" },
                { _settings.GetOptionTabLocaleID(RoundaboutMarkerSettings.KeybindingsTab), "快捷键" },
                { _settings.GetOptionGroupLocaleID("Keybindings"), "快捷键" },
                { _settings.GetOptionGroupLocaleID("Sound"), "声音" },
                { _settings.GetOptionGroupLocaleID("Actions"), "操作" },
                { _settings.GetOptionGroupLocaleID("Help"), "帮助" },
                { _settings.GetOptionLabelLocaleID(nameof(RoundaboutMarkerSettings.ApplyToolBinding)), "标记 / 取消标记路口" },
                { _settings.GetOptionDescLocaleID(nameof(RoundaboutMarkerSettings.ApplyToolBinding)), "点击路口将其标记为环岛的一部分，再次点击取消标记。" },
                { _settings.GetOptionLabelLocaleID(nameof(RoundaboutMarkerSettings.CancelToolBinding)), "撤销上一次点击" },
                { _settings.GetOptionDescLocaleID(nameof(RoundaboutMarkerSettings.CancelToolBinding)), "逐次撤销最近的点击。" },
                { _settings.GetOptionLabelLocaleID(nameof(RoundaboutMarkerSettings.ToggleToolBinding)), "切换环岛标记工具" },
                { _settings.GetOptionDescLocaleID(nameof(RoundaboutMarkerSettings.ToggleToolBinding)), "启用或停用环岛标记工具，与点击工具栏按钮相同。" },
                { _settings.GetOptionLabelLocaleID(nameof(RoundaboutMarkerSettings.ConnectionSoundVolume)), "闭合提示音音量" },
                { _settings.GetOptionDescLocaleID(nameof(RoundaboutMarkerSettings.ConnectionSoundVolume)), "环岛闭合时播放的提示音音量。设为 0 静音。" },
                { _settings.GetOptionLabelLocaleID(nameof(RoundaboutMarkerSettings.ResetAllRoundabouts)), "重置所有环岛" },
                { _settings.GetOptionDescLocaleID(nameof(RoundaboutMarkerSettings.ResetAllRoundabouts)), "移除地图上所有路口的环岛标记，所有已标记的环岛恢复正常行为。此操作无法撤销。" },
                { _settings.GetOptionWarningLocaleID(nameof(RoundaboutMarkerSettings.ResetAllRoundabouts)), "这将移除你在地图上标记的所有环岛。确定吗？" },
                { _settings.GetOptionLabelLocaleID(nameof(RoundaboutMarkerSettings.ShowUsageInstructions)), "显示使用说明" },
                { _settings.GetOptionDescLocaleID(nameof(RoundaboutMarkerSettings.ShowUsageInstructions)), "在下方显示简要使用指南，包括圆圈变红时的处理方法。" },
                { _settings.GetOptionLabelLocaleID(nameof(RoundaboutMarkerSettings.UsageInstructions)), RoundaboutMarkerSettings.UsageInstructionsText },
            };
        }

        public void Unload()
        {
        }
    }
}
