# Project Description

You are creating a playable prototype of a horror game in Unity.

The project replicates the core concept of the game Mimesis. The goal is to recreate the key gameplay idea and core mechanics to obtain a working prototype.

The game is a first-person cooperative horror experience built around paranoia and distrust between players.

During a game session, there is a group of characters that look and behave like normal players. However, one of them is a hostile entity.

This entity is capable of imitating human behavior: movement, pauses, direction changes, reactions, simple actions, and attempts to appear natural.

The danger lies not in direct confrontation, but in the fact that the player cannot be certain who they are facing: a human or an imitation.

The game provides no explicit hints or UI indicators. Tension is created through observation of behavior, doubt, misinterpretation of other characters’ actions, and sudden moments of revelation.

# Stage 1. Base Project Architecture

At the first stage, you need to establish the base architecture of the project and prepare the foundation for further development.

## Architectural Approach

Use Behaviour Inject as the architectural foundation and divide the application into three contexts:

- **ApplicationContext** — global application context, lives throughout the entire session and is not destroyed when switching scenes. Contains core services and configuration.

- **MenuContext** — menu context, active only in menu scenes.

- **GameContext** — gameplay context, active during gameplay.

Contexts must be isolated from each other and initialized in their respective scenes.

## Scenes

Create the following scenes:

1. **Preloader**
   - Technical startup scene.
   - Initializes ApplicationContext.
   - Handles initial loading and transition to Menu.

2. **Menu**
   - Main menu scene.
   - Uses MenuContext.

3. **Game**
   - Core technical gameplay scene.
   - Uses GameContext.
   - Contains only system objects and logic, without map geometry.

The **Map1** scene already exists and is prepared in advance. It contains the game environment and colliders and should only be loaded during gameplay.

## Scene and Map Loading

Implement a scene and map loading service with the following requirements:

- The service must be located in ApplicationContext.
- Game is loaded as the main gameplay scene.
- Maps are loaded as additive scenes on top of the Game scene.
- It must be possible to:
  - load the Menu scene;
  - load the Game scene;
  - load a map by name;
  - unload the current map;
  - safely switch maps during gameplay.

At this stage, no gameplay implementation is required. The goal is a correctly functioning architecture, contexts, and scene loading system.

# Stage 2. Preloader, Menu, and Basic UI

At the second stage, you need to implement the initial user interface and connect it to the scene loading system.

## Preloader

When launching the **Preloader** scene:

- A simple loading screen must be displayed.
- The loading screen may include a progress indicator or animated loader.
- The **Menu** scene is loaded in the background.
- After loading is complete, an automatic transition to Menu occurs.

Preloader is a technical scene and contains no gameplay logic.

## Menu

In the **Menu** scene, create a simple main menu:

- Background image.
  - Generated images are allowed.
- Buttons:
  - **Start Game**
  - **Join Game**
  - **Exit**

Button behavior:

- **Start Game** — creates a game room as host, initiates transition to gameplay mode, loads the Game scene and then loads **Map1**.
- **Join Game** — opens a room code input window.
- **Exit** — closes the application.

## Room Code Join Window

When selecting **Join Game**:

- A separate UI window opens.
- The window contains an input field for the room code.
- After entering the code, an attempt is made to connect to the corresponding game room via Photon Fusion 2.

The room code is used for manual player connection and is shared by the host outside the game.

## UI and Interface Architecture

All UI must be implemented using **UI Elements (UI Toolkit)**.

UI architecture requirements:

- Follow UI Toolkit best practices.
- Do not use legacy uGUI.
- Separate view and logic.

## Window and Screen Manager

Implement a basic window/screen manager immediately:

- The manager is responsible for:
  - showing and hiding screens;
  - switching between screens;
  - managing UI lifecycle.
- The manager architecture must be universal and reusable:
  - in the Menu scene;
  - in the Game scene.

At this stage, complex navigation or animations are not required. The main goal is a working Preloader, main menu, and a base UI architecture that will be reused later.

# Stage 3. Character Controller and Network Foundation

At the third stage, you need to implement a basic first-person character controller with future networked gameplay in mind.

The game is cooperative and supports up to **4 players**, using **Photon Fusion 2**, so the code architecture must be network-oriented from the start.

## General Requirements

- Use Photon Fusion 2 as the networking foundation.
- The controller code must be designed as networked from the beginning:
  - separation of local and network input;
  - correct behavior in host and client modes;
  - no hard dependency on single-player gameplay.

