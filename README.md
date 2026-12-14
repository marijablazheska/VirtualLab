# Virtual Lab Unity Prototype - Current Version
Main scene:
Assets/Scenes/VirtualLab.unity

This project is a Unity 3D virtual laboratory for basic experiments with substances. It includes a laboratory bench, shelf with substances, glassware, a test tube, a round-bottom flask, a scale, and a Bunsen burner. The user can measure substances, prepare samples, pour them into glassware, mix them, heat the solution, and observe visual and sound reactions.

## How to run on PC

1. Open the project in Unity 6000.3.17f1.
2. Open Assets/Scenes/VirtualLab.unity.
3. Press Play.
4. Use the mouse to click jars and action buttons.
5. Press V if you want to preview the mobile 3D Box VR mode on PC.

## Main controls

The lab uses fixed equipment nameplates, a separate framed reaction board on the wall, and speaker and reset icons above the bench. Changing readings and reaction descriptions fit within bounded text regions; reaction messages wrap instead of extending over equipment or buttons. The scale retains its own gram display and + / - controls. The layout is built in world space for desktop, Cardboard, and Quest interaction.

Keyboard shortcuts:

- 1: select Kiselina / acid
- 2: select Baza / base
- 3: select Bakar sulfat / copper sulfate
- 4: select Karbonat / carbonate
- M: measure selected substance
- P: pour/add measured sample
- X: mix substances
- H: heat the solution
- U: mute or restore lab audio
- R: reset experiment
- V: toggle 3D Box VR preview mode

Use the speaker to toggle lab audio and the circular arrow to reset the experiment. Reset preserves the audio preference. The burner LCD shows the temperature in °C.

## Laboratory equipment and its role

- Vaga / scale: Drag the filled tube onto the scale. An LCD-style display on the scale shows grams. Its + / - buttons (or Up / Down arrows) adjust the weighed sample in 0.1 g steps from 0.1 to 20 g. After pouring, the current reading clears. Colored dots beside the live reading appear after weighing and show cumulative grams per substance, including the current measured sample, until reset. The body stays dark gray.
- Epruveta / test tube: receives a sample when the selected jar lifts from the shelf and pours into it. Drag the filled tube onto the scale; dropping it on the cup tilts it over the cup, with a visible pouring stream.
- Casa / glassware: the main mixing vessel. Measured samples are poured from the test tube into the glassware.
- Kolba / round-bottom flask: The flask stays on its support above the burner. Drag the filled beaker onto it, press F, or dwell on the beaker in gaze mode. Transfer leaves the burner off. The cup becomes empty and reaction effects appear at the flask. Reset starts a fresh experiment after this transfer.
- Plamenik / Bunsen burner: heats the round-bottom flask and shows a flame when active.
- Shelf jars: contain the available substances: Kiselina, Baza, Bakar sulfat, and Karbonat.

## Correct experiment workflow

Use this sequence for the simulation to make sense:

1. Select a substance from the shelf. Wait for the jar to fill the test tube and return.
2. Drag the filled tube to the scale. The filled tube moves to the scale for measurement.
3. Drag the measured tube to the beaker. The tube pours into the cup and returns to its starting position.
4. Repeat steps 1 to 3 for a second substance.
5. Press the round whisk button on the shaker beneath the beaker. The cup swirls, then the reaction happens in the glassware.
6. Transfer the beaker contents into the flask, then press the burner power switch if you want to heat the prepared solution in the round-bottom flask.
7. Press Reset to start again.

After weighing, adjust the sample with the scale's + / - buttons before dragging the tube to the beaker. These controls support mouse and VR gaze. Tube fill level and blended cup color reflect the chosen amount; other reactions receive gram quantities in the LLM request. The built-in reaction demonstrations still use substance presence, and liquid levels are illustrative rather than density-based volume calculations.

Wait for each movement to finish before the next action. Reset can interrupt any movement and returns all equipment to its starting position. The same sequences work with keyboard, mouse, and VR gaze. The original preset measurements and simplified reaction rules are retained; heating runs those rules after the animated transfer, rather than modeling temperature-dependent chemistry.

## Example experiments

