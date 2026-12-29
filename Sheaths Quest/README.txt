Sheaths 1.1.10 for the Quest game
=================================
The same sheaths as the PC mod, for A Township Tale on a Quest with LemonLoader.
Tried on a headset: it loads, the four sheaths are made and their crafting pages show. Not yet confirmed there: the sounds (new in 1.1.5) and crafting.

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
  Not yet tried on a headset.

Version 1.1.9
- The Katana Sheath also takes a katana that was built from parts, not only the finished one.
  Not yet tried on a headset.

Version 1.1.10
- The Longsword Sheath also helps while you hold it in your hand, the same way sheaths do in a slot. The others still work by hand alone.
- Sheaths have weight: they trail the hand a little, longer ones more, and more with a weapon inside. A second hand makes them lighter. The numbers are in SheathHeft.cs.
  Not yet tried on a headset.
