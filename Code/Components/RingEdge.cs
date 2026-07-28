using Colossal.Serialization.Entities;
using Unity.Entities;

namespace RoundaboutMarker.Components
{
    /// <summary>
    /// Marca vacía sobre una entidad Edge: "este tramo de carretera es parte de un anillo marcado por
    /// el jugador". La presencia del componente es el dato -- no lleva campos, así que se serializa
    /// como IEmptySerializable (ISerializable con métodos vacíos no vale para componentes sin campos).
    /// </summary>
    public struct RingEdge : IComponentData, IEmptySerializable
    {
    }
}
