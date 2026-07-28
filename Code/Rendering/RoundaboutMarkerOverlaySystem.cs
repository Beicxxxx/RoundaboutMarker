using Colossal.Entities;
using Game;
using Game.Net;
using Game.Rendering;
using Game.Tools;
using RoundaboutMarker.Tools;
using Unity.Collections;
using Unity.Entities;
using Unity.Jobs;
using UnityEngine;

namespace RoundaboutMarker.Rendering
{
    /// <summary>
    /// Dibuja un círculo en cada cruce visible de la herramienta: cian si no está marcado, amarillo si
    /// está marcado pero el anillo todavía no cierra sobre sí mismo (puede que al jugador se le haya
    /// pasado un nodo), verde si ya forma un bucle cerrado, o rojo si este cruce está en conflicto
    /// (más de 2 tramos marcados a la vez -- la detección automática probablemente eligió mal aquí, el
    /// anillo no cerrará hasta corregirlo). Escritura directa (sin job) sobre el buffer del propio
    /// OverlayRenderSystem del juego -- el número de cruces visibles a la vez es pequeño, no hace
    /// falta paralelizar.
    /// </summary>
    public partial class RoundaboutMarkerOverlaySystem : GameSystemBase
    {
        private const float CircleDiameter = 8f;
        private static readonly Color AvailableColor = new Color(0f, 0.83f, 1f, 1f);
        private static readonly Color PartialColor = new Color(1f, 0.82f, 0.1f, 1f);
        private static readonly Color ClosedColor = new Color(0.2f, 0.87f, 0.3f, 1f);
        private static readonly Color ConflictColor = new Color(0.95f, 0.15f, 0.15f, 1f);

        private ToolSystem _toolSystem;
        private RoundaboutMarkerToolSystem _markerTool;
        private OverlayRenderSystem _overlayRenderSystem;

        protected override void OnCreate()
        {
            base.OnCreate();
            _toolSystem = World.GetOrCreateSystemManaged<ToolSystem>();
            _markerTool = World.GetOrCreateSystemManaged<RoundaboutMarkerToolSystem>();
            _overlayRenderSystem = World.GetOrCreateSystemManaged<OverlayRenderSystem>();
        }

        protected override void OnUpdate()
        {
            if (_toolSystem.activeTool != _markerTool)
            {
                return;
            }

            NativeList<Entity> nodes = _markerTool.VisibleNodes;
            if (nodes.IsEmpty)
            {
                return;
            }

            OverlayRenderSystem.Buffer buffer = _overlayRenderSystem.GetBuffer(out JobHandle dependency);
            dependency.Complete();

            for (int i = 0; i < nodes.Length; i++)
            {
                Entity node = nodes[i];
                if (!EntityManager.TryGetComponent(node, out Node nodeData))
                {
                    continue;
                }
                Color color = _markerTool.GetNodeMarkState(node) switch
                {
                    NodeMarkState.Closed => ClosedColor,
                    NodeMarkState.Conflict => ConflictColor,
                    NodeMarkState.Partial => PartialColor,
                    _ => AvailableColor,
                };
                buffer.DrawCircle(color, nodeData.m_Position, CircleDiameter);
            }

            _overlayRenderSystem.AddBufferWriter(Dependency);
        }
    }
}
