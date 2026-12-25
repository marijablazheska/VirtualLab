# Virtual Lab

A 3D chemistry simulator for Meta Quest 3, desktop, and mobile Cardboard VR. Measure samples, watch colored liquids blend in transparent glassware, and read reaction products and next steps on the lab board.

## Quick start

- **Quest 3** — Install [VirtualLabAPKFinal.apk](2_Izvrshna_verzija/VirtualLabAPKFinal.apk) on the headset and launch it from Unknown Sources. Aim either Touch controller and hold the index trigger to drag.
- **Unity** — Open [the Unity project](1_Izvoren_kod/VirtualLabUnity) in Unity 6000.3.17f1, open `Assets/Scenes/VirtualLab.unity`, and press Play. Drag with the mouse or press **V** to preview Cardboard mode.
- **Gaze** — When neither controller is tracked, look at a selectable object for about a second to activate it.

## Run an experiment

1. Drag a jar onto the test tube, then drag the tube to the scale. Release when the target turns green.
2. Adjust the mass with **+ / −**. Green means on target, yellow means close, and red means further away. Colored dots show cumulative grams per substance.
3. Pour into the beaker and repeat with another substance. Press the shaker’s whisk button to mix, or transfer directly to the flask.
4. To heat, drag the beaker onto the flask and press the red burner switch. The board summarizes heating at 95°C. Switch off the burner and use the circular arrow to reset.

**Offline experiments** include acid + base, acid + carbonate, and copper sulfate + base. Try the last pair for the heating demonstration. Quantities and colors are illustrative.

**Optional AI** — For other combinations, the Unity Editor can use Google Gemini. Put your API key in `1_Izvoren_kod/VirtualLabUnity/gemini_key.txt` and keep it out of version control. The app caches responses during the session and retries with a fallback model.

## Keyboard shortcuts

| Keys | Action |
| --- | --- |
| 1–4 | Select acid, base, copper sulfate, or carbonate |
| M, ↑ / ↓, P | Weigh, adjust by 0.1 g, pour |
| X, F, H | Mix, transfer to flask, toggle heat |
| U, R, V | Toggle sound, reset, toggle VR preview |

## Contributors

Marija Blazheska 221503
Darko Milenkoski 222088
