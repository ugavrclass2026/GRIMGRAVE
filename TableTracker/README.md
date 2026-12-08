# Table tracker

Lets the Watcher play with real pieces on a real table, with bare hands and no controllers. A webcam on a
laptop watches the board, finds the red pieces, and sends their positions to the Watcher's game through
the same VelNet room the game uses. In VR, the war map sits exactly where the real board is, so reaching for
a building means touching a real piece.

## What you need

- The 10 red pieces (1 in wide, 2 in tall).
- A poster board, about 22 × 28 in. Any plain, light, non-shiny surface works.
- `Markers.pdf` printed at 100% / "Actual size" (5 pages: one marker each, and the upgrade platform).
- A webcam on a laptop, with Python 3 (`pip install -r requirements.txt`).

## Set up the board

1. Cut each marker out along its dashed line, keeping the white border.
2. Tape one at each corner of the poster board, named as seen **from the Watcher's seat**:
   marker 0 far-left, 1 far-right, 2 near-right, 3 near-left. Keep them flat, the right way up, and
   square with the board's edges.
3. Measure **centre to centre** (the ticks point at each marker's centre):
   - **width**: near-left to near-right
   - **depth**: near-left to far-left
4. Put the long side left to right. The map is 60 cm across (1 cm on the board = 1 m in the game), and its
   centre is the centre of the four markers. The tracker looks for pieces up to 31 cm from that centre, so
   keep other red things out of that area.
5. Tape the **upgrade platform** page with its cross **36 cm to the right** of the map's centre, level
   with it (not nearer or further from the Watcher). It can hang off the edge of the poster board; it only needs to be flat
   on the table and in the camera's view.

## Mount the camera

The whole board, all four markers and the upgrade platform must be in view. Higher and straighter down is better, but any
steady angle from about 45° up works: the tracker works out the angle from the markers. Without a tripod:

- clip it to the top of a monitor or laptop screen on the far side of the table, tilted down;
- tape it under a shelf, or to a lamp arm or a broom handle clamped to a chair;
- a phone works too, as a webcam (DroidCam, Camo, or Windows Phone Link).

Avoid glare on the board, and don't bump the camera once it's set.

## Run it

```
cd TableTracker
python table_tracker.py --width 52.5 --depth 40 --camera 1
```

Use your measured width and depth in cm. `--camera 0` is usually the laptop's own camera, so try 1 or 2
for a USB webcam. These are remembered, so next time `python table_tracker.py` is enough.

The window shows the camera view, and a top-down panel with the Watcher's seat at the bottom.

- **Board found** (green): all four markers were seen. If one gets covered later, the tracker keeps
  its last position, since the camera doesn't move.
- **White crosses**: the pieces it found, with their positions in cm.
- **Circles**: where the buildings are in the game. Green means the piece is on its building, yellow means
  it's settling, red means the building can't go there, gold means it's on the upgrade platform.
- **Gold ring**: the upgrade platform.
- **Setup**: while the game is waiting for the pieces, a yellow line counts how many are on the map.

Keys: **t** opens the colour sliders, **m** shows what it thinks is red, **d** shows piece coordinates
and the camera height (for troubleshooting), **s** saves the settings,
**q** quits. If skin or a red sleeve gets picked up, raise "saturation min". If pieces in shadow are
missed, lower "brightness min".

## In the game (Watcher)

Physical pieces are played with bare hands: put the controllers down, and the Quest switches to hand
tracking (turn on **Settings > Movement tracking > Hand and body tracking** on the headset first). Your
hands show up as pale bone hands, with a glowing dot on each index fingertip: that dot is what presses
buttons.

- **Buttons**: press them with a fingertip.
- **Ping**: tap the real table (the map) with a fingertip, away from any piece.
- **Settings**: the **Settings** button at the bottom of the "INCOMING" ledger on the left (controllers'
  menu buttons still work too).

### First time

1. Start the tracker first; it joins the game's room by itself.
2. In the Watcher's settings, turn **Physical pieces: On**. This also works offline with the AI Keeper.
3. **Align map to board**. With hands: hold a fingertip still on the centre of the near-left marker until
   it clicks (about a second), then on the near-right one. The map is saved straight away. With
   controllers: touch each marker centre with a controller's tip and pull the trigger, then line up the
   gold rings under the real pieces (left stick slides, right stick turns and raises), trigger to finish,
   grip to cancel. The game remembers this until you use **Recenter table**.

### A match

1. **Setup.** Every match opens on a "Before the first wave" screen for both players: no waves, no gold
   and no clock yet. The Watcher's screen (to the left of the table) lists what's left: table camera
   connected, map lined up, and all 10 pieces standing on the map, spread apart, clear of the chapel in
   the middle and still for a moment. The ruins then appear exactly where the pieces are. Physical pieces
   can be switched on from the screen's **Settings** button.
2. **Start.** Once the Watcher's board is ready, **Start the game** lights up on both screens. Either
   player can press it, and the first wave's countdown begins for both. (Switching physical pieces on
   after the start skips setup: put each piece on its building instead.)
3. **Moving.** Any piece can be picked up and moved, ruins included. Set it down somewhere valid and after
   about half a second its building moves there (a built tower powers up again, like carrying it in VR).
   Set it down somewhere invalid (outside the field, too close to the chapel or another building, on top
   of enemies) and the building turns red and stops working where the piece stands, until you move it back
   to a valid spot.
4. **Building and upgrading.** Set a piece on the upgrade platform to your right. A menu opens above it:
   choose a tower for a ruin, or an upgrade for a built tower. Then set the piece back on the map; the
   Keeper builds it there. Lifting a piece off the platform closes the menu.

Covering a piece with your hand, or lifting it and putting it back, does nothing. The virtual grab is
switched off while physical pieces are on, so the real pieces and the virtual ones can't disagree.

## No markers? Click four corners instead

Any rectangle you can measure works in place of the printed markers: a sheet of paper (27.9 × 21.6 cm
landscape) or a taped-out rectangle on the table. Put it where the centre of the map should be, then run

```
python table_tracker.py --camera 1 --width 27.9 --depth 21.6
```

press **c**, and click its corners in this order, as seen **from the Watcher's seat**: near-left,
near-right, far-right, far-left. The corners are saved, so you can take the paper away afterwards. Don't
move the camera after this; if you do, press **c** and click again. **x** forgets the clicked corners.
Printed markers still take over whenever all four are in view.

For **Align map to board** in VR, touch the rectangle's near-left and near-right corners.

## Testing without the camera

```
python table_tracker.py --image photo.jpg --width 52.5 --depth 40
```

This processes a single photo and writes `photo_tracked.png` showing what it found. `--no-net` runs the
camera without connecting to the server.
