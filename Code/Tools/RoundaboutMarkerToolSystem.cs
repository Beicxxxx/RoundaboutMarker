using Colossal.Entities;
using Colossal.Mathematics;
using Game;
using Game.Common;
using Game.Input;
using Game.Net;
using Game.Notifications;
using Game.Prefabs;
using Game.Tools;
using RoundaboutMarker.Components;
using Unity.Collections;
using Unity.Entities;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;

namespace RoundaboutMarker.Tools
{
    /// <summary>
    /// Estado visual de un cruce respecto al anillo que se está marcando.
    /// </summary>
    public enum NodeMarkState
    {
        Available,
        Partial,
        Closed,
        Conflict,
    }

    /// <summary>
    /// Herramienta para marcar una rotonda hecha a mano. Clic en un cruce -> detecta automáticamente
    /// los 2 edges conectados que mejor continúan la curva (los del propio anillo, no las entradas o
    /// salidas, que se separan en ángulo) y alterna la marca RingEdge en ambos. Sin panel de
    /// selección por carril, sin botón Aplicar -- el cambio es inmediato.
    /// </summary>
    public partial class RoundaboutMarkerToolSystem : ToolBaseSystem
    {
        private const float VisibilityRadius = 500f;
        private const int RefreshIntervalFrames = 20;

        public override string toolID => "Roundabout Marker Tool";
        public override bool allowUnderground => false;

        public NativeList<Entity> VisibleNodes => _visibleNodes;

        /// <summary>
        /// Se incrementa cada vez que un anillo pasa de abierto a cerrado (nunca al deshacer una
        /// marca). El sistema de UI lo compara contra el último valor visto para disparar el sonido
        /// de conexión una sola vez por cierre, no en cada refresco.
        /// </summary>
        public int RingClosedEventVersion => _ringClosedEventVersion;

        private EntityQuery _nodeQuery;
        private EntityQuery _ringEdgeQuery;
        private Camera _mainCamera;
        private int _refreshCounter;
        private int _ringClosedEventVersion;
        private bool _closureBaselineEstablished;
        private NativeList<Entity> _visibleNodes;
        private NativeParallelHashSet<Entity> _closedRingNodes;
        private NativeParallelHashSet<Entity> _previouslyClosedRingNodes;
        private NativeParallelHashMap<Entity, int> _nodeDegree;
        private NativeList<UndoEntry> _undoStack;

        public override PrefabBase GetPrefab() => null;

        public override bool TrySetPrefab(PrefabBase prefab) => false;

        protected override void OnCreate()
        {
            base.OnCreate();
            _visibleNodes = new NativeList<Entity>(64, Allocator.Persistent);
            _closedRingNodes = new NativeParallelHashSet<Entity>(64, Allocator.Persistent);
            _previouslyClosedRingNodes = new NativeParallelHashSet<Entity>(64, Allocator.Persistent);
            _nodeDegree = new NativeParallelHashMap<Entity, int>(64, Allocator.Persistent);
            _undoStack = new NativeList<UndoEntry>(32, Allocator.Persistent);
            _nodeQuery = GetEntityQuery(new EntityQueryDesc
            {
                All = new[] { ComponentType.ReadOnly<Node>(), ComponentType.ReadOnly<ConnectedEdge>() },
                None = new[] { ComponentType.ReadOnly<Deleted>(), ComponentType.ReadOnly<Temp>(), ComponentType.ReadOnly<Owner>() },
            });
            _ringEdgeQuery = GetEntityQuery(new EntityQueryDesc
            {
                All = new[] { ComponentType.ReadOnly<RingEdge>(), ComponentType.ReadOnly<Edge>() },
            });
            Enabled = false;
        }

