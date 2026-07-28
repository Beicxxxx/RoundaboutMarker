import { ModRegistrar } from "cs2/modding";
import { RoundaboutMarkerButton } from "modUI/roundaboutMarkerButton";

const register: ModRegistrar = (moduleRegistry) => {
  moduleRegistry.append("GameTopLeft", RoundaboutMarkerButton);
};

export default register;
