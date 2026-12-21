# Feature log

One row per feature, oldest first.
Details, numbers and known gaps are in `plan.md`.

| Date | Feature | What was built | Where |
|---|---|---|---|
| 2026-12-16 | Core prototype | Move, jump, fly, boost dash with a boost gauge; rifle, two swords, lock-on, knockdown; armor, destruction and respawn. | `8ef9c85`, PR #1 |
| 2026-12-16 | Bot, city map, HUD | A bot opponent, the Neon City map built from boxes, practice dummies and the HUD. | `8ef9c85`, PR #1 |
| 2026-12-16 | Sniper and bazooka | Weapon slots 4 and 5, each gun with its own stats and magazine; hits splash to targets within 1 m and end in an explosion. | `8ef9c85`, PR #1 |
| 2026-12-17 | Mech types | Assault, Shooter and Support with a counter triangle, per-type stats and gear, the jammer gun, F1-F3 to switch. | `82b00c6`, `83e7740`, PR #1 |
| 2026-12-17 | Tab lock | Tab locks the nearest target and holds the camera on it; Q frees the aim. | `83e7740`, PR #1 |
| 2026-12-17 | Special moves (SP) | A gauge charged by damage dealt and taken, one special move per type, used by the bot too. | `83e7740`, PR #1 |
| 2026-12-17 | Lobby | A hangar scene to pick type, skin, five weapons and special move; the choice is saved and carried into battle. | `a1b6962`, PR #2 |
| 2026-12-18 | Melee dash | A sword attack locks the target under the aim and dashes to it (1.5 s by default, set per type); with no target it swings in place. | `bf49942`, PR #3 |
| 2026-12-18 | Hold-to-lock | Holding right click locks the target nearest the crosshair, or nearest the mech if none is on screen. | `bf49942`, PR #3 |
| 2026-12-18 | Knockdown cover | A downed mech gets up after 2.5 s and is invincible for 3 s from the fall. | `bf49942`, PR #3 |
| 2026-12-18 | Special items | One item slot, picked in the lobby: Stealth, Flashbang or Regenerator (heals 50%), each with a carry limit and cooldown. | `bf49942`, PR #3 |
| 2026-12-18 | Face the aim | The player's mech always faces the crosshair and strafes without turning. | `bf49942`, PR #3 |
| 2026-12-18 | Damage numbers | Each hit shows the armor lost as a floating number, coloured by type advantage. | `bf49942`, PR #3 |
| 2026-12-18 | Mech model | A rigged, skinned SD mech generated in Blender by `Art/Mech/build_mech.py`, replacing the cube mech. | `66cd08c`, PR #3 |
| 2026-12-18 | Four bodies | Standard, Nocturne (bat knight), Seraph (winged) and Reaper, picked in the lobby; looks only. | `66cd08c`, PR #3 |
| 2026-12-19 | Team fight | Up to 3v3 with bots, a TEAMS page in the lobby to fill seats, team score and ally tags. | `3926e43`, PR #4 |
| 2026-12-19 | Desert map | Dune Sea: rolling dunes, mesas, a ruined colonnade and boulders, picked on the TEAMS page. | `3926e43`, PR #4 |
| 2026-12-19 | Modelled weapons | Guns, sword hilts and type gear are part of the Blender model instead of cubes. | `3926e43`, PR #4 |
| 2026-12-19 | Sound and music | 19 combat sounds synthesized by `Art/Mech/build_audio.py`, plus battle and lobby music. | `3926e43`, PR #4 |
| 2026-12-19 | Web build | A `Mech > Build Web Player` menu item and pointer-lock support for browsers; steps are in `README.md`. | `98cf5d9`, PR #6 |
| 2026-12-19 | Main menu | A first scene with PLAY, SETTINGS and QUIT; the lobby has a way back to it. | `eb66c26`, PR #6 |
| 2026-12-19 | Settings | Graphics (quality, full screen, resolution, vsync), audio (three volumes) and controls (sensitivity, invert, 18 rebindable keys). | `eb66c26`, PR #6 |
| 2026-12-19 | Pause | Esc or gamepad Start stops the fight and offers resume, settings, lobby and main menu. | `eb66c26`, PR #6 |
| 2026-12-19 | Match end | First to the score limit or the lead on time wins; Quick, Standard and Long lengths; a result screen with play again. | `eb66c26`, PR #6 |
| 2026-12-19 | Chinese language | English and Simplified Chinese for every screen, switched by a button in the settings and saved; Noto Sans SC as the fallback font. | `e69a17b`, PR #7 |
| 2026-12-19 | Battle feedback HUD | The controls legend leaves after 10 s (hold H, or see the pause screen); arrows to enemies out of view and bars for where hits come from; a hit cross, a kill line and a kill feed; an ally roster; a respawn screen with the killer and the type to come back as; warnings beside the aim point. | `d9e90d0` |
| 2026-12-19 | Hangar stat bars and type triangle | Bars compare the picked type or weapon with the best in the game; a triangle lights the picked type, the one it beats and the one that beats it. | `d9e90d0` |
| 2026-12-19 | Sword held and swung by the body | The beam grows out of a hilt gripped in the fist; three cuts (down from the right shoulder, a rising backhand, an overhead chop) made by chest, shoulder, elbow and wrist, each starting where the last ended; a streak behind the blade; a cut that lands sticks for a moment; the melee special spins the whole mech. | `d9e90d0` |
| 2026-12-20 | Hangar main screen | The main screen is the mech in a hangar bay: bay doors part, a lift brings the mech up through the deck, and three gantries pull away, once per run and skippable. Store tabs along the top (placeholders), hangar pages along the bottom, and on the left the mech's card, three daily missions that count real battles and pay credits, and PLAY, which goes straight to the teams. Dragging turns the mech all the way round. | `MechHomeBuilder.cs`, `MechHangarIntro.cs`, `MechMenu.cs`, `MechMissions.cs`, `MechMissionTracker.cs`; not committed yet |
| 2026-12-20 | Lock only on request | The pilot's mech tracks and locks nothing by itself: a lock needs the auto lock button held for 0.3 s, or the lock button. Bots still pick targets up themselves. | `MechTargeting.cs`, `MechInput.cs`; not committed yet |
| 2026-12-20 | Weapon names on screen | The battle HUD names the weapon in use beside its ammo, and the main screen's mech card names the weapon in the mech's hand. | `MechHud.cs`, `MechMenu.cs`; not committed yet |

## Verification

- 128 PlayMode tests pass, run from the command line on a copy of the project.
- A macOS build compiles but has not been launched.
- Nobody has play-tested the game or listened to the audio; all gameplay numbers are first estimates.