        protected override void OnStartRunning()
        {
            base.OnStartRunning();
            _mainCamera = Camera.main;
            _refreshCounter = 0;
            // ToolBaseSystem.ResetActions() (llamado desde base.OnStopRunning) pone
            // applyActionOverride/secondaryApplyActionOverride a null en cada desactivación, así que
            // hay que reasignarlos aquí, no solo una vez en OnCreate. cancelActionOverride se deja SIN
            // tocar a propósito: así cancelAction sigue resolviendo al "Cancel" nativo del propio
            // ToolBaseSystem (atado a Escape) en vez de nuestra acción personalizada -- probamos a
            // reservar Escape con una acción propia y eso rompía el menú de pausa del juego entero.
            applyActionOverride = RoundaboutMarkerSettings.Instance.GetAction(RoundaboutMarkerSettings.ApplyToolAction);
            secondaryApplyActionOverride = RoundaboutMarkerSettings.Instance.GetAction(RoundaboutMarkerSettings.CancelToolAction);
            applyAction.shouldBeEnabled = true;
            secondaryApplyAction.shouldBeEnabled = true;
            cancelAction.shouldBeEnabled = true;
            // El historial de deshacer solo tiene sentido dentro de esta activación de la herramienta.
            _undoStack.Clear();
            RefreshVisibleNodes();
            RefreshRingClosureState();
        }

        protected override void OnStopRunning()
        {
            base.OnStopRunning();
            _visibleNodes.Clear();
            _mainCamera = null;
        }

        public override void InitializeRaycast()
        {
            base.InitializeRaycast();
            m_ToolRaycastSystem.collisionMask = CollisionMask.OnGround | CollisionMask.Overground;
            m_ToolRaycastSystem.typeMask = TypeMask.Net;
            m_ToolRaycastSystem.netLayerMask = Layer.Road;
            m_ToolRaycastSystem.iconLayerMask = IconLayerMask.None;
            m_ToolRaycastSystem.utilityTypeMask = UtilityTypes.None;
        }

        protected override JobHandle OnUpdate(JobHandle inputDeps)
        {
            if (m_FocusChanged)
            {
                return inputDeps;
            }

            bool cancelPressed = cancelAction.WasPressedThisFrame();
            bool secondaryPressed = secondaryApplyAction.WasPressedThisFrame();
            bool raycastValid = (m_ToolRaycastSystem.raycastFlags & (RaycastFlags.DebugDisable | RaycastFlags.UIDisable)) == 0;

            // cancelAction es el "Cancel" nativo del propio juego, atado tanto a Escape como al botón
            // derecho del ratón -- un clic derecho dispara cancelAction Y secondaryApplyAction a la
            // vez (confirmado probándolo). Por eso, si secondaryApplyAction también se disparó, se
            // prioriza deshacer; "salir de la herramienta" solo cuenta cuando cancelAction se dispara
            // SOLO, es decir, cuando lo lanzó Escape.
            if (secondaryPressed)
            {
                if (raycastValid)
                {
                    UndoLastMark();
                }
            }
            else if (cancelPressed)
            {
                m_ToolSystem.activeTool = m_DefaultToolSystem;
                return inputDeps;
            }
            else if (raycastValid && applyAction.WasPressedThisFrame())
            {
                ToggleNodeUnderCursor();
            }

            _refreshCounter++;
            if (_refreshCounter >= RefreshIntervalFrames)
            {
                _refreshCounter = 0;
                RefreshVisibleNodes();
                RefreshRingClosureState();
            }

            return inputDeps;
        }

