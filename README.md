# GRIMGRAVE

A 2-player asymmetric co-op tower defense. Defend the graveyard and work together.

## Links

- **Website:** https://barrettg21.github.io/
- **Video:** https://youtu.be/PlGB_Nt1prA
- **Latest release:** https://github.com/ugavrclass2026/GRIMGRAVE/releases/latest

## The Team

- **Charlie Bragg** - 4th year comp sci major at UGA with a focus in software engineering.
- **Barret Giesbrecht** - 4th year comp sci major at UGA with a minor in business management.

## The Purpose

**GRIMGRAVE** is a 2-player tower defense game where each player plays one of 2 distinct roles. We wanted each role to explore different capabilities and playstyles within the Quest, so both roles play quite differently from one another. The **WATCHER** looks over a map of the graveyard from above, relaying information, strategizing, and planning defenses on a macro scale. The **KEEPER** fights on the ground, having to fight baddies, utilize information from the Watcher, and tackle situations the Watcher is unable to. Both roles need one another to succeed—neither can do much of anything on their own. Overall, we wanted to build a game that took maximum advantage of being multiplayer and required collaboration to thrive.

GRIMGRAVE also features a unique control scheme for the Watcher using physical pieces to represent towers. These pieces provide a tactile feel to picking up and moving towers, and allow a deeper sense of "presence" from the virtual objects. A key goal of this project was to mix real-world elements into gameplay WITHOUT using mixed reality—being both real and virtual at the same time.

## How to Install

GRIMGRAVE can be played on Quest 2 or Quest 3. To install it on either of those devices, download the latest APK release linked above. Connect your headset to your computer using a USB-C cable, and select **Allow USB debugging** inside the headset. Using external software like SideQuest, sideload the APK from your computer onto the headset. On Quest, go to **Library → Unknown Sources → GRIMGRAVE**, or the SideQuest app if SideQuest is installed on your headset.

Multiplayer functionality comes out of the box, and you will automatically be connected to another player when both roles are selected.

> [!NOTE]
> Physical pieces mode currently requires specialized equipment and is not usable in the latest release without it.

## Design Decisions

**Player roles:** It was important that no role could perform their duties on their own. We wanted to make sure that anything a player wanted to accomplish should be much more difficult, if not impossible, to do without working together. For example, to build a tower, the Watcher has to order it and the Keeper has to build it. The Keeper can't get new weapons without the Watcher picking towers that give those weapons. The Watcher can see events on their map, but cannot complete them on their own. Every capability given to one of the roles was very purposely designed to be incomplete—thus, cooperation was not just optional, it was optimal.

**Physical piece mode:** The primary intention behind physical piece mode was to change the way players interacted with and thought about their role. The repositioning of towers is one of the most important things the Watcher can do, and so adding a more tactile feel to this action helped immensely in making players think more about how they performed that action. Additionally, GRIMGRAVE at its core is a multitasking game—it's about managing and acting on multiple things at once. Requiring players to be more physical with their towers made gameplay more naturally chaotic, and thus the multitasking challenge more interesting.

**Keeper controls:** When deciding the Keeper's method of movement, it was crucial to make sure that movement could be limited in some manner. Part of the challenge of playing Keeper is the inability to be in two places at once, and the need to choose between multiple objectives. Allowing the Keeper to move too quickly would ruin this challenge. Thus, we settled on teleportation as the movement method—not only for its comfort factor, but also because we could easily limit how fast the Keeper can move around using the teleport by adding a cooldown on it. This also meant we could include ways to buff this cooldown, which created the opportunity for interesting towers that allow the Keeper to move faster.

**Enemies and towers:** The choices of what towers to make and what enemies to make were made hand in hand. We wanted every tower to be potentially useful, but also to have different strengths and weaknesses. Thus, we designed enemies to have strengths and weaknesses as well, so that different towers could be useful for different situations. Armor was designed as a mechanic to encourage the use of fire. Spiders were added as a way to encourage group damage. Giga Shamblers encourage high single-target damage. Every design choice made for the enemies was reflected back on the design choices made for the towers. Overall, I am very happy with the depth created by the towers and enemies, and I think we did a good job giving each of them a distinct purpose.

## AI Use

### What

We used Claude AI's Pro plan connected to the built-in Unity CLI that allowed it to directly build and test scenes. We issued commands through Claude's desktop application. We used Opus 5.5.

### When & How

Opus was employed for large-scale functionality building and bug fixing. Roughly 3 dozen prompts were used total, and prompts were always specific and cohesive on exactly what was to be changed. We wanted to avoid constant small, one-change prompts, so we would take time cataloguing all the changes and fixes we desired in the game, would draft a detailed set of desires, and would then edit that draft into a precise and comprehensive prompt. The largest of these drafts was for the initial build, which was a long multi-page document detailing precisely what the game was, what it should look like, and how its mechanics should function. Balance and visual polish were primarily done by hand. The shots used in the game's trailer video were gathered by the AI using an internal Unity script.

### Example Prompts

> The visuals for this game should follow a general gothic aesthetic, taking place in a victorian style graveyard. Assets may be built with basic shapes, animations, online assets and textures, and shaders. The game should have a cohesive, well put together, and visually appealing visual identity. For audio, sounds may be created via code, and sounds should be placed tactfully and intentionally to add to the aesthetic.

> I need to make a short 30-60 second trailer for this game. I need you to capture footage for me. Make pre-determined scripts to simulate specific actions and occurrences happening in the game. These scripts would be just for creating good shots for the trailer and would be removed later. The shots should be cinematic, kinetic, well composed and put together, and overall capture the game in visually enticing ways. The shots should also, however, capture various instances of gameplay to give a good idea of what goes on in the game.

> Make the following fixes and changes:
>
> - There seems to be a bug preventing either player from using the menu that pops up on a game over. The commander can highlight over the buttons but not select them, and the trooper can't interact with it at all.
> - Make is so the settings for calibrating the table are saved and stay constant on exiting to the menu or reloading the game. This way, the setup only needs to be done once.
> - Add instructions. On the start of a new game, add a set of screens that explain the basic essentials of playing for the player's given role. Don't display all the info at once, if multiple screens are needed have an button to move forward or back through the instructions. When both players have closed their instructions, the option to start the game becomes available (the game should still wait so the commander can set up) Make sure the instructions are simple, clear, and intuitive. Don't do walls of text. Make sure the screens are made properly and don't have any overlap or interaction issues.
> - Add a very brief description that shows the function for each tower in tower select menu.
> - Make it so the first flag does not appear until after the game actually start. The commander should not see the incoming wave during the setup phase.
