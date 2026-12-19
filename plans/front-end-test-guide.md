# Ground front end: test guide

The game now opens as a Ground racing game. Atmospheric, Orbital and Anti-Grav are hidden from players, but their code is unchanged, and the smoke tests still run them through the old hub.

## Main menu
- The left column lists the modes: **Career, Quick Race, Time Trial, Free Roam, Garage, Options, Quit**. The right panel shows the highlighted mode's page as a live preview.
- **Cross / Enter** moves into the page. **Circle / Esc** comes back. **Left / Right** changes a value on the selected row.
- **Career**: the Ground championship. Enter or resume a round, pick the sponsor, review round offers and set the season length.
- **Quick Race**: Start race, Circuit, Laps, Vehicle (car or motorcycle), Car, AI pace and Sky (dome circuits only). The right side shows the circuit, your vehicle, the AI pace and your personal best.
- **Time Trial**: the same setup without AI pace.
- **Free Roam**: Drive Vesper Dome, with the vehicle and car.
- **Garage**: Drive (car or motorcycle), every Ground car (Select, Buy or the level it needs), and your racing Name, Number and Colour.
- **Options** opens the settings screen. **Options / F1** opens it from anywhere in the menu.
- When you come back from a race, the menu returns to the page you launched from.

## Pause menu (Options / F1 during a race)
- **Resume, Restart race, Free look, Settings, Controls, Dev tools, Quit to main menu.**
- **Settings**: Display, Anti-aliasing, Scanlines, Master volume, Stability assist, Trigger resistance, Controller rumble, Delete saved game. Delete needs a second press: the row shows PRESS AGAIN, and moving off the row cancels it.
- **Field of view** (50 to 80 degrees, default 60) and **Speed widening** (Off, Low, Standard, High; default Standard, which adds 12 degrees at top speed). The old camera widened from 68 to 102 degrees at speed, and that stretched cars and the track at the bottom and edges of the screen. The view is now 60 widening to 72.
- **Anti-aliasing**: Off, MSAA 2x, MSAA 4x, MSAA 8x (the default, the same as before), FXAA, SMAA, TAA. It applies immediately. TAA can ghost on fast cars.
- **Controls**: a reference card for controller and keyboard.
- **Dev tools**: Handling preset, Gravity, Telemetry overlay, Live profile editor, Car handling tuning, Motorcycle handling tuning, Export all tunings and Proving ground. The two tuning rows open the old slider panel with only the Car and Motorcycle tabs. Circle brings you back.

## Free look
- Pause, then choose **Free look**. The race stays frozen while you fly a separate camera. The HUD hides.
- Controller: left stick moves, right stick looks, R2 / L2 go up and down, R1 is fast, L1 is slow, the D-pad changes speed, Cross resets the view, Triangle hides the help bar, Circle goes back to the pause menu.
- Keyboard: WASD moves, the mouse looks, E / Q go up and down, Shift is fast, Ctrl is slow, the mouse wheel changes speed, R resets, H hides help, Esc goes back.
- The help bar shows the camera position, which helps when you report an asset problem.

## Things to check
1. Boot. You should see only Ground modes, and the profile card at the top right.
2. Start a Time Trial, pause, try Free look around the car and the trackside kit, then Circle back and Resume.
3. Cycle the anti-aliasing modes in Settings while paused on a dome track and compare the edges.
4. Quit to the main menu and confirm you land back on Time Trial.
5. Run a Career round and confirm the standings update.

Automated check: `-front-end-smoke` covers the menu, pause, free look, dev tools, the delete confirmation and every anti-aliasing mode.