        /// <summary>
        /// Estado visual de un cruce: sin marcar, marcado pero el anillo aún no cierra sobre sí mismo
        /// (falta algún tramo -- el jugador puede haberse saltado un nodo), marcado y ya forma un
        /// bucle cerrado, o en conflicto: este cruce tiene más de 2 tramos marcados en total, señal de
        /// que aquí (o en un vecino) la detección automática de "carril de continuación" eligió una
        /// entrada/salida en vez del tramo real del anillo -- típico en rotondas grandes con ramales
        /// muy tangenciales. Ese anillo nunca cerrará hasta corregir ese cruce (desmarcarlo y
        /// volver a marcarlo, o revisar su geometría).
        /// </summary>
        public NodeMarkState GetNodeMarkState(Entity node)
        {
            if (!TryGetCurrentlyMarkedPair(node, out _, out _))
            {
                return NodeMarkState.Available;
            }
            if (_closedRingNodes.Contains(node))
            {
                return NodeMarkState.Closed;
            }
            if (_nodeDegree.TryGetValue(node, out int degree) && degree > 2)
            {
                return NodeMarkState.Conflict;
            }
            return NodeMarkState.Partial;
        }

        /// <summary>
        /// Quita la marca de anillo (RingEdge/RingClosed) de todos los tramos del mapa, no solo los
        /// visibles ahora mismo -- se invoca desde el botón "Restablecer todas las rotondas" del menú
        /// de opciones, así que debe funcionar tanto si la herramienta está activa como si no.
        /// </summary>
        public void ResetAllRoundabouts()
        {
            NativeArray<Entity> markedEdges = _ringEdgeQuery.ToEntityArray(Allocator.Temp);
            for (int i = 0; i < markedEdges.Length; i++)
            {
                SetMarked(markedEdges[i], false);
            }
            markedEdges.Dispose();
            _undoStack.Clear();
            RefreshRingClosureState();
        }

        /// <summary>
        /// Clic en un cruce sin marcar -> marca el mejor par candidato (tangentes más opuestas). Clic
        /// en un cruce ya marcado y SIN conflicto -> lo desmarca (comportamiento de siempre). Clic en
        /// un cruce EN CONFLICTO (la detección automática eligió mal, típico con ramales muy
        /// tangenciales en rotondas grandes) -> en vez de desmarcar, prueba el siguiente mejor par
        /// candidato; si se agotan los candidatos, termina desmarcando del todo para poder empezar de
        /// nuevo. Cada clic queda registrado en el historial de deshacer (ver UndoLastMark).
        /// </summary>
        private void ToggleNodeUnderCursor()
        {
            if (!GetRaycastResult(out Entity node, out RaycastHit _) || !IsValidNode(node))
            {
                return;
            }

            NativeList<CandidatePair> candidates = new NativeList<CandidatePair>(8, Allocator.Temp);
            ComputeCandidatePairs(node, candidates);
            if (candidates.Length == 0)
            {
                candidates.Dispose();
                return;
            }

            UndoEntry undo = default;
            int markedIndex = FindMarkedPairIndex(candidates);
            if (markedIndex < 0)
            {
                SetMarked(candidates[0].EdgeA, true);
                SetMarked(candidates[0].EdgeB, true);
                undo.AddedA = candidates[0].EdgeA;
                undo.AddedB = candidates[0].EdgeB;
            }
            else
            {
                bool wasConflict = GetNodeMarkState(node) == NodeMarkState.Conflict;
                SetMarked(candidates[markedIndex].EdgeA, false);
                SetMarked(candidates[markedIndex].EdgeB, false);
                undo.RemovedA = candidates[markedIndex].EdgeA;
                undo.RemovedB = candidates[markedIndex].EdgeB;
                int nextIndex = markedIndex + 1;
                if (wasConflict && nextIndex < candidates.Length)
                {
                    SetMarked(candidates[nextIndex].EdgeA, true);
                    SetMarked(candidates[nextIndex].EdgeB, true);
                    undo.AddedA = candidates[nextIndex].EdgeA;
                    undo.AddedB = candidates[nextIndex].EdgeB;
                }
            }

            _undoStack.Add(undo);
            candidates.Dispose();
            RefreshRingClosureState();
        }

