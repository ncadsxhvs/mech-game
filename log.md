# Feature log

One row per feature, oldest first.
Details, numbers and known gaps are in `plan.md`.

| Date | Feature | What was built | Where |
|---|---|---|---|
| 2026-12-16 | Bot, city map, HUD | A bot opponent, the Neon City map built from boxes, practice dummies and the HUD. | `8ef9c85`, PR #1 |
| 2026-12-16 | Core prototype | Move, jump, fly, boost dash with a boost gauge; rifle, two swords, lock-on, knockdown; armor, destruction and respawn. | `8ef9c85`, PR #1 |
| 2026-12-16 | Sniper and bazooka | Weapon slots 4 and 5, each gun with its own stats and magazine; hits splash to targets within 1 m and end in an explosion. | `8ef9c85`, PR #1 |
| 2026-12-17 | Lobby | A hangar scene to pick type, skin, five weapons and special move; the choice is saved and carried into battle. | `a1b6962`, PR #2 |
| 2026-12-17 | Mech types | Assault, Shooter and Support with a counter triangle, per-type stats and gear, the jammer gun, F1-F3 to switch. | `82b00c6`, `83e7740`, PR #1 |
| 2026-12-17 | Special moves (SP) | A gauge charged by damage dealt and taken, one special move per type, used by the bot too. | `83e7740`, PR #1 |
| 2026-12-17 | Tab lock | Tab locks the nearest target and holds the camera on it; Q frees the aim. | `83e7740`, PR #1 |
| 2026-12-18 | Damage numbers | Each hit shows the armor lost as a floating number, coloured by type advantage. | `bf49942`, PR #3 |
| 2026-12-18 | Face the aim | The player's mech always faces the crosshair and strafes without turning. | `bf49942`, PR #3 |
| 2026-12-18 | Four bodies | Standard, Nocturne (bat knight), Seraph (winged) and Reaper, picked in the lobby; looks only. | `66cd08c`, PR #3 |
| 2026-12-18 | Hold-to-lock | Holding right click locks the target nearest the crosshair, or nearest the mech if none is on screen. | `bf49942`, PR #3 |
| 2026-12-18 | Knockdown cover | A downed mech gets up after 2.5 s and is invincible for 3 s from the fall. | `bf49942`, PR #3 |
| 2026-12-18 | Melee dash | A sword attack locks the target under the aim and dashes to it (1.5 s by default, set per type); with no target it swings in place. | `bf49942`, PR #3 |
| 2026-12-18 | Mech model | A rigged, skinned SD mech generated in Blender by `Art/Mech/build_mech.py`, replacing the cube mech. | `66cd08c`, PR #3 |
| 2026-12-18 | Special items | One item slot, picked in the lobby: Stealth, Flashbang or Regenerator (heals 50%), each with a carry limit and cooldown. | `bf49942`, PR #3 |
| 2026-12-19 | Battle feedback HUD | The controls legend leaves after 10 s (hold H, or see the pause screen); arrows to enemies out of view and bars for where hits come from; a hit cross, a kill line and a kill feed; an ally roster; a respawn screen with the killer and the type to come back as; warnings beside the aim point. | `d9e90d0`, PR #8 |
| 2026-12-19 | Chinese language | English and Simplified Chinese for every screen, switched by a button in the settings and saved; Noto Sans SC as the fallback font. | `e69a17b`, PR #7 |
| 2026-12-19 | Desert map | Dune Sea: rolling dunes, mesas, a ruined colonnade and boulders, picked on the TEAMS page. | `3926e43`, PR #4 |
| 2026-12-19 | Hangar stat bars and type triangle | Bars compare the picked type or weapon with the best in the game; a triangle lights the picked type, the one it beats and the one that beats it. | `d9e90d0`, PR #8 |
| 2026-12-19 | Modelled weapons | Guns, sword hilts and type gear are part of the Blender model instead of cubes. | `3926e43`, PR #4 |
| 2026-12-19 | Main menu | A first scene with PLAY, SETTINGS and QUIT; the lobby has a way back to it. | `eb66c26`, PR #6 |
| 2026-12-19 | Match end | First to the score limit or the lead on time wins; Quick, Standard and Long lengths; a result screen with play again. | `eb66c26`, PR #6 |
| 2026-12-19 | Pause | Esc or gamepad Start stops the fight and offers resume, settings, lobby and main menu. | `eb66c26`, PR #6 |
| 2026-12-19 | Sound and music | 19 combat sounds synthesized by `Art/Mech/build_audio.py`, plus battle and lobby music. | `3926e43`, PR #4 |
| 2026-12-19 | Settings | Graphics (quality, full screen, resolution, vsync), audio (three volumes) and controls (sensitivity, invert, 18 rebindable keys). | `eb66c26`, PR #6 |
| 2026-12-19 | Sword held and swung by the body | The beam grows out of a hilt gripped in the fist; three cuts (down from the right shoulder, a rising backhand, an overhead chop) made by chest, shoulder, elbow and wrist, each starting where the last ended; a streak behind the blade; a cut that lands sticks for a moment; the melee special spins the whole mech. | `d9e90d0`, PR #8 |
| 2026-12-19 | Team fight | Up to 3v3 with bots, a TEAMS page in the lobby to fill seats, team score and ally tags. | `3926e43`, PR #4 |
| 2026-12-19 | Web build | A `Mech > Build Web Player` menu item and pointer-lock support for browsers; steps are in `README.md`. The game is named Aimless Mech. | `98cf5d9`, PR #6 |
| 2026-12-20 | Hangar main screen | The main screen is the mech in a hangar bay: bay doors part, a lift brings the mech up through the deck, and three gantries pull away, once per run and skippable. Store tabs along the top (placeholders), hangar pages along the bottom, and on the left the mech's card, three daily missions that count real battles and pay credits, and PLAY, which goes straight to the teams. Dragging turns the mech all the way round. | `1d9ca92`, PR #9 |
| 2026-12-20 | Lock only on request | The pilot's mech tracks and locks nothing by itself: a lock needs the auto lock button held for 0.3 s, or the lock button. Bots still pick targets up themselves. | `1d9ca92`, PR #9 |
| 2026-12-20 | Weapon names on screen | The battle HUD names the weapon in use beside its ammo, and the main screen's mech card names the weapon in the mech's hand. | `1d9ca92`, PR #9 |
| 2026-12-21 | Characters carry the mech type | The four bodies are characters, and each comes with its type: Vanguard and Nocturne shooter, Seraph support, Reaper melee. The type picker, the F1 to F3 type keys and the type choice on the respawn screen are gone; bots keep their character for the whole battle. | `027794a`, PR #10 |
| 2026-12-21 | Chain blade | A seventh weapon for the hangar: a blade thrown out on a chain. Level sweeps that reach 9 m and cut everything within 110 degrees to either side, at 75% of sword damage, and the last hit of the combo hauls its target in. The chain trails the wrist link by link and lies on the ground, and the blade docks on its own hilt in the hand. | `9f6ef15`, PR #11 |
| 2026-12-21 | Map detail and atmosphere | Every scene is graded: bloom around lights, colour grade, vignette and anti-aliasing. Neon City gains wet textured roads with puddles, shopfronts with awnings, roof parapets and antennas, trees, signals, lit machines, steaming grates and rain around the camera. | `4ea7018`, PR #12 |
| 2026-12-21 | Radar, weapon icons and map preview | A radar above the armour gauge shows the map from above, turned to the camera, with a dot per unit. Every weapon has an icon rendered from its own model, shown in the HUD slots and the hangar. The teams page shows the picked map from above. | `4ea7018`, PR #12 |
| 2026-12-22 | Frost Rift map | A third map, Frost Rift, an ice canyon built from a lane plan: two bases, routes A and B crossing in the middle, links joining the two routes, and flanks past points X and Y. The walls cannot be flown over, and a ceiling over the canyon stops mechs only. Bots that cannot see an enemy follow the lanes on a route graph. | `f2ffa64`, PR #14 |
| 2026-12-22 | Frost Rift chests | Each base in Frost Rift has its team's chest. Pressing T by the enemy chest starts an unlock; 5 s without being knocked down, destroyed or leaving wins at once. The HUD shows the key, a bar and a warning while your own chest is being unlocked; bots near the enemy chest go for it; it works online. | `f2ffa64`, PR #14 |
| 2026-12-22 | Hit, heavy and fatal grades | Every hit is graded and its damage scaled: a plain hit 85-95%, a heavy hit 95-110%, a fatal one 175-200%. A hit in the back is always fatal. A shot is heavy near the middle of the body and plain near its edge; a blade, a blast or a special move lands either way at even odds. A switch on a mech makes every hit but a back hit heavy at 110%, for a later skill. A fatal hit's number is gold, captioned FATAL, twice the size, and slams in with a shake. The grade travels with every online hit. | `6456da3`, PR #15 |
| 2026-12-22 | Online rooms | PLAY ONLINE on the main screen opens the online page: make a room and send its six letter code, or type a friend's code to join. Up to three against three; the one who made the room picks seats, team size, bots, map and match length, and launches. Connections go through Unity Relay over WebSockets, so the Web build on Unity Play and desktop builds play together. | `04495cf`, PR #13 |
| 2026-12-22 | Resource raid on Ore Basin | A fourth map and a second mode: five a side in a dusk mining basin, three core deposits (the crater in the middle and a pit on each flank) and eight random ones out of nine mirrored pairs, each a colour from white to red that hints at its worth. Hold still by one for 8 s and press T to mark it; the team learns its value and banks 40%, then 8% less for each later mark, 5 marks a team. A mining crew called to a marked deposit takes the rest in 5 minutes unless destroyed. Nobody comes back; 12 minutes, or a vote (V) once a team is wiped out. The bigger haul wins and every pilot gets an equal share as credits. Bots mark, call crews, defend them and raid the other team's. | `6456da3`, PR #15 |
| 2026-12-22 | Spectating and HUD fixes | A pilot who is out for good watches a living teammate, and fire cycles to the next. Ally tags stay whole at the screen edge and hide when their mech is off screen; a clock with no goal beside it sits in the middle of its strip. | `6456da3`, PR #15 |
| 2026-12-23 | Aim moves onto the lock | Every lock now turns the view to put the aim on the target and keeps it there while the button is held, on screen or off; looking around does nothing until it is let go. Before, only a target that was off screen took over the view. | `aee4425`, PR #16 |
| 2026-12-23 | Lock only while held | The pilot's lock lasts only while right mouse is held: letting go drops the lock, its frame and any hold on the view at once. Tab (aim at the nearest target) and Q (free the aim) are gone, with their gamepad buttons; saved key settings drop the two keys and keep the pilot's own. | `6456da3`, PR #15 |
| 2026-12-23 | Online test script for Windows | `Tools/test-online-windows.bat` opens two copies side by side on one PC to try rooms: two Windows builds named HOST and GUEST, or the Web build in two separate Chrome or Edge windows served by the script itself. A new menu item makes the Windows build. The game takes `-pilot NAME` for one run, keeps a window size given on the command line, and keeps running when its window is not in front, so a host who switches away no longer freezes the match. | `c48f5ab`, PR #17 |
| 2026-12-24 | Battle effects | Particle effects that tell weapons and grades apart without sound: a few orange sparks for a plain hit, a white flash with fragments for a heavy hit, a gold burst with a ring and hanging embers for a fatal hit, and a fan of pale sparks for a blade. Each gun has its own muzzle flash, explosions throw embers and smoke, rockets leave a smoke trail, thrusters stream exhaust, and the view shakes harder the worse the hit on the watched mech. | `c48f5ab`, PR #17 |
| 2026-12-24 | Character weapons | Each character has a weapon only it can carry, fixed in slot 1: Vanguard's Breaker shotgun (eight pellets, for the front line), Nocturne's Swarm pod (four homing missiles, for hunting from cover), Seraph's Mender (bolts that repair team mates; locking picks team mates while it is in hand) and Reaper's scythe (wide sweeps that give back 30% of the damage). The lobby shows each character's own weapon and way of fighting. The weapons are modelled in the mech model and have their own sounds and muzzle flashes; repairs show as green plus numbers. | `ccd49a3`, PR #18 |
| 2026-12-24 | Chain blade and hit feel | The chain blade now ends in a real blade: heavy hooked steel with a glowing edge, carried on the hilt like a short blade and thrown out on oval steel links. Hit stop is longer (0.09 s, 0.18 s on the finisher) and freezes the mech that was cut as well as the one cutting, both shaking. Every hit knocks the body the way it travels, harder by grade and amount, and it springs back; a knocked-down mech goes limp with arms flung out and pulls its legs in to get up. | `c48f5ab`, PR #17 |
| 2026-12-24 | Map detail | Neon City's buildings get window frames, sills, dirt streaks, smashed and boarded windows, a facade normal map, corner columns, ledges, cornices, stepped crowns on tall towers, neon roof lines, and blast damage with embers, bent bars and rubble on a third of them. Dune Sea, Frost Rift and Ore Basin get a second, finer layer on their ground and rock (sand ripples, cracked stone, packed snow, fractured ice, gravel) from `MechTerrainDetail.cs`. | `c48f5ab`, PR #17 |
| 2026-12-24 | Mech surface detail | Every mech's armour has panel seams, bevels, bolts, vents, chipped edges and grime from tiling detail, normal and metal/smoothness maps made by `MechArmourTextures.cs`. The paint colour stays in the material, so every skin keeps its colours; the frame underneath gets a denser, bare-metal set. | `c48f5ab`, PR #17 |
| 2026-12-25 | Character special moves | Each of the eight characters has a special move of its own, which comes with it and cannot be swapped; the hangar's special move row now names it instead of offering a choice. Vanguard charges through everything in its way and knocks it down, Nocturne fires a missile storm, Seraph's sanctuary repairs every team mate within 20 m by half, Reaper's harvest rushes in and reaps with the scythe, Ironclad leaps onto its target and slams down on everything within 8 m, Oracle's aegis dome shields every team mate within 20 m and throws back enemies close by, Magus calls down a storm of twelve arcane bolts around the target, and Warlock's soul drain hurts and strips the thrusters of everything near it and repairs itself. The area moves spread a ring on the ground the size of their reach, each in its own colour. Bots use their character's move too. | `4293465`, PR #19 |
| 2026-12-25 | Evolution | A mech that destroys two enemy mechs without being destroyed evolves: over one second, in which nothing can hurt it, it grows to twice its size in a burst of gold, and it comes out with half again the armour (refilled), speed, boost and damage. Its blade reaches further and the camera pulls back. Destroyed, it loses all of it and counts from zero. Every mech can evolve, bots too. The HUD counts the kills toward it, and a banner marks the moment. | `563cc31`, PR #18 |
| 2026-12-25 | Heal beam | Close up, Seraph's Mender becomes a beam: with a team mate locked within 15 m and in sight, holding fire draws a rippling green line to them that repairs 30 armour a second without using the magazine. Letting go of fire or the lock, a wall, distance or a weapon change breaks it, and the gun goes back to bolts. The beam hums while it holds. | `563cc31`, PR #18 |
| 2026-12-25 | Ironclad and Oracle | Two new characters. Ironclad (melee), a walking fort with a great helm and a furnace in its chest, carries the Quake hammer: heavy, narrow blows, and a last one that slams the ground, hitting and knocking down everything within 6 m, behind it too. Oracle (support), a seer with one great eye and three orbs on its back, carries the Aegis projector: bolts that give a team mate 40 shield for 8 s, up to 80. Shields take hits before the armour; what they take shows in blue, and a shielded mech glows with blue motes. Online, the host settles shields. The lobby shows the six characters in two rows. | `563cc31`, PR #18 |
| 2026-12-25 | Magus and Warlock | Two mages, both shooters, who fight from range and call up minions with the melee button while the staff is in hand. Magus, in a peaked cowl with a ring of runes on its back, fires homing violet bolts from the Arcane staff and calls three sparklings that run at the nearest enemy and burst. Warlock, horned with a lantern at the hip, lobs slow orbs that burst from the Hex staff and raises two thralls that stand off and shoot. Minions find their own way along the map's lanes, fade after their time or with their caller, and their hits count as their caller's. Shots pass through minions of their own side. The HUD shows when the staff can call again. Also fixed a flaky hangar test that measured the spawn spacing after a bot had already walked. | `563cc31`, PR #18 |
| 2026-12-25 | Stagger | A melee hit that does not knock a mech down staggers it for 0.2 s: it can neither move nor attack, and a swing it was in is cut off; only its special move and its special item still work. Shots and blasts do not stagger. | `4293465`, PR #19 |
| 2026-12-26 | Fortune slips | Before a battle from the teams page, the game asks whether to draw a fortune slip. An upper slip (上签) raises the pilot's base stats by 10% for the battle, a lower slip (下签) cuts them by 10%, at even odds: armour, hit damage, walking and dash speed, and the thruster gauge. The drawing is its own scene: a bamboo cylinder is shaken, one stick leaps out, and the slip drops in on its cord and swings to rest with a bell or a gong; a click skips it. The HUD shows the slip by the armour. Offline only. | `9170264`, PR #21 |
| 2026-12-26 | Knockdown gauge | Knockdowns now come from a gauge instead of three melee hits: every unit falls once its gauge reaches 1. A melee character's close combat weapons add 0.2 a hit (five hits), a shooter's sniper 0.25 (four hits), and nothing else adds any. Moves that floor a target outright still do, and the gauge empties after 4 s without a marking hit. The hangar's weapon details say what each weapon adds for the picked character. | `4293465`, PR #19 |
| 2026-12-26 | Stagger in place, combat rules file | A staggered mech is now held where it stands: it stops dead, cannot jump, and a cut's push does not move it, during the stagger or after. Each melee hit starts the 0.2 s again instead of adding to it. The chain blade's last cut still hauls its target in, to about 2.5 m in front. Every number that decides a hit (damage grades, type matchups, knockdown gauge, time down, invulnerability, stagger) now lives in one file, `Assets/Mech/Resources/MechCombatRules.asset`, with notes in English and Chinese; tests use the defaults in the code, so tuning it does not break them. | `2f8dcdc`, PR #20 |
| 2026-12-27 | Stagger reaction | A staggered mech acts it out: on the frame of the hit it reels the way the cut travelled, head snapped with it, arms thrown out and knees buckling, juddering, then straightens up just as the 0.2 s stagger ends; another cut plays it again. The spring sway of other hits stays out of it, so nothing lingers past the stagger. Practice dummies rock 14 degrees away from the cut for as long. Two flaky tests now measure over time instead of frames. | `c08f355` |
| 2026-12-27 | Hit jolt | A sniper round or a bazooka shell that strikes your own mech jolts the screen hard for 0.1 s, at full strength the whole time, then stops dead. Nothing else shakes the screen while it plays, so the bazooka blast does not rumble on after it. Other hits keep their soft shake. The flag travels with each hit online. Which weapons, how long and how hard are in the combat rules file. | `c08f355` |
| 2026-12-28 | Weapon swap and back rack | Weapons not in the hand hang on the back: the two longest crossed over it, the next two upright at the sides, the fifth across the waist, placed from each body's own torso, measured when the scenes are built. Changing weapons is a 0.4 s action: the right hand reaches over the shoulder, swaps the weapon halfway and brings the new one round. Nothing fires meanwhile; a press during the swap goes off when it ends. Length in the combat rules file. Also: the Web build no longer fails on `MechFortunes`, and starts from an empty folder so old builds stay out of the zip. | not committed yet |

