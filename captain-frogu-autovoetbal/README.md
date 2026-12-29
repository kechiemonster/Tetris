# Captain Frogu Autovoetbal

Eigen 2D autovoetbal voor Xbox One Dev Mode, gemaakt voor Jasper.
Jij bent de groene kikker-auto links en scoort **rechts** in de roze
AI-goal. De AI verdedigt rechts en valt aan naar jouw groene goal links.
Alles is zelf gemaakt: geen assets, namen of plaatjes uit andere spellen.

## Besturing (controller)

| Actie | Knop |
|---|---|
| Rijden | Linker stick of D-pad |
| Springen | A |
| Boost | B of RB (boostmeter loopt leeg; pads op de vloer vullen bij) |
| Pauze | Menu |
| Wedstrijd herstarten | View |

Toetsenbord als reserve: pijltjes of A/D rijden, spatie springen,
Shift boost, P pauze, R herstarten.

Valt je controller weg tijdens het spelen, dan pauzeert het spel vanzelf.

## Mods (menu vóór de wedstrijd)

- **Zwaartekracht:** laag / normaal / hoog
- **Balgrootte:** klein / normaal / groot
- **Autosnelheid:** normaal / snel
- **AI:** makkelijk / normaal / moeilijk (snelheid, reactietijd en springen)
- **Wedstrijdlengte:** 1 / 2 / 3 minuten (standaard 2)

Na een goal komt er een aftrap met countdown. Staat het gelijk als de
tijd om is, dan volgt een **golden goal**: wie daarna scoort, wint.

## Daily seed

Op het startscherm staat de seed van vandaag (`FROGU-JJJJMMDD`). Die
bepaalt de posities van de boost-pads en de arena-accentkleur.
Dezelfde datum geeft dezelfde variant, dus Jasper, Dee en Jimmy kunnen
dezelfde variant spelen en scores vergelijken. Er is **geen** online
leaderboard; scores deel je gewoon zelf met elkaar.

## Eerlijke grenzen

- **Echt testen kan pas na de GitHub Actions-build** en installatie via
  Device Portal op je telefoon (zie hieronder). Dit project is lokaal
  geschreven en gecontroleerd op structuur, maar nog niet op een echte
  Xbox gedraaid.
- Itereren via cloudbuild is **langzamer** dan een browserversie: elke
  aanpassing betekent opnieuw bouwen in de cloud en opnieuw installeren.
  Daarom is dit spel bewust licht en simpel gehouden.
- `preview.html` is alleen een statische mock van het tv-scherm,
  **geen speelbare browserversie**.

## Hoe bouwen zonder pc? (cloudbuild)

Jasper heeft geen pc, dus bouwt GitHub Actions het spel in de cloud.
**Let op: dit project staat nog niet op GitHub.** Jasper moet eerst
toestemming geven voor een (private) GitHub-repo. Daarna:

1. Zet dit project in die repo (de map `captain-frogu-autovoetbal` is de
   hoofdmap van de repo).
2. Ga in GitHub naar **Actions** → **Build Xbox Dev Mode app** →
   **Run workflow** (of push naar `main`).
3. Download het artifact `captain-frogu-autovoetbal-x64` op je iPhone.
   Daarin zitten het `.appx`-pakket, een map `Dependencies` en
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
5. Zet het app-type in Dev Home op **Game** voor meer geheugen en GPU.
6. Start het spel vanuit Dev Home.

**Terug naar Retail Mode?** Haal dan het vinkje weg dat dev-apps
verwijdert, anders ben je je homebrew kwijt. In Dev Mode werken geen
retail games en geen mods of hacks in retail games.

## Problemen?

- **Installatie mislukt:** meestal ontbreekt een bestand uit
  `Dependencies`, of het pakket is niet x64. Dit project bouwt alleen
  **x64**, wat de Xbox One nodig heeft.
- **Build rood in GitHub Actions:** deel alleen de eerste rode foutregels,
  nooit wachtwoorden of codes.
- **Oude versie staat er nog:** verwijder de oude app in Dev Home en
  installeer daarna opnieuw.

## Techniek

- Klassiek UWP-project (`Windows.UI.Xaml`, geen WinUI 3 / Windows App SDK),
  platform **x64**, minimum Windows-versie 10.0.17763.0 (geschikt voor
  Xbox One), gebouwd met MSBuild (niet `dotnet build`).
- Eén pagina (`MainPage.xaml`): arena als XAML Canvas met shapes op
  logisch 1600x900, game-loop met `DispatcherTimer` (~16 ms),
  controller-polling via `Windows.Gaming.Input`, simpele physics
  (zwaartekracht, stuiteren, auto-bal botsing met schot-impuls).
- Logo's (kikker + bal) zijn zelfgemaakt, geen copyrighted beeld. De
  PNG's staan niet in de GitHub-repo: `tools/generate_assets.py` genereert
  ze in de cloudbuild, vóór MSBuild draait.
- Xbox-muismodus staat uit (`RequiresPointerMode = WhenRequested`), zodat
  de controller menu's met XY-focus bedient. De app tekent tot de
  schermrand (`UseCoreWindow`); score, tekst en menu's blijven in de
  TV-veilige zone (48 px links/rechts, 27 px boven/onder).

## Buildstand

- Run #3 (commit 7981c9d): de homebrew-hub bouwde groen, autovoetbal
  faalde. Oorzaak: `IsTabStop` op een Grid en `RootGrid.Focus(...)`
  bestaan niet in klassiek UWP (beide zijn Control-leden).
- Run #10 (commit b24ba51): beide jobs groen, artifacts
  `captain-frogu-homebrew-hub-x64` en `captain-frogu-autovoetbal-x64`.