## Player Controller

Implement a first-person character controller with the following features:

- First-person view.
- The local player has no visible body.
- The camera is attached to the character.
- Basic movement (walking).

## Other Players Representation

For remote players:

- Third-person view is used.
- The character has a visible body.
- A pre-prepared third-person character prefab is used.
- Prefab path:
  - Resource/Character
- The character prefab has an Animator Controller with a Locomotion system, parameters Vertical (from -1 to 1) forward/backward and Horizontal (from -1 to 1) left/right.

The architecture must allow easy separation between local and remote character representation.

## Player Spawn System

Implement a player spawn system:

- Predefined spawn points are used in **Map1**.
- Spawn points define starting player positions.
- The spawn system must work in networked mode using Photon Fusion 2.
- Each connected player must correctly receive a spawn position.
- The architecture must allow future expansion (for example, different spawn types).

## Pause Menu and Room Code

During a gameplay session:

- Pressing **Esc** opens the pause menu.
- The pause menu is implemented using UI Toolkit.
- The host sees the current room code in the pause menu.
- The room code is intended to be shared with other players for joining.

At this stage, combat logic, object interaction, or animations are not required. The goal is a working networked first-person controller, proper networked player spawning, and a basic room code connection system.

# Stage 4. Loot and Inventory System

At the fourth stage, you need to implement a loot system, inventory, and their network synchronization.

## General Concept

The game contains items (loot) that players can find on the map, pick up, store in their inventory, and drop back into the world.

The system must work correctly in networked mode and be synchronized across all clients.

## Loot Spawning

- Loot spawns **randomly** on the map.
- Predefined loot spawn points are placed on **Map1**.
- At game start:
  - a random set of items is selected;
  - items are distributed among spawn points.
- Loot spawning must be **synchronized across all clients** via Photon Fusion 2.

## Item Pickup

- The player can pick up an item while near it.
- Pickup key: **E**.
- The picked-up item is removed from the world and placed into the player inventory.
- Item pickup must be properly synchronized across all clients.

## Inventory

- The player has an inventory of **4 slots**.
- The inventory is displayed at the bottom of the screen (HUD).
- The player can carry no more than **4 items** at a time.

### Inventory Controls

- Switch active slot:
  - mouse wheel;
  - keys **1, 2, 3, 4**.
- The active slot is visually highlighted in the HUD.

## Item Dropping

- Drop item key: **G**.
- The item from the active slot is dropped.
- When dropped:
  - the item appears in front of the player;
  - a small forward force is applied;
  - the item has a **Rigidbody**.
- Dropped items:
  - are synchronized across all clients (position, rotation);
  - can be picked up by any player.

## Item Data

Each item type must use a **Scriptable Object** containing:

- item name;
- item value (in dollars);
- reference to a sprite for HUD display.

## Value Display

- When hovering over an item in the world:
  - its name and value are displayed in the UI.

At this stage, economy, shops, or item usage are not required. The goal is a fully working loot and inventory system with correct network synchronization.

# Stage 5. NPC “Mimesis” as Pseudo-Players

At this stage, you need to implement NPCs of type “Mimesis” that must be as indistinguishable from real players as possible in behavior and capabilities.

NPCs are not a separate entity type. They use the same gameplay systems as players and differ only in their decision-making source.

## General Architecture

- Players and NPCs must use a **shared character architecture**:
  - unified movement controller;
  - unified inventory;
  - unified item pickup and drop systems;
  - unified world representation.
- The difference between player and NPC lies only in the control source:
  - player uses keyboard and mouse input;
  - NPC uses behavioral logic.

The architecture must allow easy addition of new control sources without logic duplication.

## NPC Spawning

- NPCs use **separate spawn points**, not overlapping with player spawns.
- NPCs must appear **unnoticed by players**:
  - outside of view;
  - behind obstacles;
  - or at moments when players cannot visually detect NPC appearance.

The number of NPCs is defined by game logic and may be less than or equal to the number of players.

## Navigation

- NPCs use a **baked NavMesh** for map navigation.
- Movement must appear natural:
  - stops;
  - turns;
  - pauses;
  - direction changes.

## Learning from Player Behavior

NPCs must observe real player actions and gradually form behavioral patterns.

Example observed data:

