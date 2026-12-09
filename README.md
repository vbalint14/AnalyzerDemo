# AnalyzerDemo

Kis, vegyes C#–Python projekt az Analyzer kézi és automatikus kipróbálásához.
A ParcelDesk rendeléseket, készletfoglalást, kedvezményeket és szállítást kezel.
A Python csomag a C# JSON-exportjából pénzügyi, termék- és készletriportot készít.

## Tartalom

- src/ParcelDesk: .NET 8 konzolprogram, külső NuGet-csomag nélkül.
- python/parcel_reports: Python 3.10+ riportoló, kizárólag standard könyvtárral.
- python/tests: automatizált ellenőrzések.
- data/example-orders.json: önállóan is használható bemeneti példa.
- .github/workflows: push, PR és branch-létrehozás/törlés továbbítása az Analyzernek.

A C# és Python források összesen 1195 fizikai sort tartalmaznak a tesztekkel,
megjegyzésekkel és üres sorokkal együtt. A generált fájlok ebbe nem számítanak.

## Helyi futtatás PowerShellből

    dotnet run --project src/ParcelDesk -- check
    dotnet run --project src/ParcelDesk -- demo
    dotnet run --project src/ParcelDesk -- show
    $env:PYTHONPATH = Join-Path $PWD "python"
    python -m parcel_reports .demo-output/orders.json --csv-dir .demo-output/reports
    python -m unittest discover -s python/tests -v

A C# program nélkül is kipróbálható a riport:

    python -m parcel_reports data/example-orders.json

A demó hat fiktív rendelést hoz létre; nincs adatbázis, hálózati hívás,
valós fizetés vagy személyes adat. A CSV-k és az export a .demo-output mappába kerülnek.

## GitHub és automatikus Analyzer-futtatás

1. Hozz létre egy saját, lehetőleg privát, üres GitHub repositoryt.
2. Commitold és pushold ennek a mappának a tartalmát a main branchre.
3. Jelentkezz be az Analyzerbe, és importáld a repositoryt.
4. A repository Actions secretjeihez add hozzá az ANALYZER_AUTOMATION_TOKEN értéket.
   Ennek a futó bírálói Analyzer reviewer/settings.local.json fájljában levő
   Automation.Token értékkel kell egyeznie; ide a mintarepositoryba ne másold be.
5. Regisztrálj és indíts Windows x64 self-hosted runnert ehhez a repositoryhoz.
6. Az Analyzer backendje az adott runner gépén, a localhost:5182 címen fusson.
7. Módosíts egy sort ebben a README-ben és pushold: automatikus futás indul.
8. PR-próbához ugyanebben a repositoryban hozz létre egy új branchet,
   módosíts egy forrásfájlt, majd nyiss PR-t a main felé.

A workflow-k nem fordítják vagy futtatják ezt a mintaprojektet:
csak a GitHub-eseményt továbbítják a helyi Analyzer API-nak.
Az első feltöltés önmagában még nem elég: importálás, secret és online runner is kell.

## Elemzési példák

A kód néhány tudatosan megtartott, megvizsgálható minőségi példát tartalmaz:
hosszabb szállításidíj-számítás, számliterálok, TODO-megjegyzések és egy üres catch
az opcionális preferenciák olvasásánál. A konkrét találatokat az Analyzerben
engedélyezett modulok és azok definíciói határozzák meg.

Próbamódosítás lehet a JsonStore üres catch blokkjának naplózása,
a Shipping metódus felbontása vagy a TODO-megjegyzések rendezése.
A szöveges README-változás új automatikus futást vált ki, de a kódmetrikákat
nem feltétlenül módosítja.
