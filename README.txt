Sheaths 1.1.13 for the regular game
===================================
Sheaths for the Short Sword, Longsword, Dagger, Katana and Rapier. Slide the weapon in at the mouth, push it home, pull to draw.
Crafted on the crafting deck; the pages are in the crafting book.

- Sheaths.dll goes in Mods of the game AND of the server. Everybody who joins that server needs it.
- On a server without it there are no sheaths.
- From the server console: spawn <player> shortswordsheath (or longswordsheath, daggersheath, katanasheath, rapiersheath).
- Large Sword and Custom Katana sheaths are inside too, and appear by themselves in a game that has those two swords.
- The numbers in sheaths.bin are in saves: never change them. Without the mod, sheaths in a world cannot be loaded.

Build: compile *.cs with refs.rsp and sheaths.bin as the resource "sheaths" (test/cc.sh).
The test folder holds what packs the models and tests the mod in a small Unity 2020.3.23f1 project, without the game.

Version 1.1.0
- In the side slot of a bag a sheath leans forward over the shoulder, so the weapon can be drawn while the bag is worn.
- While a sheath is in a slot it helps: the tip only has to come near the mouth, and the last part is drawn home. Held in a hand it works by hand alone, as before.
- The katana sheath is turned around in slots.

Version 1.1.7
- Nobody can take the weapon out of a sheath that somebody else wears or holds, also not while it is part of the way in.
  A sheath that lies on the ground or hangs on a rack is open to anyone. Each player's own game does this, so everybody needs this version.

Version 1.1.8 (PC and server)
- The server itself now refuses it when somebody takes the weapon out of another player's sheath, so only the server needs this version for that.
  A player on an older version may see the weapon in hand for a moment before it goes back.

Version 1.1.9
- The Katana Sheath also takes a katana that was built from parts, not only the finished one.

Version 1.1.10
- The Longsword Sheath also helps while you hold it in your hand, the same way sheaths do in a slot. The others still work by hand alone.
- Sheaths have weight: they trail the hand a little, longer ones more, and more with a weapon inside. A second hand makes them lighter. The numbers are in SheathHeft.cs.
  On PC and Quest.

Version 1.1.11
- New: the Rapier Sheath, for the Rapier Blade. Dark leather, red leather bands and silver.
  Its numbers are in saves, never change them: sheath 41810, item 21701, picture 29478, page 29821.
- Eighteen blades of the mod Tales Untold go into the sheaths, in a game that has that mod.
  Short Sword Sheath: Falchion, Leaf, Flame, Saw, Seax, Barbed, Twin, Rune, Estoc, Elucidator. Longsword Sheath: Dark Repulser. Katana Sheath: Sabre.
  Dagger Sheath: Kris, Chisel, Swordbreaker, Stiletto, Ox-Tongue, Shiv.
  The list is in TalesUntoldBlades.cs: numbers only, nothing of that mod is copied.
- In the open half of the Longsword Sheath a blade no longer cuts.
- The server AND everybody who joins need this version, on PC and Quest.

Version 1.1.13 (PC and server)
- Medallions and their nails no longer push the sheath away: not when you hold one to it, not while you hammer, not when it is on.
- Players and servers on 1.1.12 can still play together with this one. Best to have it on both.

Version 1.1.12
- Every sheath has two places for bag medallions, one on each face just under the mouth: the bag's own kind of slot, so whatever goes on a bag there goes on here.
  Hold the sheath in one hand and the medallion to it with the other, let go of the medallion, and hammer its two nails in.
- With a medallion on, a sheath cannot be taken apart on the crafting deck. Sheaths from older versions get the places too.
- The numbers of the places (31454 and 31455) are in saves, never change them. See SheathCharms.cs.
- The server AND everybody who joins need this version, on PC and Quest.