- movement speed and style;
- stop frequency;
- camera rotations;
- movement routes;
- item interactions;
- inventory slot switching;
- item pickup and dropping.

The collected data is used to generate NPC behavior.

## Behavior Imitation

NPCs should attempt to replicate player behavior:

- move along similar routes;
- pause movement;
- change direction and speed;
- pick up and drop items;
- appear as a “normal player”, not as an AI.

Behavior should not be a perfect copy. Small mistakes and inaccuracies are allowed to make behavior more believable.

## Stage Goal

The goal is to create NPCs that cannot be distinguished from real players by behavior at first glance.

The player must have no reliable way to determine whether they are facing another player or an NPC “Mimesis”.

At this stage, aggression, attacks, or killing are not required. The focus is solely on behavioral mimicry.

# Stage 6. Voice Chat

At this stage, you need to implement voice chat between players.

## Voice System

- **Photon Voice 2** is used for voice chat.
- Voice chat is activated automatically when joining a game room.
- Players do not need to press any buttons to activate the microphone.
- Voice chat **cannot be disabled**.

## Spatial Audio

- Each player’s voice is attached to their character in the world.
- The sound must be **3D audio**, originating from the character’s position.
- Voice volume and panning depend on distance and relative position to the listener.

The goal of this stage is to create the feeling of live voice communication between players within the game world.

# Stage 7. NPC “Mimesis” Voice Mimicry

This is the key stage of the project.

At this stage, NPCs must learn to reproduce real players’ voices in such a way that players cannot reliably determine whether a human or an NPC is speaking.

## Player Voice Recording

- The game host records the voice of **all players**, including the host.
- Recording happens automatically during gameplay.
- Only raw voice data is recorded, without semantic filtering.

## Phrase Segmentation

- Recorded voice is split into individual phrases.
- Phrase segmentation is based on **speech pauses**.
- Each phrase is an independent audio fragment.

## Context and Phrase Triggers

For each recorded phrase, the context of its utterance must be stored.

Context may include:

- player position in the world;
- view direction;
- object or character the player was looking at;
- current player action;
- player state (moving, idle, interacting).

Based on this data, a **phrase playback trigger** is formed.

## NPC Phrase Playback

NPC “Mimesis” must:

- track their current state and surroundings;
- compare them with stored phrase triggers;
- play suitable phrases when conditions match.

Examples:

- If a player picked up an item at a specific location and said a phrase, an NPC, being in a similar location and performing a similar action, plays that phrase.
- If a player looked at another character and said a phrase, an NPC plays it when approaching a player and looking at them.

## Constraints and Believability

- Phrases must not be played too frequently.
- Inexact condition matching is allowed.
- Small delays before playback are allowed.

## Stage Goal

Create a voice mimicry system where NPCs use real player voices in appropriate contexts, creating a full illusion of a live human presence.

The player must not be confident that they are hearing an NPC rather than another player.

# Final Stage. Combat, Death, and Spectator Mode

This stage completes the project and unifies all previously implemented systems into a complete gameplay session.

## Health System

- Each player has a health system.
- NPC “Mimesis” also have a health system.
- Health values may be the same for players and NPCs.
- The health system must be synchronized in networked mode.

## Attacks

- Players can attack other players and NPCs.
- Attack type: **melee**.
- Attacks work only at close range.
- Hit detection and damage must be properly synchronized across all clients.

## NPC “Mimesis” Attack Behavior

- NPCs do not attack players immediately.
- Conditions must be met to start an attack:
  - the player is close to the NPC;
  - the player remains close for a **prolonged time**.

After conditions are met:

- NPC enters attack state;
- begins pursuing the player;
- attempts to deal damage until the player dies.

If the player escapes, pursuit may be stopped.

## Player Death

- When health reaches zero, the player is considered dead.
- The character model remains in the world, lying dead on the floor.
- Player control is disabled.

## Spectator Mode

After death, the player enters spectator mode:

- The camera switches to observing living players.
- Observation is in **third-person view**.
- An orbital camera is used around the selected player.
- The spectator can switch between living players.

## Voice Chat in Spectator Mode

- The dead player’s voice transmission is disabled.
- The spectator **cannot speak** in voice chat.
- The spectator **can hear** other players.

## Game Session End

At this stage, restart, victory, or defeat conditions are not required.

The goal is to complete the gameplay loop by adding threat, consequences for mistakes, and a full horror experience.
