# ClipboardNarrator

A vágólapra másolt szöveg felolvasása Windows asztali beszédhangokkal. A konzolos és a nagybetűs WinForms felület ugyanazokat a beállításokat és szótárakat használja.

## Indítás

Windows x64-en a .NET 10 SDK-val futtasd a megoldás gyökeréből a `publish.bat` fájlt. Az `artifacts\win-x64` mappából indítható a `ClipboardNarrator.WinForms.exe` vagy a `ClipboardNarrator.Console.exe`. Tartsd együtt a mappa fájljait. A futtatáshoz elég a Windows és legalább egy Windows asztali felolvasóhang.

Az első indításkor válaszd ki a nyelvet és a beszédhangot, majd állítsd be a sebességet, a hangerőt és a felolvasási kapcsolókat. A beállítás mindkét felületre érvényes. Ha a vágólap-felolvasás be van kapcsolva, a program induláskor felolvassa a vágólapon lévő szöveget, majd figyeli a változásokat. Használat közben a felolvasás bármelyik felületről leállítható. Egyszerre egy felület futhat.

A WinForms felület 18 pontos alapbetűt, Windows rendszerszíneket és monitoronkénti DPI-skálázást használ. Tab és Shift+Tab segítségével válthatsz a vezérlők között.

## Helyi adatok

A felhasználó adatai a `%LOCALAPPDATA%\ClipboardNarrator` mappába kerülnek.

- A `speech-config.json` tartalmazza a beszédbeállításokat, a vágólap-felolvasás mentett állapotát és az egyéni kiejtési szabályokat.
- A `japanese-romaji-dictionary.json` a külső szótár alapértelmezett neve. A program ide másolja az importált JSON-t. Ha közvetlenül szerkeszted ezt a fájlt, használd a szótár újratöltését.

A külső szótár egy JSON-tömb. Egy bejegyzés például `{"Term":"itadakimasu","LanguagePrefix":"ja","IgnoreCase":true,"MatchWholeWord":true}`. A `LanguagePrefix` a megfelelő telepített hang nyelvkódjának kezdete. Az alkalmazásban megadott egyéni szabály elsőbbséget élvez az importált szótárral szemben.

Ha az új EXE-k mellé bemásolod a régi `speech-config.json` fájlt és a régi szótárat, első indításkor az alkalmazás felkínálja a korábbi beállításokat és átmásolja a szótárat a helyi adatmappába. A beállítási folyamat végén elmenti a választott értékeket.

## Projektek és publikálás

| Projekt | Feladat |
| --- | --- |
| `ClipboardNarrator.Core` | Vágólap-értesítések, szövegfeldolgozás, beszédszintézis, beállítások és szótárak |
| `ClipboardNarrator.Console` | Konzolos első beállítás és menü |
| `ClipboardNarrator.WinForms` | Nagybetűs Windows-felület, első beállítás és szótárszerkesztő |

A `publish.bat` önálló, ReadyToRun Windows x64 kiadást készít. A két EXE ugyanazt a futtatókörnyezetet, `ClipboardNarrator.Core.dll`-t és `System.Speech.dll`-t használja. A build kihagyja az alkalmazás által nem használt WinForms-tervező, adatkezelési, hálózati és egyéb futtatócsomag-összetevőket, valamint a debugger és a CLR memóriakiíró eszközeit. A lista a `Directory.Build.targets` fájlban található.

A két alkalmazás függőséglistáját az SDK a már leszűrt fájllistából állítja elő. A felolvasáshoz szükséges Windows COM és a WinForms működéséhez szükséges DLL-ek teljes tartalommal kerülnek a kiadásba.
