using Colossal.Serialization.Entities;
using Unity.Entities;

namespace RoundaboutMarker.Components
{
    /// <summary>
    /// Marca vacía sobre una entidad Edge, subconjunto de RingEdge: "este tramo no solo es parte de un
    /// anillo marcado por el jugador, sino que ese anillo está completamente cerrado ahora mismo".
    /// Mientras el anillo esté abierto (le falte algún tramo), los edges tienen RingEdge pero no
    /// RingClosed -- RoundaboutFlagSystem exige RingClosed para aplicar el comportamiento de rotonda a
    /// los carriles, así el cambio real al juego no se aplica hasta que el círculo se cierra.
    /// </summary>
    public struct RingClosed : IComponentData, IEmptySerializable
    {
    }
}