        /// <summary>
        /// Deshace exactamente lo que hizo el último clic (marcar, desmarcar, o el cambio de candidato
        /// en un cruce en conflicto), sin salir de la herramienta. Si no queda nada que deshacer, no
        /// hace nada -- para salir de la herramienta se usa el propio botón de la barra.
        /// </summary>
        private void UndoLastMark()
        {
            if (_undoStack.IsEmpty)
            {
                return;
            }
            UndoEntry entry = _undoStack[_undoStack.Length - 1];
            _undoStack.RemoveAt(_undoStack.Length - 1);

            if (entry.AddedA != Entity.Null)
            {
                SetMarked(entry.AddedA, false);
            }
            if (entry.AddedB != Entity.Null)
            {
                SetMarked(entry.AddedB, false);
            }
            if (entry.RemovedA != Entity.Null)
            {
                SetMarked(entry.RemovedA, true);
            }
            if (entry.RemovedB != Entity.Null)
            {
                SetMarked(entry.RemovedB, true);
            }

            RefreshRingClosureState();
        }

        private void SetMarked(Entity edge, bool marked)
        {
            if (marked && !EntityManager.HasComponent<RingEdge>(edge))
            {
                EntityManager.AddComponent<RingEdge>(edge);
            }
            else if (!marked && EntityManager.HasComponent<RingEdge>(edge))
            {
                EntityManager.RemoveComponent<RingEdge>(edge);
            }

            if (!marked && EntityManager.HasComponent<RingClosed>(edge))
            {
                EntityManager.RemoveComponent<RingClosed>(edge);
            }

            // Forzar que el juego recalcule los carriles de este edge y de sus dos nodos, para que
            // RoundaboutFlagSystem vea carriles frescos con tag Updated y reevalúe la marca.
            if (!EntityManager.HasComponent<Updated>(edge))
            {
                EntityManager.AddComponent<Updated>(edge);
            }
            if (EntityManager.TryGetComponent(edge, out Edge edgeData))
            {
                if (!EntityManager.HasComponent<Updated>(edgeData.m_Start))
                {
                    EntityManager.AddComponent<Updated>(edgeData.m_Start);
                }
                if (!EntityManager.HasComponent<Updated>(edgeData.m_End))
                {
                    EntityManager.AddComponent<Updated>(edgeData.m_End);
                }
            }
        }

        private bool IsValidNode(Entity node)
        {
            if (!EntityManager.HasComponent<Node>(node) || !EntityManager.TryGetBuffer(node, isReadOnly: true, out DynamicBuffer<ConnectedEdge> edges))
            {
                return false;
            }
            int count = 0;
            for (int i = 0; i < edges.Length; i++)
            {
                if (IsRoadEdge(edges[i].m_Edge))
                {
                    count++;
                }
            }
            // Un nodo con solo 2 tramos es un punto donde el juego subdivide la curva de una
            // carretera, no un cruce real -- solo cuentan los nodos con una bifurcación de verdad.
            return count >= 3;
        }

        private bool IsRoadEdge(Entity edge)
        {
            return EntityManager.TryGetComponent(edge, out Composition composition) &&
                   EntityManager.TryGetBuffer(composition.m_Edge, isReadOnly: true, out DynamicBuffer<NetCompositionLane> lanes) &&
                   HasRoadLane(lanes);
        }

        private static bool HasRoadLane(DynamicBuffer<NetCompositionLane> lanes)
        {
            for (int i = 0; i < lanes.Length; i++)
            {
                if ((lanes[i].m_Flags & LaneFlags.Road) != 0)
                {
                    return true;
                }
            }
            return false;
        }

        private struct CandidatePair
        {
            public Entity EdgeA;
            public Entity EdgeB;
            public float Score;
        }

        /// <summary>
        /// Qué cambió en un clic: hasta 2 edges que se desmarcaron (Removed) y hasta 2 que se marcaron
        /// (Added). Deshacer = invertir exactamente eso. Entity.Null en un campo significa "no aplica".
        /// </summary>
        private struct UndoEntry
        {
            public Entity RemovedA;
            public Entity RemovedB;
            public Entity AddedA;
            public Entity AddedB;
        }

