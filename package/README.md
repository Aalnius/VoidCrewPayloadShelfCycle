# Payload Shelf Cycle

Changes what the payload launcher's cycle inputs do.

**Vanilla:** cycling switches between different payload launcher modules.

**With this mod:** cycling takes the next item from a launcher's shelf slots, loads it into that launcher's launch slot, and puts the item that was loaded back into the shelf slot the new item came from. Cycle up goes forward, cycle down goes backward.

- **Multiple launchers:** cycling walks every shelf slot of every launcher in order. When an item is loaded into a launcher, that launcher becomes the selected one, so firing uses it.
- If a launch slot is empty, the shelf item simply moves in.
- If no swap is possible anywhere (every shelf is empty), the normal vanilla behaviour runs.
- Presses are ignored while a swap is in progress or a launcher is firing.
- Firing and the HUD are unchanged.

## Install
Requires BepInEx (installed automatically by a mod manager).

## Multiplayer
Only the host and pilot or anyone interacting with the payloads should need the mod but its best if everyone has it to avoid edge case interactions.

