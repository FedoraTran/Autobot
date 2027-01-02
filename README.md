# Mech Front 0.16.0

An offline Windows reconstruction of the mech mode of Crisis Action 4.9.18: five modes against bots, the Dragon Strike mission and the mech hangar. The game code is new C#. Rules, models, textures, effects and sounds come from the original client. It needs no emulator, account or server.

## Changes in 0.16.0

This version redoes what rounds do: how they fly, what they leave on walls and mechs, and how they explode. The rules come from the code of the client, the looks from recordings taken apart picture by picture. Skills are corrected as well.

### Rounds

- Shells of the 90 and 120 mm cannons leave a little above the line of sight and fall, with a trail of white smoke. All other shells fly straight.
- Shells fly exactly to the crosshair, however wide it has opened.
- The howitzer fires a ball of lightning that ends in a blue dome.
- Every round marks the wall or the floor behind its target, up to six marks a shot.
- Your own gun draws no tracers, like the original cockpit. Tracers and marks of other mechs are the option **Bullet Trail** in the pause window, off by default as in the client.

### Hits and blasts

- Three different hits: spikes of fire and smoke on the scene, a blue net of hexagons on armour, a shower of sparks on the bare hull.
- Each family of guns has its own explosion, and each lasts exactly one second.
- Five kinds of muzzle flash, one for each family, with smoke at the muzzle.

### Skills

- Camouflage, flight and shield end at the second press and keep the energy that is left. Camouflage could not be ended before.
- Mines go to the floor under the crosshair, up to 25 metres away. Floating grenades scatter around the mech.
- Mines of your side carry green lamps, like the original. Those of the enemy carry red ones, which the original does not have. Guns, shells and rockets clear enemy mines.
- The click of the buttons for jet, skill and sword is gone.
- While you hold Tab, the mouse wheel moves the score sheet down to the other team.

[Mechanics-0.16.0.md](Logs/Mechanics-0.16.0.md) lists the evidence, the videos and every remaining guess, in Vietnamese.

## Changes in 0.15.0

### Fixed

- The barrels of the three-barrel Gatling turned over in some pictures of the firing clip. All 575 weapon clips were compared with the original pack again, and the sixteen wrong bones are right.
- The two crystal marks rest exactly in their hexagons. The button for the crystal shows only while you stand at the enemy crystal or carry it.

### Rules read from 34 more recorded matches

- A mech captures twelve percent a second: 8.3 seconds for a free point, 16.7 for one the enemy holds. Earlier versions were slower.
- A base in Mech Hunt falls from the first second, by three percent a second for one mech and 5.4 for three. Left alone for five seconds it is whole again.
- Points on the score sheet: 5 for an assist, 30 to the whole team for a round won, 10 to the team and 20 more to the carrier for a crystal, 15 for one that is brought home, 50 for winning with three crystals, and one for every second of capturing.
- Gold and experience meet 31 recorded victories and one loss within one point.

### Medals and result

- Seventeen original medals with their own conditions, each on its own page after the match: kills with a light, medium or heavy mech, revenge, a kill with broken legs, a round without a single enemy percent and more.
- After a match the game returns to the hall first and opens the medals, the result and new items there, like the original.
- A won part opens the original window "Receive Items" with its flash.

### Interface

- 26 original particle effects run in the interface: the marker and the bars of the capture, the bases of the hunt, the crystals, the START button, the shop, the revival and the reward cards. They light up only when the client lights them.
- Buttons, dots, colours and the plate of your own side follow the layout file of the client.

## Changes in 0.14.0

This version follows the program code of the installed client itself. Earlier versions measured many of these rules from recordings.

### Movement and combat

- Walking, slopes, falling, the jet, floating, heat, spread, recoil and the way back of the crosshair use the formulas of the client.
- Mechs have the original size on every map: 5.5 metres high, with eyes at 4.6 metres, 5 for heavy ones.
- A sword hits one enemy, and the part depends on how well it is aimed. Turrets search, lock and fire in the original rhythm.
- The marks for giving and taking a hit, the health bar, the broken parts and the kill badge keep the original times and colours.
- The gates of the start rooms slide open within one second.

### Dragon Strike