        /// <summary>
        /// De todos los edges de carretera conectados al nodo, calcula TODOS los pares posibles,
        /// ordenados de mejor a peor según lo opuestas que estén sus tangentes hacia fuera del nodo
        /// (producto escalar más negativo primero) -- el mejor candidato es el que continúa la curva
        /// más recta a través del cruce, normalmente el propio anillo, ya que las entradas/salidas se
        /// separan en ángulo. Devuelve todos los pares (no solo el mejor) para poder probar
        /// alternativas cuando el mejor candidato resulta equivocado (ver FindMarkedPairIndex /
        /// ToggleNodeUnderCursor).
        /// </summary>
        private void ComputeCandidatePairs(Entity node, NativeList<CandidatePair> results)
        {
            results.Clear();
            if (!EntityManager.TryGetBuffer(node, isReadOnly: true, out DynamicBuffer<ConnectedEdge> connectedEdges))
            {
                return;
            }

            NativeList<Entity> roadEdges = new NativeList<Entity>(connectedEdges.Length, Allocator.Temp);
            NativeList<float3> outward = new NativeList<float3>(connectedEdges.Length, Allocator.Temp);
            for (int i = 0; i < connectedEdges.Length; i++)
            {
                Entity edge = connectedEdges[i].m_Edge;
                if (!IsRoadEdge(edge) ||
                    !EntityManager.TryGetComponent(edge, out Curve curve) ||
                    !EntityManager.TryGetComponent(edge, out Edge edgeData))
                {
                    continue;
                }
                bool isStart = edgeData.m_Start == node;
                float3 direction = isStart ? -MathUtils.StartTangent(curve.m_Bezier) : MathUtils.EndTangent(curve.m_Bezier);
                roadEdges.Add(edge);
                outward.Add(math.normalizesafe(direction));
            }

            for (int i = 0; i < roadEdges.Length; i++)
            {
                for (int j = i + 1; j < roadEdges.Length; j++)
                {
                    results.Add(new CandidatePair
                    {
                        EdgeA = roadEdges[i],
                        EdgeB = roadEdges[j],
                        Score = math.dot(outward[i], outward[j]),
                    });
                }
            }

            roadEdges.Dispose();
            outward.Dispose();

            // Orden por inserción: la lista de candidatos siempre es pequeña (pocos edges por cruce).
            for (int i = 1; i < results.Length; i++)
            {
                CandidatePair key = results[i];
                int j = i - 1;
                while (j >= 0 && results[j].Score > key.Score)
                {
                    results[j + 1] = results[j];
                    j--;
                }
                results[j + 1] = key;
            }
        }

        /// <summary>
        /// De los candidatos ya ordenados, el índice del que está realmente marcado ahora mismo (sus
        /// dos edges con RingEdge), o -1 si el cruce no está marcado. Se deriva del estado real de los
        /// componentes en vez de recordar "qué candidato se eligió" en una variable aparte, así sigue
        /// siendo correcto incluso después de guardar y cargar la partida.
        /// </summary>
        private int FindMarkedPairIndex(NativeList<CandidatePair> candidates)
        {
            for (int i = 0; i < candidates.Length; i++)
            {
                if (EntityManager.HasComponent<RingEdge>(candidates[i].EdgeA) &&
                    EntityManager.HasComponent<RingEdge>(candidates[i].EdgeB))
                {
                    return i;
                }
            }
            return -1;
        }

        private bool TryGetCurrentlyMarkedPair(Entity node, out Entity edgeA, out Entity edgeB)
        {
            edgeA = Entity.Null;
            edgeB = Entity.Null;
            NativeList<CandidatePair> candidates = new NativeList<CandidatePair>(8, Allocator.Temp);
            ComputeCandidatePairs(node, candidates);
            int markedIndex = FindMarkedPairIndex(candidates);
            bool found = markedIndex >= 0;
            if (found)
            {
                edgeA = candidates[markedIndex].EdgeA;
                edgeB = candidates[markedIndex].EdgeB;
            }
            candidates.Dispose();
            return found;
        }

