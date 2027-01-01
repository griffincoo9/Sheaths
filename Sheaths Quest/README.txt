Sheaths 1.1.14 for the Quest game
=================================
The same sheaths as the PC mod, for A Township Tale on a Quest with LemonLoader.

To install:
1. The Quest game must be patched with LemonLoader (0.6.5.1). Patching can reset the game's settings and saved login.
2. Close the game. Copy Sheaths.dll to this folder on the headset:
   /sdcard/Android/data/com.Alta.ATownshipTale/files/MelonLoader/com.Alta.ATownshipTale/Mods/
3. Start the game. The log is Latest.log in the MelonLoader folder beside Mods. It should say "Sheaths: added Short Sword Sheath, ...".

- The server needs the PC mod (Sheaths.dll for the PC game). This file does not work on a PC, nor the PC file on a Quest.
- A Quest is never a server, so only the player's half is here.
- The numbers in sheaths.bin are in saves: never change them. They are the same as on the PC.

Build: bash build/build.sh <questdlls folder of ATT-Quest-Modding-dlls, unpacked from the zip>. build/Check.cs looks for anything the Quest game was built without.

Version 1.1.7
- Nobody can take the weapon out of a sheath that somebody else wears or holds, also not while it is part of the way in.
  A sheath that lies on the ground or hangs on a rack is open to anyone. Each player's own game does this, so everybody needs this version.

Version 1.1.9
- The Katana Sheath also takes a katana that was built from parts, not only the finished one.

Version 1.1.10
- The Longsword Sheath also helps while you hold it in your hand, the same way sheaths do in a slot. The others still work by hand alone.
- Sheaths have weight: they trail the hand a little, longer ones more, and more with a weapon inside. A second hand makes them lighter. The numbers are in SheathHeft.cs.

Version 1.1.11
- New: the Rapier Sheath, for the Rapier Blade. Dark leather, red leather bands and silver.
  Its numbers are in saves, never change them: sheath 41810, item 21701, picture 29478, page 29821.
- Eighteen blades of the mod Tales Untold go into the sheaths, in a game that has that mod.
  Short Sword Sheath: Falchion, Leaf, Flame, Saw, Seax, Barbed, Twin, Rune, Estoc, Elucidator. Longsword Sheath: Dark Repulser. Katana Sheath: Sabre.
  Dagger Sheath: Kris, Chisel, Swordbreaker, Stiletto, Ox-Tongue, Shiv.
  The list is in TalesUntoldBlades.cs: numbers only, nothing of that mod is copied.
- In the open half of the Longsword Sheath a blade no longer cuts.
- The server AND everybody who joins need this version, on PC and Quest.

Version 1.1.14
- The mod no longer listens in on every grab, which could keep hands from taking things.
  That nobody takes a weapon out of somebody else's sheath is now only up to the server.

Version 1.1.13
- Medallions and their nails no longer push the sheath away: not when you hold one to it, not while you hammer, not when it is on.

Version 1.1.12
- Every sheath has two places for bag medallions, one on each face just under the mouth: the bag's own kind of slot, so whatever goes on a bag there goes on here.
  Hold the sheath in one hand and the medallion to it with the other, let go of the medallion, and hammer its two nails in.
- With a medallion on, a sheath cannot be taken apart on the crafting deck. Sheaths from older versions get the places too.
- The numbers of the places (31454 and 31455) are in saves, never change them. See SheathCharms.cs.
- The server AND everybody who joins need this version, on PC and Quest.