### Acid + Base

1. Select Kiselina.
2. Drag the filled tube to the scale.
3. Drag the measured tube to the beaker.
4. Select Baza.
5. Drag the filled tube to the scale.
6. Drag the measured tube to the beaker.
7. Press the round whisk button on the shaker beneath the beaker.

Result: neutralization reaction. The solution in the glassware changes to a light green color and a sound effect is played.

### Acid + Carbonate

1. Select Kiselina.
2. Drag the filled tube to the scale.
3. Drag the measured tube to the beaker.
4. Select Karbonat.
5. Drag the filled tube to the scale.
6. Drag the measured tube to the beaker.
7. Press the round whisk button on the shaker beneath the beaker.

Result: gas release reaction. The app shows smoke/bubbles and plays a reaction sound.

### Copper Sulfate + Base

1. Select Bakar sulfat.
2. Drag the filled tube to the scale.
3. Drag the measured tube to the beaker.
4. Select Baza.
5. Drag the filled tube to the scale.
6. Drag the measured tube to the beaker.
7. Press the round whisk button on the shaker beneath the beaker.

Result: blue precipitate-style reaction. The liquid changes to a stronger blue color and a sound effect is played.

## Visual and sound feedback

The application gives feedback through:

- liquid appearing in the test tube after measurement
- liquid appearing in the glassware after adding
- color changes during reactions
- smoke and bubbles for gas reactions
- flame when the Bunsen burner is active
- liquid shown in the round-bottom flask during heating
- generated beep/reaction sounds
- a result message on the reaction board

If sound is not heard, check that the Game view audio is not muted and that the computer volume is on.

## Dragging in the updated Unity source

Drag a shelf jar onto the empty test tube with the mouse or Quest index trigger. A quick click or trigger tap also fills the tube. Then hold the mouse button or a Quest index trigger on the tube. Aim at the cyan marker and release when it turns green. A missed drop returns the item. Drag the filled beaker to the flask to transfer without heating. With gaze alone, dwell on the filled tube to weigh it, then on the weighed tube to pour. Practice hints use the simulation defaults and do not represent chemical formulas or real laboratory instructions.

The existing APK predates these changes.

## Meta Quest 3 controller selection

When running in a headset through OpenXR, aim either Touch controller's ray at a substance jar or a laboratory action button, then press the index trigger to select it. The ray turns green over a selectable object. Release the trigger before selecting again. The scale's + / - buttons use the same controls.

Gaze dwell selection is suspended while either controller is tracked and resumes when neither controller is tracked. Mouse, keyboard, and mobile Cardboard controls remain available in their existing modes.

The controller-enabled Android build is `2_Izvrshna_verzija/VirtualLabQuest3.apk` (built with Unity 6000.3.17f1). The original `VirtualLabAPK.apk` is unchanged. The Android build profile uses Linear color space and IL2CPP for ARM64. In Android OpenXR settings, keep the Meta Quest Touch Plus and Oculus Touch controller profiles enabled. Headset testing is still required: verify head tracking and both controller rays, then test jar selection, scale adjustment, and each experiment action. Holding the trigger should activate only once; moving a controller out of tracking and back while holding the trigger should not activate a target.

## Mobile 3D Box VR mode

The project includes a simple 3D Box/Cardboard-style VR mode:

- split-screen stereo view with left-eye and right-eye cameras
- gyroscope head tracking on mobile devices that support gyro
- gaze-based selection using a small turquoise reticle
- look at an object or button for about 1 second to activate it

On Android/mobile, VR mode starts automatically. On PC, press V to preview it and use the mouse to simulate head movement.

## Assignment coverage

This project satisfies the required topic by including:

- a 3D laboratory environment
- interactive laboratory objects
- work with substances and simple solutions
- measuring, adding, mixing, heating, and audio controls
- visual reactions such as color changes, smoke, bubbles, and flame
- sound reactions through generated audio effects
- observation/result messages
- a mobile 3D Box VR mode with stereo rendering, gyro head tracking, and gaze interaction

## Contributors

Marija Blazheska 221503
Darko Milenkoski 222088
Aleksandar Panovski 
