# Captain Frogu Homebrew-hub

Een tv-menu voor Xbox One Dev Mode, gemaakt voor Jasper.
Donkergroen, grote letters, helemaal met de controller te bedienen.

## Wat zit erin?

- **Mijn bibliotheek** – overzicht van homebrew-projecten, met favorieten
  die op de Xbox bewaard blijven. Met **Homebrew toevoegen** zet je je eigen
  GBA-homebrew, Xbox-homebrew of emulator in de lijst: titel typen (de Xbox
  toont het schermtoetsenbord), type kiezen, eventueel een korte notitie.
  Eigen items kun je favoriet maken en weer verwijderen; voorbeeld-items
  zijn niet verwijderbaar. Alles blijft bewaard na een herstart.
- **Controller tester** – zie live welke knoppen, sticks en triggers je
  indrukt. Handig om stick-drift te ontdekken.
- **Daily quest** – elke datum geeft dezelfde kikker-quest, met seed
  (`FROGU-JJJJMMDD`), zodat Dee en Jimmy dezelfde quest kunnen doen.
- **Installatie-hulp** – korte stappen om apps via je telefoon te installeren.

## Eerlijke grenzen

- Deze hub kan **andere Dev Mode-apps of ROMs niet zelf starten** en kan de
  **Xbox-opslag niet scannen**. Dat blokkeert de UWP-sandbox van de Xbox.
  Spellen open je via **Dev Home**; deze hub is je overzicht en gereedschap.
- In Dev Mode werken **geen retail games** en **geen mods of hacks** in
  retail games. Dev Mode is geen jailbreak.
- Er zitten geen ROMs of andermans plaatjes in dit project. Het kikkerlogo
  is zelfgemaakt. De logo-PNG's staan niet in de GitHub-repo:
  `tools/generate_assets.py` genereert ze in de cloudbuild, vóór MSBuild
  draait.
- In de bibliotheek staat vast **'Pokémon (eigen GBA-ROM)'** als tekstregel
  (type: GBA - eigen spel). Er zit geen ROM en geen Pokémon-plaatje of logo
  in dit project; de exacte versie kan Jasper later zelf toevoegen.
- **Eigen GBA-homebrew toevoegen** bewaart alleen de naam, het type, je
  notitie en favoriet in de hub. Het ROM-bestand zelf gaat in je
  emulator-app; starten doe je via **Dev Home → emulator → ROM**. De hub
  heeft geen uploadfunctie en kan geen bestanden van de Xbox lezen.

## Hoe bouwen zonder pc? (cloudbuild)

Jasper heeft geen pc, dus bouwt GitHub Actions de app in de cloud.
**Let op: dit project staat nog niet op GitHub.** Jasper moet eerst
toestemming geven voor een (private) GitHub-repo. Daarna:

1. Zet dit project in die repo (de map `captain-frogu-homebrew-hub` is de
   hoofdmap van de repo).
2. Ga in GitHub naar **Actions** → **Build Xbox Dev Mode app** →
   **Run workflow** (of push naar `main`).
3. Wacht tot de build groen is en download het artifact
   `captain-frogu-homebrew-hub-x64` op je iPhone.
4. In het artifact zitten het `.appx`-pakket, een map `Dependencies` en
   `CaptainFrogu.cer`.

De workflow maakt per build een tijdelijk self-signed certificaat met
onderwerp `CN=CaptainFrogu` (exact gelijk aan de Publisher in
`Package.appxmanifest`). Het wachtwoord wordt willekeurig gemaakt,
gemaskeerd in de logs en nergens bewaard.

## Installeren via je telefoon (Device Portal)

1. Zet je Xbox in Dev Mode en open **Dev Home**.
2. Zet in Dev Home de **Device Portal** aan en kies je eigen
   inloggegevens. Deel die met niemand.
3. Open op je iPhone, op je **eigen thuis-wifi**, het Device Portal-adres
   dat je Xbox toont. Controleer dat het IP-adres exact klopt voordat je
   een certificaatwaarschuwing wegklikt. Log nooit in op een ander netwerk.
4. Ga naar **My games and apps** en upload het `.appx`-pakket plus **alle**
   bestanden uit de map `Dependencies`. Vraagt de Xbox om een certificaat,
   installeer dan eerst `CaptainFrogu.cer` via Device Portal.
5. Wacht tot de Xbox bevestigt dat het pakket is geregistreerd.
   De hub verschijnt daarna in Dev Home.
6. Zet het app-type in Dev Home op **Game** als een spel meer geheugen
   nodig heeft (voor deze hub is dat niet nodig).

**Terug naar Retail Mode?** Haal dan het vinkje weg dat dev-apps
verwijdert, anders ben je je homebrew kwijt.

## Problemen?

- **Installatie mislukt:** meestal ontbreekt een bestand uit
  `Dependencies`, of je uploadde een pakket voor de verkeerde architectuur.
  Dit project bouwt alleen **x64**, dat is wat de Xbox One nodig heeft.
- **Build rood in GitHub Actions:** deel alleen de eerste rode foutregels.
  Deel nooit wachtwoorden of codes (het build-wachtwoord is toch al
  willekeurig en gemaskeerd).
- **Oude versie staat er nog:** verwijder de oude hub in Dev Home en
  installeer daarna opnieuw.

## Techniek

- Klassiek UWP-project (`Windows.UI.Xaml`, geen WinUI 3 / Windows App SDK),
  platform **x64**, minimum Windows-versie 10.0.17763.0 (geschikt voor
  Xbox One), gebouwd met MSBuild (niet `dotnet build`).
- Eén pagina met panelen (`MainPage.xaml`), controller-focus via XYFocus,
  gamepad-polling via `Windows.Gaming.Input`, favorieten en quest-status
  in `LocalSettings`.
- Xbox-muismodus staat uit (`RequiresPointerMode = WhenRequested`), zodat
  de controller menu's met XY-focus bedient. De app tekent tot de
  schermrand (`UseCoreWindow`); tekst en menu's blijven in de TV-veilige
  zone (48 px links/rechts, 27 px boven/onder).
- `preview.html` is alleen een statische telefoon-preview van het ontwerp,
  **niet** de Xbox-app zelf.
