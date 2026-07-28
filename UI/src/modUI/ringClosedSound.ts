// Sonido de "conexión" al cerrar un anillo, vía trigger("audio","playSound", nombre) --
// Game.UI.AudioBindings, el mismo mecanismo que usa el propio juego para sus sonidos de interfaz.
//
// Intentos previos descartados:
// 1. 8 nombres reales de eventos de audio extraídos de los assets del juego (ux_snapping, ux_ding...)
//    -- ninguno sonó, porque resultaron ser de un subsistema de audio distinto (efectos de mundo/FMOD),
//    no de la colección "Audio/UI Sounds" que consume este binding.
// 2. Sintetizar el sonido con la Web Audio API (AudioContext) -- typeof AudioContext es undefined en
//    el motor de UI del juego, y llamarlo rompía la interfaz entera al salir de la herramienta.
// 3. Reproducir un WAV propio con el elemento <audio> -- typeof Audio también es undefined ahí.
//
// La lista de abajo sí son las claves reales: se extrajeron localizando en el binario
// Cities2_Data/resources.assets el asset "Audio/UI Sounds" (la propia ScriptableObject
// UISoundCollection que consume este trigger) y leyendo los nombres serializados de su array
// m_Sounds directamente -- no son una suposición.
import { trigger } from "cs2/api";

const RING_CLOSED_SOUND = "enable-building";

export function playRingClosedSound(volume: number): void {
  if (volume <= 0) {
    return;
  }
  try {
    trigger("audio", "playSound", RING_CLOSED_SOUND, volume);
  } catch {
    // Silencioso a propósito: en el peor caso no suena nada, nunca debe romper la interfaz.
  }
}