        private void RefreshVisibleNodes()
        {
            _visibleNodes.Clear();
            if (_mainCamera == null)
            {
                return;
            }
            float3 cameraPos = _mainCamera.transform.position;
            float radiusSq = VisibilityRadius * VisibilityRadius;
            NativeArray<Entity> nodes = _nodeQuery.ToEntityArray(Allocator.Temp);
            for (int i = 0; i < nodes.Length; i++)
            {
                Entity node = nodes[i];
                if (!EntityManager.TryGetComponent(node, out Node nodeData) ||
                    math.distancesq(nodeData.m_Position, cameraPos) > radiusSq ||
                    !IsValidNode(node))
                {
                    continue;
                }
                _visibleNodes.Add(node);
            }
            nodes.Dispose();
        }

        /// <summary>
        /// Recalcula qué cruces marcados pertenecen a un anillo ya cerrado. Se construye el grafo de
        /// todos los edges marcados (RingEdge, no solo los visibles -- el cierre es una propiedad
        /// global del anillo) y se agrupan en componentes conexas; una componente está "cerrada" solo
        /// si TODOS sus nodos tienen exactamente 2 tramos marcados (un bucle simple sin cabos
        /// sueltos). Los anillos suelen tener pocas decenas de nodos, así que recorrer el grafo entero
        /// cada refresco (y tras cada clic) es barato.
        /// </summary>
        private void RefreshRingClosureState()
        {
            _closedRingNodes.Clear();
            _nodeDegree.Clear();

            NativeArray<Entity> markedEdges = _ringEdgeQuery.ToEntityArray(Allocator.Temp);
            if (markedEdges.Length == 0)
            {
                markedEdges.Dispose();
                _previouslyClosedRingNodes.Clear();
                _closureBaselineEstablished = true;
                return;
            }

            NativeParallelMultiHashMap<Entity, Entity> adjacency = new NativeParallelMultiHashMap<Entity, Entity>(markedEdges.Length * 2, Allocator.Temp);
            NativeList<Entity> nodes = new NativeList<Entity>(markedEdges.Length * 2, Allocator.Temp);

            for (int i = 0; i < markedEdges.Length; i++)
            {
                if (!EntityManager.TryGetComponent(markedEdges[i], out Edge edgeData))
                {
                    continue;
                }
                AddNode(edgeData.m_Start, ref _nodeDegree, ref nodes);
                AddNode(edgeData.m_End, ref _nodeDegree, ref nodes);
                IncrementDegree(edgeData.m_Start, ref _nodeDegree);
                IncrementDegree(edgeData.m_End, ref _nodeDegree);
                adjacency.Add(edgeData.m_Start, edgeData.m_End);
                adjacency.Add(edgeData.m_End, edgeData.m_Start);
            }

            NativeParallelHashSet<Entity> visited = new NativeParallelHashSet<Entity>(nodes.Length, Allocator.Temp);
            NativeList<Entity> component = new NativeList<Entity>(16, Allocator.Temp);
            NativeQueue<Entity> queue = new NativeQueue<Entity>(Allocator.Temp);

            for (int i = 0; i < nodes.Length; i++)
            {
                Entity start = nodes[i];
                if (visited.Contains(start))
                {
                    continue;
                }
                component.Clear();
                queue.Clear();
                queue.Enqueue(start);
                visited.Add(start);
                bool allDegreeTwo = true;
                while (queue.TryDequeue(out Entity current))
                {
                    component.Add(current);
                    if (_nodeDegree.TryGetValue(current, out int d) && d != 2)
                    {
                        allDegreeTwo = false;
                    }
                    if (adjacency.TryGetFirstValue(current, out Entity neighbor, out NativeParallelMultiHashMapIterator<Entity> it))
                    {
                        do
                        {
                            if (visited.Add(neighbor))
                            {
                                queue.Enqueue(neighbor);
                            }
                        } while (adjacency.TryGetNextValue(out neighbor, ref it));
                    }
                }
                if (allDegreeTwo)
                {
                    for (int j = 0; j < component.Length; j++)
                    {
                        _closedRingNodes.Add(component[j]);
                    }
                }
            }

            queue.Dispose();
            component.Dispose();
            visited.Dispose();
            nodes.Dispose();
            adjacency.Dispose();

            // Un edge solo pertenece a un anillo cerrado si sus DOS nodos están en la componente
            // cerrada -- RoundaboutFlagSystem exige RingClosed en ambos extremos de un carril antes de
            // aplicar el comportamiento de rotonda, así que hasta que el anillo cierra del todo, los
            // carriles se quedan con su comportamiento normal.
            for (int i = 0; i < markedEdges.Length; i++)
            {
                Entity edge = markedEdges[i];
                if (!EntityManager.TryGetComponent(edge, out Edge edgeData))
                {
                    continue;
                }
                bool isClosed = _closedRingNodes.Contains(edgeData.m_Start) && _closedRingNodes.Contains(edgeData.m_End);
                bool hasRingClosed = EntityManager.HasComponent<RingClosed>(edge);
                if (isClosed == hasRingClosed)
                {
                    continue;
                }
                if (isClosed)
                {
                    EntityManager.AddComponent<RingClosed>(edge);
                }
                else
                {
                    EntityManager.RemoveComponent<RingClosed>(edge);
                }
                if (!EntityManager.HasComponent<Updated>(edge))
                {
                    EntityManager.AddComponent<Updated>(edge);
                }
                if (!EntityManager.HasComponent<Updated>(edgeData.m_Start))
                {
                    EntityManager.AddComponent<Updated>(edgeData.m_Start);
                }
                if (!EntityManager.HasComponent<Updated>(edgeData.m_End))
                {
                    EntityManager.AddComponent<Updated>(edgeData.m_End);
                }
            }

            markedEdges.Dispose();

            bool newlyClosed = false;
            NativeArray<Entity> closedNow = _closedRingNodes.ToNativeArray(Allocator.Temp);
            for (int i = 0; i < closedNow.Length; i++)
            {
                if (!_previouslyClosedRingNodes.Contains(closedNow[i]))
                {
                    newlyClosed = true;
                    break;
                }
            }
            closedNow.Dispose();

            // La primera vez que se calcula el cierre en esta sesión de juego solo establece la base
            // de comparación -- si la partida se cargó con un anillo ya cerrado de antes, no debe
            // sonar como si el jugador acabara de cerrarlo.
            if (newlyClosed && _closureBaselineEstablished)
            {
                _ringClosedEventVersion++;
            }
            _closureBaselineEstablished = true;
            _previouslyClosedRingNodes.Clear();
            NativeArray<Entity> closedNodesArray = _closedRingNodes.ToNativeArray(Allocator.Temp);
            for (int i = 0; i < closedNodesArray.Length; i++)
            {
                _previouslyClosedRingNodes.Add(closedNodesArray[i]);
            }
            closedNodesArray.Dispose();
        }

        private static void AddNode(Entity node, ref NativeParallelHashMap<Entity, int> degree, ref NativeList<Entity> nodes)
        {
            if (!degree.ContainsKey(node))
            {
                degree.Add(node, 0);
                nodes.Add(node);
            }
        }

        private static void IncrementDegree(Entity node, ref NativeParallelHashMap<Entity, int> degree)
        {
            degree.TryGetValue(node, out int d);
            degree[node] = d + 1;
        }

        protected override void OnDestroy()
        {
            _visibleNodes.Dispose();
            _closedRingNodes.Dispose();
            _previouslyClosedRingNodes.Dispose();
            _nodeDegree.Dispose();
            _undoStack.Dispose();
            base.OnDestroy();
        }
    }
}
