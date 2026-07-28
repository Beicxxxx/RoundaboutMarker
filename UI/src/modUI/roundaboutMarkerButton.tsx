import { Button } from "cs2/ui";
import { bindValue, trigger, useValue } from "cs2/api";
import { tool } from "cs2/bindings";
import { useEffect, useRef } from "react";
import mod from "mod.json";
import { playRingClosedSound } from "modUI/ringClosedSound";
import roundaboutIcon from "images/roundabout_icon.svg";

const TOOL_ID = "Roundabout Marker Tool";

const ringClosedEventVersion$ = bindValue<number>(mod.id, "ringClosedEventVersion", 0);
const soundVolume$ = bindValue<number>(mod.id, "soundVolume", 1);

export const RoundaboutMarkerButton = () => {
  const selectedTool = useValue(tool.activeTool$);
  const isActive = selectedTool.id === TOOL_ID;

  const ringClosedEventVersion = useValue(ringClosedEventVersion$);
  const soundVolume = useValue(soundVolume$);
  const lastRingClosedEventVersion = useRef(ringClosedEventVersion);
  useEffect(() => {
    if (ringClosedEventVersion !== lastRingClosedEventVersion.current) {
      lastRingClosedEventVersion.current = ringClosedEventVersion;
      playRingClosedSound(soundVolume);
    }
  }, [ringClosedEventVersion, soundVolume]);

  const onClick = () => {
    trigger(mod.id, "toggleTool");
  };

  return (
    <Button src={roundaboutIcon} variant="floating" selected={isActive} onClick={onClick} />
  );
};