- The dragon flies the original tracks and uses its original attacks with their reach, timing and damage.
- Fireball, breath, claws, the fire pillar and the end of the dragon follow two recordings picture by picture. On Normal and Hard it calls living fireballs that walk up to you and explode.
- The film of the dragon runs from its first picture to the original cut and leaves you where you stood. Warning, siren and the five layers of its health bar follow to the tenth of a second.
- Monsters bite, throw, dash and slam after the original tables, and the dead stay on the floor for three seconds.
- Three shops sell the other five mechs of the mission and first-aid kits, at the original prices and in the original window. The repair stations of earlier versions are gone: they were the signs of these shops.
- A run of 25, 55 or 95 kills brings Rage: fifteen seconds of rounds that hit 30 percent harder, with fire around the screen.
- The loan mechs carry no sword, like the original.
- The first loss of a mission is free and over at once. After each of the next three you stand again on your own after ten seconds. From then on you have 15 seconds to come back for revival coins or diamonds, or the mission is lost. During the fight with the dragon you return to the outer pad.
- After the mission the score climbs to a grade from B to SS, the grade gives free reward cards, and a result page shows your records. Damage, kills and time pay the original points.
- Lava Base has its original light again.
- The bar "Invincible Time" is gone in all modes, as in the client since 2023. The five seconds of protection remain.

### Sound

- Every sound keeps the volume of the original tables and was compared with recordings, wave by wave. Steps, shots, hits and blasts of others hang in the space and end at 25 or 30 metres.
- Everybody hears a kill, counted by the run of the pilot who made it. Only the own mech has a sound at its end.
- Capture and hunt open with a call and with music. Team battles and the fight for the crystals have no music, like the original.
- Buttons have their original clicks. Placeholder sounds of earlier versions are gone, and so are engine hum and alarm, which the client never plays.

### Account and interface

- Your account has a real level. Every match earns experience, the bar on the home page grows, and a new level opens the original window. The 130 levels, their badges and their costs come from the tables.
- Bots carry the names, portraits and levels that the client uses for its own offline matches.
- The selection cards, the team row, the countdown and the score table show the original paintings of the mechs. A second-generation mech stands on green, a first-generation one on snow.
- Colours, outlines, shades and gradients of the interface follow the original shaders. Earlier versions were too dark.
- The mech page of the result lists the whole line-up with the experience of the match. Durability has its four original colours.
- **EXP MAGCARD** opens the original window: pick the number of cards, see the new level, switch the mech.
- Finishes follow the original table. Three coatings and two badges raise legs endurance, armour thickness or weapon cooling. Ready-made finishes are used up, the others are mixed from materials and paint cans.
- Dragon Strike has its own score table in the pause window.
- The game has an icon.
- The board after a loss counts your gold, silver and bronze medals. The pause window has its original layout, with **Lens Shift** for a smoother aim.

### Match hall

- **Random Match** draws mode and map with the weights of the original server. You can still pick both yourself.
- The banner for a delivered crystal and the two rings around a charged skill are the original pictures.

## Changes in 0.13.0

- All 80 first-person guns and swords, 44 carried weapons, 13 paints, 8 badges and the cockpits are the original meshes and pictures.
- Every surface of the maps uses its original kind of material. Broken light maps were baked again from the original lamps.
- Damage follows a formula fitted to recorded matches of stock mechs. Occupy, crystals and overtime follow recordings and tables.
- All windows of the hangar follow the originals, and all 1,220 items have a picture.

## Still different from the original

- Not in the installed client, so rebuilt from recordings or from original parts: the shield plate, the auto turret, supply boxes, the hits, shells and blasts of the mech guns, their muzzle flashes, the mech explosion and the fire pillar.
- Four generation II weapon pictures are drawn from the original models. Four badge pictures show the badge itself.
- The server decided a few things that no file shows: what counts as an assist, and the equipment of bots.
- PC additions: keyboard and mouse, free resources, paint materials for EP, the free choice of mode and map, your own mech in Dragon Strike.
- Dragon Strike begins with the landing of the mechs. The part on foot before it belongs to the infantry game.
- The pictures of the medals are no longer on any server. Four are drawn after recordings, the other thirteen are guesses in the same style.
- The buttons **report** and **Vote** only answer that you have no permission, because both need the server.
- There is no online play, chat, friends list or real purchase. Generation III mechs are listed but not playable, as in the client.

