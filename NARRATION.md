# Narration

The game can speak a line at six moments. Nothing is recorded yet, so nothing plays, and the game
runs exactly as it does now.

## The moments

| event | when it fires | where the clip name lives |
| --- | --- | --- |
| `mission_started` | a mission begins | `MissionSystem.NARR`, pair `start` |
| `fare_picked_up` | a passenger gets in the microbus (mission one) | `MissionSystem.NARR`, pair `pickup` |
| `fare_dropped` | a passenger is delivered (mission one) | `MissionSystem.NARR`, pair `drop` |
| `mission_failed` | a mission fails | `MissionSystem.NARR`, pair `fail` |
| `heat_rose` | the player knocks someone down and the stars go up | `GameRoot.Ko` |
| `arrest` | the police catch the player | `GameRoot.BeginArrest` |

## Adding a line

1. Put the file in `Assets/Resources/Narration/`, named for what it says, for example
   `m1_start.wav`. Any format Unity reads works: wav, ogg, mp3.
2. The clip name is already in the mission data next to its event (`MissionSystem.NARR`), for
   example `"start", "m1_start"`. If the file name and that name match, the line plays.
   To use a different name, change the string in the table. That is the only edit.
3. For `heat_rose` and `arrest` the clip name is the event name, so the files are
   `Narration/heat_rose.*` and `Narration/arrest.*`.

## Behaviour

- A name with no file behind it is looked up once, remembered as missing, and skipped. No error,
  no warning, no cost after the first try.
- One line at a time: a new line cuts the previous one.
- The bus is `Narration.Raise(event, clipName)` in `Assets/Scripts/Narration.cs`. Anything else
  that wants to react to a moment can subscribe to `Narration.Raised` without touching audio.
- Missions two to five are single-objective, so they only raise `start` and `fail` today.
