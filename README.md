# Escape the Granny - Sprint 5

Escape the Granny is a two-player VR horror game for Meta Quest, inspired by *Granny* on Roblox. One player is Granny, who hunts. The other is the Prisoner, who has five minutes to find a key hidden somewhere in a dark house and unlock the front door before Granny catches them.

The project is built with **Unity 6.3 LTS (6000.3.23f1)**, URP and the **XR Interaction Toolkit 3.3.2** on OpenXR, with **Photon Fusion 2** for multiplayer. It targets **Meta Quest 3 / Android**.

Find all presentations and documentation here: https://drive.google.com/drive/folders/1F62pOISPDyBI4wjSDYxj0LnaDuqd0bOx?usp=drive_link

## Sprint 5 - Meta Quest Build (APK)

https://drive.google.com/file/d/1qGUtysbh0Gs6zxZ8g0GydzLcXC-QlOgb/view?usp=drive_link

Install it on two headsets with Meta Quest Developer Hub (or `adb install`). Both headsets need a network Photon can reach. Vanderbilt's guest Wi-Fi blocks it, so use a hotspot.

## Game Rules

### Starting a match

1. **Lobby:** both players start inside the house's living room. The match begins once two players have joined.
2. **Claim a role:** the first player to pick **Granny** or **Prisoner** gets it, and that role greys out for the other player.
3. **Briefing:** each player goes through a short slideshow (with videos) that explains their mission and the controls. Granny also picks **one weapon** here and keeps it for the whole match.
4. **Ready:** when both players press READY, the house loads. Granny and the Prisoner start at random safe spots on **different floors**, and the 5:00 timer starts at the top of each player's view.

### How a match ends

| Outcome | Result |
| --- | --- |
| The Prisoner unlocks the front door and walks outside | **Prisoner wins** |
| Granny kills the Prisoner | **Granny wins** |
| The 5:00 timer runs out | **Time's up**: nobody wins |

Both players see a result screen (YOU WON, YOU LOST or TIME'S UP), then both go back to the lobby a few seconds later.

### The Prisoner

- Has **no weapons** and sees the house through a dark, flashlight-style vignette.
- **Find the key.** It's hidden somewhere new each round: in a chest that moves to a random spot, or inside a cabinet or drawer. Granny is not told where it is, and only the Prisoner can pick it up (only Granny can pick up weapons).
- **Hold on to it.** Hold GRIP to carry the key; dropping it makes a noise Granny can hear.
- **Hide** under beds, in lockers and in cabinets: point at a hiding spot until HIDE appears, then press GRIP. While hidden, the Prisoner's body is invisible to Granny and **can't be hurt**.
- **Escape:** grab the front-door padlock with the other hand, bring the key up to it, open the door and walk out.
- **Health:** each hit sprays blood, slows the Prisoner down and shows on a health bar. Enough hits and the Prisoner falls over and dies (see the weapon table below).

### Granny

- Has full lighting, but walks at **0.75×** the Prisoner's speed.
- **Can't leave the house**, even through the open front door, so she can't wait for the Prisoner outside.
- Uses one weapon for the whole match. Every weapon has a **10-second cooldown** after a hit, and there is no aim assist.

| Weapon | How to use it | Hits to kill |
| --- | --- | --- |
| **Knife** | Swing hard | 2 hits |
| **Axe** | Swing hard | 2 hits |
| **Gun** | Aim and pull the TRIGGER. 10 bullets per round | 3 bullets |
| **Bomb** | Pull the pin with the other hand, then throw. Explodes after 2.5 s; a new bomb appears in her hand after the cooldown | 1 bomb if close (within 1.5 m); half damage up to 3 m |

### Sound

- Footsteps, opening doors, drawers and chest lids, dropped items, gunshots and explosions all make **3D sound** that the other player hears.
- Sound is quieter and muffled through walls, closed doors and the floor above. Sounds from the floor below can't be heard.
- Windows and outside doors can't be opened. The front door is the only way out, and only with the key.

### Controls

- **Left stick:** move. **Right stick:** snap-turn (smooth turning made players dizzy).
- **GRIP (side button):** grab and hold things, hide.
- **TRIGGER:** fire the gun and press menu buttons (point the ray at the menu).
- Doors, drawers, the key and weapons are grabbed by hand. Menus use a pointer ray.

## Sprint 5 Progress

- **Success sequence fixed:** walking out of the front door now ends the round as a Prisoner win on **both** headsets, however fast the Prisoner runs out. The Prisoner sees the win screen, Granny sees the loss screen, and both go back to the lobby. Granny can no longer follow the Prisoner outside.
- **Round endings:** every outcome (escape, kill, time's up) shows its own result screen to both players, then returns them to the lobby.
- **Key and chest:** the key chest moves to a random spot each round, and the key is hidden either inside it or in one of several other cabinets and drawers. The keypad lock was removed so the escape is quicker to understand.
- **Combat balance:** the Prisoner has a health bar; knife and axe kill in 2 hits, the gun in 3 bullets (10 per round), and the bomb in 1 close blast. All weapons have a 10-second cooldown. Weapons sit in Granny's palm with physics, and blood shows on every hit.
- **Hiding everywhere:** hiding works in every bed, locker and cabinet (including a new locker in the basement), with the view adjusted for different heights. Colliders were added so players no longer clip through furniture, and lockers were resized so the Prisoner fits and can close the door.
- **Avatars:** the Prisoner has its own model, clothes and hands, plus walking and death animations. Both players' arms follow their controllers, and Granny's material and facing direction are fixed on the network.
- **Spawning:** players start at random, safe spots on different floors (never inside a wall or furniture).
- **Lobby and menu:** the lobby is now inside the house. Invisible walls keep players in the menu area so they can't explore the house before the round. The role briefings are now slideshows with next, back, skip and ready buttons and tutorial videos for each weapon.
- **Atmosphere:** horror ambience plays for the whole round, footsteps have a steady walking pace and carry through walls, and doors were added to the rest of the house.
- **Fixes:** controllers not sending input, the gap at the stairs, who can grab what (Granny can't grab the key, the Prisoner can't grab weapons), and the locker door swing angle.

## Getting Started (developers)

Install Unity 6000.3.23f1 through Unity Hub with **Android Build Support**, then clone the repo and open the project folder.

The build starts in the networked lobby (`Assets/Scenes/Lobby Scene.unity`). Once two players join, both claim their roles in the start menu and then load into the house (`Assets/House_Bishal.unity`). The start menu (`Assets/_Game/Scenes/MainMenu.unity`) can also be opened on its own to test with one headset. **Tools > Escape Granny > Build Main Menu** and **Build House** generate those scenes from code.

For multiplayer testing, run two headsets (or a headset and the Editor). On a Mac, use the XR Device Simulator in the Editor (it is stripped from headset builds automatically).

See [CLAUDE.md](CLAUDE.md) for the full project guide.

## Team

| Team Member | Major(s) | Relevant Skills | Responsibilities |
| --- | --- | --- | --- |
| Divija Katakam | CS | Backend, Software Engineering | GitHub Manager<br>Asset Manager<br> |
| Bishal Panthi | CS | Setting up environment, Modelling near & far interactive objects | Networking |
| Julia Zhang | CS | 3D modeling, Rendering | Asset Manager |
| Isabelle Pham | CS | UI / UX Design<br>Storyboarding<br>Moodboard / Palette | Design Director |
| Yamilet Pineda | CS | 3D-Modeling, Rendering, Programming | Design Director<br>Asset Manager |
