using PlutoArena;

int passed = 0;
void Check(string name, bool actual, bool expected)
{
    if (actual != expected) throw new Exception($"FAIL: {name}: got {actual}, expected {expected}");
    Console.WriteLine($"PASS: {name}");
    passed++;
}

// Verbatim OCR text from the two reproduced failures, after Pluto has left
// the completed match. No next game has been created; no player row is needed.
string[] observedEmptyLan = @"cat-oes | G ame | Cteat,e | Iit\e•. | Game | Game -w pe1 | Name•. | Map | Site% | Map | Game speed% | canoe \".Split(" | ");
Check("observed empty LAN, no next match", ArenaMenuText.IsLanGamesList(observedEmptyLan), true);
Check("readable empty LAN", ArenaMenuText.IsLanGamesList(new[] { "Games", "Create Game", "OK", "Cancel" }), true);
Check("populated LAN", ArenaMenuText.IsLanGamesList(new[] { "Games", "Held", "1 / 4", "Game Title:", "Map Size:", "Game Speed:" }), true);
Check("fragmented empty LAN labels", ArenaMenuText.IsLanGamesList(new[] { "G ame", "Map", "Game speed%" }), true);
Check("blank transition", ArenaMenuText.IsLanGamesList(Array.Empty<string>()), false);
Check("startup screen", ArenaMenuText.IsLanGamesList(new[] { "StarCraft", "Blizzard", "Copyright" }), false);
Check("main menu", ArenaMenuText.IsLanGamesList(new[] { "Single Player", "Multiplayer", "Options", "View Intro" }), false);
Check("registry", ArenaMenuText.IsLanGamesList(new[] { "Registry", "Player", "PlutoAi", "Held", "Oschloch", "New ID", "Delete" }), false);
Check("in-game victory dialog", ArenaMenuText.IsLanGamesList(new[] { "Congratulations!", "You are victorious!", "End Mission", "Continue Playing", "MENU" }), false);
Check("score screen with misleading player name", ArenaMenuText.IsLanGamesList(new[] { "Victory!", "Create Game", "Elapsed Time: 00:17", "Save Replay", "Watch Replay" }), false);
Check("map setup screen", ArenaMenuText.IsLanGamesList(new[] { "Create", "Suggested Players", "Tileset", "Map Name", "Game Speed" }), false);
Check("LAN behind network error", ArenaMenuText.IsLanGamesList(new[] { "Create Game", "A network error has occurred", "STORM_ERROR_NOT_IN_GAME" }), false);
Check("registry behind duplicate-name dialog", ArenaMenuText.IsLanGamesList(new[] { "Game Title", "That name already exists!" }), false);
Check("only speed is insufficient", ArenaMenuText.IsLanGamesList(new[] { "Game speed%" }), false);
Check("only map is insufficient", ArenaMenuText.IsLanGamesList(new[] { "Map", "Name", "Cancel" }), false);

string[] registry = { "Registry", "Player", "PlutoAi", "Held", "Oschloch", "Delete", "0k", "Cancel" };
Check("Player was read even though old filter rejected it", ArenaMenuText.HasProfile(registry, "Player"), true);
Check("Held exists", ArenaMenuText.HasProfile(registry, "Held"), true);
Check("Oschloch exists", ArenaMenuText.HasProfile(registry, "Oschloch"), true);
Check("OCR inserted space", ArenaMenuText.HasProfile(new[] { "Pla Yer" }, "Player"), true);
Check("unknown name stays missing", ArenaMenuText.HasProfile(registry, "NewPlayer"), false);
Check("partial name is not an existing profile", ArenaMenuText.HasProfile(new[] { "Player Two" }, "Player"), false);
Check("blank desired profile is rejected", ArenaMenuText.HasProfile(registry, ""), false);
Console.WriteLine($"All {passed} regression cases passed.");
