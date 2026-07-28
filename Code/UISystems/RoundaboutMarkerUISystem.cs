using Colossal.UI.Binding;
using Game;
using Game.Input;
using Game.Tools;
using Game.UI;
using RoundaboutMarker.Tools;

namespace RoundaboutMarker.UISystems
{
    public partial class RoundaboutMarkerUISystem : UISystemBase
    {
        public const string ModId = "RoundaboutMarker";
        public const string ToggleToolBinding = "toggleTool";
        public const string RingClosedEventVersionBinding = "ringClosedEventVersion";
        public const string SoundVolumeBinding = "soundVolume";

        private ToolSystem _toolSystem;
        private DefaultToolSystem _defaultTool;
        private RoundaboutMarkerToolSystem _markerTool;
        private ProxyAction _toggleToolAction;
        private ValueBinding<int> _ringClosedEventVersionBinding;
        private ValueBinding<float> _soundVolumeBinding;
        private int _lastKnownRingClosedEventVersion;
        private float _lastKnownSoundVolume;

        public override GameMode gameMode => GameMode.GameOrEditor;

        protected override void OnCreate()
        {
            base.OnCreate();
            _toolSystem = World.GetOrCreateSystemManaged<ToolSystem>();
            _defaultTool = World.GetOrCreateSystemManaged<DefaultToolSystem>();
            _markerTool = World.GetOrCreateSystemManaged<RoundaboutMarkerToolSystem>();
            AddBinding(new TriggerBinding(ModId, ToggleToolBinding, ToggleTool));
            _ringClosedEventVersionBinding = new ValueBinding<int>(ModId, RingClosedEventVersionBinding, 0);
            AddBinding(_ringClosedEventVersionBinding);
            _lastKnownSoundVolume = RoundaboutMarkerSettings.Instance.ConnectionSoundVolume;
            _soundVolumeBinding = new ValueBinding<float>(ModId, SoundVolumeBinding, _lastKnownSoundVolume);
            AddBinding(_soundVolumeBinding);
        }

        protected override void OnUpdate()
        {
            base.OnUpdate();

            // GetAction() puede devolver null si se pide en OnCreate: en ese momento
            // (dentro de Mod.OnLoad) el InputManager todavía no ha terminado de registrar
            // las acciones de teclado nuevas. Se pide de forma perezosa aquí en su lugar,
            // reintentando cada fotograma hasta que esté disponible.
            if (_toggleToolAction == null)
            {
                _toggleToolAction = RoundaboutMarkerSettings.Instance.GetAction(RoundaboutMarkerSettings.ToggleToolAction);
                if (_toggleToolAction != null)
                {
                    _toggleToolAction.shouldBeEnabled = true;
                }
            }

            if (_toggleToolAction != null && _toggleToolAction.WasPerformedThisFrame())
            {
                ToggleTool();
            }

            int version = _markerTool.RingClosedEventVersion;
            if (version != _lastKnownRingClosedEventVersion)
            {
                _lastKnownRingClosedEventVersion = version;
                _ringClosedEventVersionBinding.Update(version);
            }

            float soundVolume = RoundaboutMarkerSettings.Instance.ConnectionSoundVolume;
            if (soundVolume != _lastKnownSoundVolume)
            {
                _lastKnownSoundVolume = soundVolume;
                _soundVolumeBinding.Update(soundVolume);
            }
        }

        private void ToggleTool()
        {
            _toolSystem.activeTool = _toolSystem.activeTool == _markerTool ? _defaultTool : _markerTool;
        }
    }
}