## Play

Run `Build/MechFront/MechFront.exe`, or extract the whole `MechFront-Windows-x64.zip` and run `MechFront.exe`. Press **START**, choose a mode, click the map name to change the map, then **START MATCH**.

| Action | Keys |
| --- | --- |
| Move, look, fire | W A S D, mouse, left button |
| Skill | Q or right button, hold the right button for a force shield |
| Jet, sword | Shift, F |
| Take the crystal, drop it | Hold E for a second, press E |
| Mech selection before the start and after a loss | R, 1 to 6, Enter |
| Return at once in Dragon Strike, for coins or diamonds | R |
| Shop and first-aid kit in Dragon Strike | B near a shop, H |
| Score sheet | Hold Tab, turn the wheel for the other team |
| Watch another team mate after a loss | A and D, or the arrow keys |
| Automatic fire, Dragon Strike only | T |
| Skip a countdown or a film | Space |
| Record, settings, back | Esc |

## Modes

| Mode | Maps | Goal |
| --- | --- | --- |
| Mech Occupy | Powerstation, Griffin Mansion | Hold the point to 100 percent. Three rounds of 300 seconds, or one of 600 in Griffin Mansion. |
| Mech Hunt | Command Post, Frontline Post, Repair Center | Destroy the team or its core. Three of five rounds, 130 seconds each. |
| Energy Taken | Griffin Mansion | Bring three crystals home within 480 seconds. |
| Mech Team | All five maps | 30 kills, or the lead after 600 seconds. |
| Dragon Strike | Lava Base | Clear the waves, then bring down Yogda-Soto. |

| Difficulty | Monsters | Dragon HP |
| --- | --- | --- |
| Easy | 44 | 7,020,000 |
| Normal | 56 | 8,100,000 |
| Hard | 68 | 9,450,000 |

## Build

Open the folder in Unity 6000.4.1f1 and choose **Mech Front → Build Windows x64**, or run `MechFront.WindowsBuild.Build` in batch mode. All generated assets are included.

## Checks

The scripts in `Tools/Verification` run in a playing editor through the Unity CLI (`unity command "script eval" --file …`). They need the package `com.unity.pipeline` in a copy of the project.

| Script | What it covers |
| --- | --- |
| GameChecks | Every window and button, the account, every gun, sword, mech, paint and skill, a match in every mode on every map, a loss, the whole mission |
| MechanicsChecks | 126 values of the combat and mode rules, with 32 recorded result pages |
| MotionChecks | Walking, jet, floating, camouflage, heat, spread and recoil against the formulas of the client |
| SoundChecks | What is heard in a round, a team battle, a fight, a loss and with a crystal |
| CrystalChecks | Energy Taken |
| MatchRuns | Eleven complete bot matches |
| SupplyReach, AllDoors, MapChecks | Ways to every box, 932 drives through the gates, reachable ground |
| HangarChecks, WorkshopTest | Upgrades, purchases, parts and the saved profile |

## Import tools

The original files stay outside this folder in `../Tu-lieu`. The importers need Python 3.12 with UnityPy 1.25.4, Pillow and NumPy. They take the archive folder as their first argument:

```powershell
$installed = "../Tu-lieu/DeviceImport/4.9.18/BlueStacks-760"
python Tools/import_mech_pack.py $installed
python Tools/import_stage_looks.py $installed
python Tools/import_gates.py $installed
python Tools/import_mech_rules.py $installed
python Tools/import_arsenal.py $installed
python Tools/import_account.py $installed
python Tools/import_labels.py $installed
python Tools/import_mech_art.py $installed
```

`import_mech_pack.py` reads the mech pack `Armor/0.1.1.1` of 70 MB. `rebake_light.py` exports the scenes for **Mech Front → Bake stage light** and merges the result. `EffectImport.cs` turns the original particle prefabs into assets. `make_medals.py` draws the medals, `make_icon.py PICTURE` the icon of the game. The JSON files in `Logs` name the source of every import.

## Earlier releases

The notes of versions 0.6 to 0.12 are in [Release-0.12.0.txt](Logs/Release-0.12.0.txt).
