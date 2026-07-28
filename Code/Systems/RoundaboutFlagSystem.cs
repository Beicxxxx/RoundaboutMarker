using Colossal.Entities;
using Game;
using Game.Common;
using Game.Net;
using Game.Pathfind;
using Game.Tools;
using RoundaboutMarker.Components;
using Unity.Collections;
using Unity.Entities;

namespace RoundaboutMarker.Systems
{
    /// <summary>
    /// Corre justo después de que el juego cree/actualice los carriles (Game.Net.LaneSystem,
    /// Modification4) y antes de que calcule solapes/línea (Game.Net.LaneOverlapSystem/
    /// SecondaryLaneSystem, Modification4B). Para cada carril de coche de un nodo cuyos dos edges
    /// (origen y destino) tengan RingClosed -- es decir, sean parte de un anillo YA CERRADO, no solo
    /// marcado -- le pone CarLaneFlags.Roundabout, sin dejar LeftLimit/RightLimit, porque esa
    /// combinación hace que el juego no corte el hueco de la línea exterior del anillo (confirmado con
    /// el mod Traffic). Mientras el anillo esté a medio marcar, los carriles se regeneran normales.
    /// </summary>
    public partial class RoundaboutFlagSystem : GameSystemBase
    {
        private EntityQuery _nodeQuery;

        protected override void OnCreate()
        {
            base.OnCreate();
            _nodeQuery = GetEntityQuery(new EntityQueryDesc
            {
                All = new[]
                {
                    ComponentType.ReadOnly<Node>(),
                    ComponentType.ReadOnly<SubLane>(),
                    ComponentType.ReadOnly<ConnectedEdge>(),
                    ComponentType.ReadOnly<Updated>(),
                },
                None = new[]
                {
                    ComponentType.ReadOnly<Deleted>(),
                    ComponentType.ReadOnly<Temp>(),
                },
            });
            RequireForUpdate(_nodeQuery);
        }

        protected override void OnUpdate()
        {
            NativeArray<Entity> nodes = _nodeQuery.ToEntityArray(Allocator.Temp);
            for (int i = 0; i < nodes.Length; i++)
            {
                ProcessNode(nodes[i]);
            }
            nodes.Dispose();
        }

        private void ProcessNode(Entity node)
        {
            DynamicBuffer<SubLane> subLanes = EntityManager.GetBuffer<SubLane>(node, isReadOnly: true);
            DynamicBuffer<ConnectedEdge> connectedEdges = EntityManager.GetBuffer<ConnectedEdge>(node, isReadOnly: true);

            for (int i = 0; i < subLanes.Length; i++)
            {
                Entity laneEntity = subLanes[i].m_SubLane;
                if (!EntityManager.TryGetComponent(laneEntity, out CarLane carLane) ||
                    !EntityManager.TryGetComponent(laneEntity, out Lane lane))
                {
                    continue;
                }

                Entity sourceEdge = FindEdge(connectedEdges, lane.m_StartNode);
                Entity targetEdge = lane.m_StartNode.OwnerEquals(lane.m_EndNode)
                    ? sourceEdge
                    : FindEdge(connectedEdges, lane.m_EndNode);

                if (sourceEdge == Entity.Null || targetEdge == Entity.Null ||
                    !EntityManager.HasComponent<RingClosed>(sourceEdge) ||
                    !EntityManager.HasComponent<RingClosed>(targetEdge))
                {
                    continue;
                }

                CarLaneFlags updatedFlags = (carLane.m_Flags | CarLaneFlags.Roundabout) & ~(CarLaneFlags.LeftLimit | CarLaneFlags.RightLimit);
                if (updatedFlags != carLane.m_Flags)
                {
                    carLane.m_Flags = updatedFlags;
                    EntityManager.SetComponentData(laneEntity, carLane);
                }
            }
        }

        private static Entity FindEdge(DynamicBuffer<ConnectedEdge> connectedEdges, PathNode node)
        {
            for (int i = 0; i < connectedEdges.Length; i++)
            {
                if (node.OwnerEquals(new PathNode(connectedEdges[i].m_Edge, 0)))
                {
                    return connectedEdges[i].m_Edge;
                }
            }
            return Entity.Null;
        }
    }
}
