# Crypto Heist: Cops vs Robbers (Unity)

A third-person 6v6 online team shooter where the whole economy runs on **SpectreCoin (SPC)**, a
simulated in-game cryptocurrency. Skim wallets with the hacking device, build and defend a mining
base, raid everyone else's, and finish the match with the most SPC.

The city is laid out by code at runtime from real assets:

- **Everything except the cars** is modelled in Blender for this game (`ArtSource/`): eight
  building types dressed with shop signs, awnings, fire escapes, billboards and graffiti; three
  kinds of store; the stylized cop and robber; eleven weapons; trees, clouds, street furniture,
  ATM, mining rig, GPU and turret. Surfaces use generated brick, plaster, concrete, asphalt,
  paving, wood, metal and grass textures.
- **Cars** are low-poly models by Quaternius (CC0), re-exported with smooth shading.
- **Characters** are built from separate body parts and animated by code (`CharacterModel.cs`),
  so there is no animation import to go wrong.

Sound effects and the UI are generated. There are no prefabs or scenes to set up.

> SPC is play money inside the game. No real cryptocurrency, wallet or network is involved.

## Run it

1. Install **Unity 2022.3 LTS** (or newer; Unity Hub will offer to upgrade the project) with the built-in render pipeline.
2. In Unity Hub: **Add > Add project from disk** and pick this `CryptoHeist` folder.
3. On first open an editor script creates `Assets/Scenes/Game.unity` and adds it to the build settings
   (menu: **Crypto Heist > Create + Open Game Scene** to do it by hand).
4. Press **Play**. The game boots in any scene, including an empty one.

The project uses the legacy Input Manager (`Input.GetKey`). If you move it into a project that only
enables the new Input System, set *Player > Active Input Handling* to **Both**.

## Better graphics

The bundled art is free low-poly. For a realistic look follow `docs/REALISTIC.md`: switch to URP,
add an `Environment` object with your own camera, sun and post-processing, and drop realistic models
into `Assets/Resources/Custom`. The game uses whatever it finds there, no code changes needed.

## Multiplayer

- **Host:** type a name and pick *Play as Cop* or *Play as Robber*. Every match listens on
  **TCP port 7777**; your LAN IP is shown at the top-left of the HUD. Allow the game through the
  firewall when your OS asks.
- **Join:** type the host's IP on the menu, pick a team and press *Join game*. You take over one of
  the 12 slots from a bot, at any point in the match. When you leave, a bot takes the slot back.
- **Over the internet:** the host forwards TCP 7777 on their router, or everyone joins the same
  virtual LAN (Tailscale, ZeroTier, Hamachi) and uses that IP.
- **Testing alone:** make a build (*File > Build And Run*), host in the build, press Play in the
  editor and join `127.0.0.1`.
- Up to 12 players (6v6). Bots fill whatever is empty, so it also plays as single player.

The host runs the simulation (bots, economy, raids, damage). Clients move their own character
locally and send everything else as commands, so there is no cheat protection: play with friends.

## Controls

| Key | Action |
| --- | --- |
| WASD / Shift / Space | Move / sprint / jump |
| Mouse, LMB, RMB | Aim, fire, zoom |
| R, 1-9, wheel | Reload, switch weapon |
| **Q** | Pull out the **hacking device** (hold LMB near a target to use it) |
| E | Interact, drive, collect from rigs, arrest a tased robber (cops) |
| **G** | **Build mode**: LMB place, wheel or R next piece, RMB exit |
| H | Medkit |
| B | Shop (also at Arms Dealer kiosks around the map) |
| L | Blockchain explorer |
| Tab / Esc | Scoreboard / menu |

## Features

- **Hacking device** - a held tool. Get within 10 m of an enemy player, hold the trigger for about
  three seconds while keeping them in sight, and you skim **25% of their wallet** (up to 40% with
  Skimmer firmware), jam their guns and mark them on the map. The victim gets a warning and can run,
  break line of sight or shoot back. The same tool drains enemy mining rigs, pops base door locks,
  flips turrets, bricks cars, jackpots ATMs and cracks the vault door. A Firewall blocks it.
- **Mining bases, Rust style** - buy a rig kit and GPUs, place the rig, slot up to six GPUs into it
  and it mines SPC around the clock into its own wallet. Teammates collect it; enemies can drain it
  with the hacking device, rip the GPUs out, or blow it up.
- **Base protection** - wood walls, metal walls (bullets barely scratch them), team-locked doors
  that only open for your side, roofs, ramps, stackable 3 m storeys, and auto-turrets.
- **Raiding** - C4 charges and the RPG do heavy structure damage; a hacked door lock stands open for
  25 seconds; hacked turrets switch sides.
- **Weapons** - pistol, revolver, SMG, shotgun, assault rifle, LMG, sniper, RPG, taser (cops), C4.
  Four rarity tiers. Buy them in the shop with **B** or at the orange Arms Dealer kiosks.
- **Crypto economy** - personal wallets, a live SPC/USD price with news shocks, a shop priced in USD
  but paid in SPC, and a SHA-256 hash-linked ledger of every payment and theft (press L).
- **Stores to rob** - Mini-Marts, pawn shops and jewelry stores you walk into. Hold E at the
  register for a payout; the alarm rings, you gain wanted stars and the cops get the location.
  Cops can secure a store while its alarm is going. Bots do both.
- **Vault heist raid (robbers)** - hack the bank's vault door, grab cold wallets and run them to the
  hideout while alarms, turrets and cops close in.
- **Hideout raid (cops)** - robber crimes build a warrant; at 100% the cops storm the hideout,
  seize its rigs and hack the stash server for 15% of the robbers' score.
- **Cops vs robbers rules** - wanted stars, tasers, arrests with jail time and asset seizure, bounties.
- **Also** - drivable cars, supply drops, shields, medkits, a minimap, and bots that fight, hack,
  run heists and spend their own SPC.

## Project layout

```
Assets/Scripts/Core     GameManager + bootstrap, asset loader (Kit), material library (Mats), model builders, audio
Assets/Scripts/Net      TCP transport, protocol, replication, player commands
Assets/Scripts/World    City generator, pathfinding, raids, vehicles, interactables, base building
Assets/Scripts/Actors   Actor, player controller, bot AI, weapons, character model + rig driver
Assets/Scripts/Crypto   Economy, market simulation, ledger, shop
Assets/Scripts/UI       HUD, menus, shop, explorer (IMGUI)
Assets/Resources        Models (Blender-made + Quaternius CC0), textures, two small unlit shaders
ArtSource               Blender and texture scripts that build the models
Assets/Editor           First-run scene setup
```

## Known limits

- The art has been checked in Blender renders, not inside Unity. Expect to fix import details on
  first open: if surfaces look oddly lit or graffiti shows a solid box, run
  **Crypto Heist > Fix Texture Import Settings**.
- The vault, police station and hideout are textured but still simple walled boxes.
- Characters hold their poses stiffly; the weapon-holding animation is basic.
- Networking is direct-connect TCP with no matchmaking, relay, lag compensation or anti-cheat.
- Bots do not build bases, drive cars or path around player-built walls (they shoot through them
  when stuck).
- Balance numbers are first-pass values; tune them in `Weapons.cs`, `Economy.cs`, `Base.cs`,
  `Raids.cs` and `BotController.cs`.

## Credits

Character, vehicle, weapon, building and street models by [Quaternius](https://quaternius.com),
released under CC0 1.0. See `Assets/Resources/Quaternius/README.md` for the list and what was changed.