## Verification

- 227 PlayMode tests pass, run from the command line on a copy of the project.
- Two macOS players on one machine played an online match against each other, once over Unity Relay and once directly, driven by a script: seats, positions, hits, kills, respawns, score and the trip back to the room agreed in both games.
- Nobody has played online by hand, and not between two machines or from the Web build.
- Nobody has play-tested the game or listened to the audio; all gameplay numbers are first estimates.

## 中文

每个功能一行,按时间从早到晚。
细节、数值和已知问题在 `plan.md` 里。

| 日期 | 功能 | 做了什么 | 位置 |
|---|---|---|---|
| 2026-12-16 | 核心原型 | 移动、跳跃、飞行、带推进槽的推进冲刺;步枪、两把剑、锁定、击倒;装甲、击毁和重新出击。 | `8ef9c85`,PR #1 |
| 2026-12-16 | 狙击枪和火箭筒 | 4 号和 5 号武器格,每把枪有自己的数值和弹匣;命中后波及 1 米内的目标并爆炸。 | `8ef9c85`,PR #1 |
| 2026-12-16 | 电脑对手、都市地图、HUD | 一个电脑对手、用方块搭的 Neon City 地图、训练假人和 HUD。 | `8ef9c85`,PR #1 |
| 2026-12-17 | Tab 锁定 | Tab 锁定最近的目标并把镜头锁在它身上;Q 解除。 | `83e7740`,PR #1 |
| 2026-12-17 | 大厅 | 机库场景里选类型、皮肤、5 把武器和必杀技;选择会保存并带进对战。 | `a1b6962`,PR #2 |
| 2026-12-17 | 必杀技(SP) | 靠造成和受到的伤害充能的 SP 槽,每种类型一个必杀技,电脑也会用。 | `83e7740`,PR #1 |
| 2026-12-17 | 机体类型 | 近战型、射击型、支援型和克制三角,各类型的数值和装备,干扰枪,F1 到 F3 切换。 | `82b00c6`,`83e7740`,PR #1 |
| 2026-12-18 | 伤害数字 | 每次命中弹出损失的装甲数,颜色表示克制关系。 | `bf49942`,PR #3 |
| 2026-12-18 | 倒地保护 | 倒地的机体 2.5 秒后起身,从倒下起 3 秒无敌。 | `bf49942`,PR #3 |
| 2026-12-18 | 四种机身 | 标准机、Nocturne(蝙蝠骑士)、Seraph(羽翼)和 Reaper,在大厅里选;当时只改外形。 | `66cd08c`,PR #3 |
| 2026-12-18 | 机体模型 | 由 `Art/Mech/build_mech.py` 在 Blender 里生成的带骨骼蒙皮 Q版机体,取代方块机体。 | `66cd08c`,PR #3 |
| 2026-12-18 | 特殊道具 | 一个道具格,在大厅里选:隐身、闪光弹或修复器(回复 50%),各有携带上限和 CD。 | `bf49942`,PR #3 |
| 2026-12-18 | 近战冲刺 | 挥剑时锁定准星下的目标并冲过去(默认 1.5 秒,按类型不同);没有目标就原地挥。 | `bf49942`,PR #3 |
| 2026-12-18 | 长按锁定 | 按住鼠标右键锁定离准星最近的目标,画面里没有就锁离机体最近的。 | `bf49942`,PR #3 |
| 2026-12-18 | 面向准星 | 玩家的机体始终面向准星,横移时不转身。 | `bf49942`,PR #3 |
| 2026-12-19 | 中文界面 | 每个界面都有英文和简体中文,在设置里用按钮切换并保存;Noto Sans SC 作为后备字体。 | `e69a17b`,PR #7 |
| 2026-12-19 | 主菜单 | 第一个场景,有 PLAY、SETTINGS 和 QUIT;大厅可以回到它。 | `eb66c26`,PR #6 |
| 2026-12-19 | 团队战 | 最多 3 对 3,空位由电脑补;大厅的 TEAMS 页安排座位,有队伍比分和友军标签。 | `3926e43`,PR #4 |
| 2026-12-19 | 对战反馈 HUD | 操作说明 10 秒后收起(按住 H 或看暂停界面);画面外敌人的箭头和受击方向的红杠;命中的小叉、击毁提示和击毁记录;队友名单;重生界面;准星旁的警告。 | `d9e90d0`,PR #8 |
| 2026-12-19 | 握在手里、由身体挥出的剑 | 光刃从拳头里的剑柄伸出;三种斩击(右肩斜劈、反手上撩、过头下劈)由胸、肩、肘、腕挥出,每一下接着上一下;有残影和命中顿帧。 | `d9e90d0`,PR #8 |
| 2026-12-19 | 暂停 | Esc 或手柄 Start 停住战斗,可以继续、设置、回大厅、回主菜单。 | `eb66c26`,PR #6 |
| 2026-12-19 | 机库数值条和克制三角 | 数值条把选中的类型或武器和游戏里最好的比较;三角图点亮选中的类型、它克制的和克制它的。 | `d9e90d0`,PR #8 |
| 2026-12-19 | 武器模型 | 枪、剑柄和类型装备成为 Blender 模型的一部分,不再是方块。 | `3926e43`,PR #4 |
| 2026-12-19 | 比赛结束 | 先到分数上限或者时间到时领先的一队获胜;Quick、Standard、Long 三种长度;结算界面可以再来一局。 | `eb66c26`,PR #6 |
| 2026-12-19 | 沙漠地图 | Dune Sea:起伏的沙丘、岩山、残破的柱廊和巨石,在 TEAMS 页选。 | `3926e43`,PR #4 |
| 2026-12-19 | 网页版 | `Mech > Build Web Player` 菜单项和浏览器的鼠标捕获支持;步骤在 `README.md` 里。游戏名定为 Aimless Mech。 | `98cf5d9`,PR #6 |
| 2026-12-19 | 设置 | 画面(画质、全屏、分辨率、垂直同步)、声音(三个音量)和操作(灵敏度、反转、18 个可改的键)。 | `eb66c26`,PR #6 |
| 2026-12-19 | 音效和音乐 | `Art/Mech/build_audio.py` 合成的 19 个战斗音效,加上对战和大厅的音乐。 | `3926e43`,PR #4 |
| 2026-12-20 | 只在按键时锁定 | 玩家的机体不会自己追踪或锁定:要按住锁定键 0.3 秒,或者按 Tab。电脑仍然自己找目标。 | `1d9ca92`,PR #9 |
| 2026-12-20 | 显示武器名字 | 对战 HUD 在弹药旁显示当前武器的名字,主界面的角色卡片显示机体手里武器的名字。 | `1d9ca92`,PR #9 |
| 2026-12-20 | 机库主界面 | 主界面是机库里的机体:大门打开,升降台把机体从甲板下送上来,三座整备架撤走,每次启动播一次,可跳过。顶部是商城类占位按钮,底部是机库的页面,左侧是角色卡片、三个按真实对战计数并发点数的每日任务,以及直接到队伍页的 PLAY。拖动可以旋转机体。 | `1d9ca92`,PR #9 |
| 2026-12-21 | 地图细节和氛围 | 每个场景都加了后期:灯光周围的辉光、调色、暗角和抗锯齿。Neon City 多了带纹理的湿路面和水洼、带雨棚的店面、屋顶女儿墙和天线、行道树、信号灯、发光的售货机、冒蒸汽的井盖,以及跟着镜头的雨。 | `4ea7018`,PR #12 |
| 2026-12-21 | 类型跟着角色走 | 四种机身成为角色,各带一种类型:Vanguard 和 Nocturne 是射击型,Seraph 是支援型,Reaper 是近战型。类型选择、F1 到 F3 类型键和重生界面上的类型选择都取消了;电脑整场保持同一个角色。 | `027794a`,PR #10 |
| 2026-12-21 | 锁链刃 | 机库里的第七把武器:甩出去的锁链刃。水平横扫,够得到 9 米,左右各 110 度内的目标全都砍到,伤害是剑的 75%,连击的最后一下把目标拽过来。锁链一节一节跟着手腕甩动,会贴在地面上,收回后刀刃停在手里的握柄上。 | `9f6ef15`,PR #11 |
| 2026-12-21 | 雷达、武器图标和地图预览 | 装甲条上方的雷达显示俯视的地图,随镜头转动,每个单位一个点。每把武器有一张用自己的模型渲染出来的图标,显示在 HUD 的武器格和机库里。队伍页显示选中地图的俯视图。 | `4ea7018`,PR #12 |
| 2026-12-22 | 冰峡谷地图 | 第三张地图 Frost Rift,按通道图做成冰川峡谷:两个基地,路线 A 和 B 在中央交叉,连接通道把两条路线接起来,两侧侧翼经过 X 点和 Y 点。墙飞不过去,峡谷上方有一层只挡机体的顶。电脑看不见敌人时沿着路线图走通道。 | `f2ffa64`,PR #14 |
| 2026-12-22 | 冰峡谷的宝箱 | 冰峡谷每个基地有一个本队的宝箱。在敌方宝箱旁按 T 开始解锁,连续 5 秒不被击倒、不被击毁、不离开就直接获胜。HUD 有按键提示、进度条和被解锁的警告;电脑在敌方宝箱附近会去解锁;联网同步。 | `f2ffa64`,PR #14 |
| 2026-12-22 | 命中、重击和致命一击 | 每次命中都有判定并按判定调整伤害:命中 85-95%,重击 95-110%,致命一击 175-200%。从背后打中一定是致命一击。子弹打在机体中间是重击,打在边缘是命中;刀、爆炸和必杀技一半机会。机体上有一个开关可以让除背后以外的每一击都成为 110% 的重击,留给以后的技能。致命一击的数字是金色,写着"致命一击",两倍大,砸下来并震动。联网时判定跟着每次命中一起传。 | `6456da3`,PR #15 |
| 2026-12-22 | 矿脉盆地的资源抢夺 | 第四张地图和第二种模式:黄昏下的矿区盆地,五对五。三个核心矿点(中央的陨坑和两侧各一个矿坑),再从九对对称的位置里随机刷出八个矿点,颜色从白到红暗示价值。在矿点旁不动 8 秒并按 T 标记,队伍得知它的价值并入账 40%,之后每次少 8%,每队 5 次。向已标记的矿点呼叫开采队,只要 5 分钟内不被摧毁就采走剩下的全部。被击毁后不再出击;战斗 12 分钟,一方全灭后另一方可投票(V)提前结束。收获多的一方获胜,每位驾驶员平分收获作为信用点。电脑会标记、呼叫开采队、保护己方开采队并袭击敌方开采队。 | `6456da3`,PR #15 |
| 2026-12-22 | 联网房间 | 主界面的"在线对战"打开联网页:建一个房间,把六位房间码发给朋友,或者输入朋友的房间码加入。最多 3 对 3;建房的人安排座位、队伍人数、电脑、地图和比赛长度,然后出击。连接走 Unity Relay 的 WebSocket,所以 Unity Play 上的网页版和电脑版可以一起玩。 | `04495cf`,PR #13 |
| 2026-12-22 | 观战和 HUD 修正 | 出局的驾驶员观看还活着的队友,按开火键换下一位。友军标签在屏幕边缘保持完整,机体在画面外时隐藏;旁边没有目标文字时,计时器居中。 | `6456da3`,PR #15 |
| 2026-12-23 | Windows 联网测试脚本 | `Tools/test-online-windows.bat` 在一台电脑上左右开两个游戏测试房间:两个名为 HOST 和 GUEST 的 Windows 包,或者由脚本自己提供网页服务、在两个独立的 Chrome 或 Edge 窗口里打开的网页版。新增打 Windows 包的菜单。游戏可以从命令行接受 `-pilot 名字`(只用这一次),保留命令行给的窗口大小,窗口不在前台时也继续运行,所以建房的人切走不会再让比赛停住。 | `c48f5ab`,PR #17 |
| 2026-12-23 | 只在按住时锁定 | 玩家的锁定只在按住鼠标右键时存在:一松开,锁定、锁定框和视角锁定立刻解除。Tab(瞄准最近目标)和 Q(解除锁定)以及对应的手柄键都去掉了;旧的键位存档会去掉这两个键,保留玩家自己改的键。 | `6456da3`,PR #15 |
| 2026-12-23 | 锁定时准星移到目标上 | 每次锁定都会把镜头转过去,让准星对准目标,按住期间一直跟着;这期间转动鼠标不起作用,松开后恢复。以前只有画面外的目标才会转动镜头。 | `aee4425`,PR #16 |
| 2026-12-24 | 地图细节 | Neon City 的建筑有了窗框、窗台、污痕、碎掉和钉了木板的窗户、外立面法线贴图、四角的竖柱、横向线脚、檐口、高楼上部收进的塔楼、楼顶霓虹灯带,三分之一的楼有带火星、钢筋和碎石的战斗破损。Dune Sea、Frost Rift 和 Ore Basin 的地面和岩石加了第二层更细的表面(沙纹、裂石、压实的雪、冰裂纹、碎石),由 `MechTerrainDetail.cs` 生成。 | `c48f5ab`,PR #17 |
| 2026-12-24 | 战斗特效 | 粒子特效,不听声音也能分清武器和伤害等级:命中是几点橙色火花,重击是白色闪光加碎片,致命一击是金色爆光、光环和飘着的余烬,刀砍中另加一扇淡蓝火花。每把枪有自己的枪口火光,爆炸有余烬和烟,火箭拖着烟迹,推进器喷出尾焰;镜头跟着的机体被打中时,等级越高镜头震得越厉害。 | `c48f5ab`,PR #17 |
| 2026-12-24 | 机体表面细节 | 所有机体的装甲有了面板接缝、倒角、螺栓、通风格栅、掉漆的边缘和污渍,来自 `MechArmourTextures.cs` 生成的平铺细节图、法线图和金属度/光滑度图。颜色仍由材质决定,所以每种皮肤保留自己的配色;内部骨架用一套更密、裸金属的贴图。 | `c48f5ab`,PR #17 |
| 2026-12-24 | 角色专属武器 | 每个角色有一把只有它能带的武器,固定在第 1 格:先锋的破阵霰弹枪(八颗弹丸,打前排),夜枭的蜂群导弹舱(四枚追踪导弹,躲在掩体后狩猎),炽天使的修复枪(光弹修复队友,拿着它时锁定的是队友),死神的镰刀(大范围横扫,吸回 30% 的伤害)。大厅里会显示每个角色的专属武器和打法。武器是机体模型的一部分,各有枪声和枪口火光;治疗显示绿色的"+数字"。 | `ccd49a3`,PR #18 |
| 2026-12-24 | 锁链刃和打击感 | 锁链刃的链子末端是一把真正的刀:厚重的钩形钢刀,刃口发光,平时像短刀一样装在握柄上,出刀时连着椭圆钢链环甩出去。顿帧更长(0.09 秒,最后一刀 0.18 秒),而且出刀方和被砍中的一方一起定住、抖动。每次受击身体都会朝挨打的方向被推开,按伤害等级和伤害多少决定力度,再弹回来;被击倒时身体是软的,双臂甩开,起身时收腿撑地。 | `c48f5ab`,PR #17 |
| 2026-12-25 | 修复光束 | 炽天使的修复枪在近距离变成光束:锁定 15 米内、看得见的队友后按住开火,一道带波纹的绿色光线连到队友身上,每秒修复 30 点装甲,不耗弹匣。松开开火或锁定、被墙挡住、距离拉开或者换武器都会断开,改回发射光弹。光束持续时有嗡鸣声。 | `563cc31`,PR #18 |
| 2026-12-25 | 硬直 | 被近战命中但没有被击倒的机体硬直 0.2 秒:不能移动、不能攻击,正在进行的挥砍被打断,只能发动必杀技和使用特殊道具。子弹和爆炸不会造成硬直。 | `4293465`,PR #19 |
| 2026-12-25 | 秘法师和术士 | 两个法师,都算射击型,远程攻击,拿着法杖时按近战键召唤小兵。秘法师戴尖顶兜帽,背后一圈符文环,奥术法杖射出追踪的紫色光弹,召唤三只火花精冲向最近的敌人自爆。术士头生双角、腰挂提灯,咒术法杖打出缓慢的爆裂法球,召唤两个停在远处射击的傀儡。小兵沿地图的路线自己找路,时间到了或者召唤者被击毁就消失,造成的伤害算召唤者的;自己一方的子弹会穿过自己的小兵。HUD 显示法杖什么时候能再召唤。另外修好了一个不稳定的大厅测试:它在电脑已经走动之后才量出生点的间距。 | `563cc31`,PR #18 |
| 2026-12-25 | 角色必杀技 | 八个角色各有自己的必杀技,随角色定,不能更换;机库的必杀技一栏只显示当前角色的必杀技,不再让人选。先锋的突击冲锋撞倒路上的一切,夜枭的导弹风暴,炽天使的圣域为 20 米内的每个队友修复一半装甲,死神收割冲上去挥镰刀,铁甲的陨石坠击跃到目标身边砸击 8 米内的一切,神谕的神盾领域给 20 米内的队友加护盾并震退身边的敌人,秘法师的奥术风暴在目标周围落下 12 道飞弹,术士的灵魂汲取伤害附近的敌人、清空它们的推进槽并修复自己。范围类的必杀技在地上铺开一圈刚好是作用范围、颜色各不相同的光圈。电脑也用自己角色的必杀技。 | `4293465`,PR #19 |
| 2026-12-25 | 进化 | 机体在没被击毁的情况下击毁 2 台敌方机体就会进化:用 1 秒时间、在一圈金光中长到 2 倍大,这 1 秒里无敌;进化后装甲上限(并且回满)、速度、推进和伤害都提高 50%,剑的范围变大,镜头拉远。被击毁后效果全部消失,击毁计数从 0 开始。所有机体都会进化,包括电脑。HUD 显示离进化还差几个击毁,进化时屏幕中间出现提示。 | `563cc31`,PR #18 |
| 2026-12-25 | 铁甲和神谕 | 两个新角色。铁甲(近战型),行走的堡垒,巨盔、胸口的熔炉,带震地锤:锤击沉重而集中,最后一击砸地,打中并击倒 6 米内的所有目标,背后的也算。神谕(支援型),只有一只巨眼、背后三颗宝珠的先知,带神盾投射器:光弹给队友加 40 点护盾,持续 8 秒,最多叠到 80。伤害先由护盾承受,挡下的部分显示成蓝色,有护盾的机体身上有一圈蓝色光点。联网时护盾由主机结算。大厅里六个角色分两排显示。 | `563cc31`,PR #18 |
| 2026-12-26 | 倒地值 | 倒地不再是近战命中 3 次,而是看倒地值:每个单位积累到 1 就倒地。近战型角色的近战武器每次命中加 0.2(5 次倒地),射击型的狙击枪加 0.25(4 次倒地),其余武器不加。直接击倒的攻击照旧直接击倒;4 秒没有加倒地值的命中,倒地值清零。机库的武器说明会写出当前角色用它每次加多少。 | `4293465`,PR #19 |
| 2026-12-26 | 原地硬直、战斗配置文件 | 硬直中的机体原地不动:立刻停下、不能跳跃,近战的击退在硬直中和硬直后都不会推动它。每次近战命中重新计时 0.2 秒,不累加。锁链刃最后一击仍会把目标拉到身前约 2.5 米。所有判定参数(伤害判定、类型克制、倒地值、倒地时间、无敌时间、硬直)都集中在 `Assets/Mech/Resources/MechCombatRules.asset` 一个文件里,带中英文说明;测试用代码里的默认值,调整配置不会让测试失败。 | `2f8dcdc`,PR #20 |
| 2026-12-26 | 算卦 | 从队伍页出击前,先问要不要算一卦。上签本场基础属性 +10%,下签 -10%,各一半概率;基础属性指装甲、命中伤害、行走和冲刺速度、推进槽。抽签有独立动画:签筒越摇越快,一支签跳出来,签挂着红绳落下、摆动停稳,配钟声或锣声,点击可跳过。战斗 HUD 在装甲旁显示所抽的签。只在单机出击时提供。 | `9170264`,PR #21 |
| 2026-12-27 | 硬直受击动作 | 硬直中的机体有自己的受击动作:命中那一帧往刀砍来的方向仰,头跟着甩,双臂张开,膝盖一软,全身轻微抖动,在 0.2 秒硬直结束的同时站直;再挨一刀会重新来一次。不用普通受击的弹簧晃动,所以不会拖过硬直。训练假人在硬直期间往命中方向倾斜 14 度。两个不稳定的测试改成按时间而不是按帧来测。 | `c08f355` |
| 2026-12-27 | 重击震屏 | 自己的机体被狙击枪或火箭筒打中时,屏幕重重地震 0.1 秒,全程同样幅度,到时间立刻停。震屏期间不叠加别的震动,所以火箭筒的爆炸震动不会接在后面。其他武器还是原来的轻微震动。联网时标记跟着命中一起发送。哪些武器、多久、多大都在战斗配置文件里。 | `c08f355` |
| 2026-12-28 | 换武器和背挂武器 | 没拿在手上的武器挂在背上:最长的两把交叉斜挂,接下来两把竖挂在两边,第五把横挂在腰后,位置按每个角色自己的躯干算。换武器是 0.4 秒的动作:右手越过肩膀伸到背后,一半时换武器,再拿回前面。期间不能攻击,期间按下的攻击在换好后出手。时间在战斗配置文件里。另外:网页版打包不再因为 `MechFortunes` 失败,并且每次从空文件夹开始,旧的打包不会混进压缩包。 | 尚未提交 |

### 验证

- 227 个 PlayMode 测试全部通过,是在项目的副本里用命令行跑的。
- 在一台电脑上开两个 macOS 包,由脚本操作打了一场联网对战,一次走 Unity Relay,一次直连:座位、位置、命中、击毁、重生、比分和回到房间,两边都一致。
- 还没有人亲手联网玩过,也没有在两台电脑之间或者用网页版测过。
- 没有人实际试玩过,也没有人听过音效;所有玩法数值都是初始估计。
