# Bridge throttle test

Loads the shipped `pluto-scr-tuned.dll` (SHA-256 `6d6c0843...0ed725`, unmodified), feeds it a synthetic command
stream and counts what it sends to StarCraft. Only for that exact DLL (fixed
function addresses). No StarCraft or Pluto files are needed; the stream is an
assumption, not recorded Pluto play.

    i686-w64-mingw32-gcc -O1 -Wl,--image-base,0x400000 -Wl,--disable-dynamicbase -o t.exe throttle_test.c -lm
    t.exe pluto-scr-tuned.dll 290 0.84 20000 1

Put a UTF-16 `bridge.ini` (`[pluto]`, `reaction_ms=`, `apm=`) next to the DLL. Arguments: DLL, orders
per minute wanted, selections per order, game frames, random seed.
