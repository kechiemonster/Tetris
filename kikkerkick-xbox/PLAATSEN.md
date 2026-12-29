# Kikkerkick op de Xbox zetten

Deze map is de Windows-build. De spelbestanden zitten al in `kikkerkick-xbox/Web`. De GitHub-runner hoeft Node, Emscripten of RocketSim niet opnieuw te bouwen.

## Plaatsen

Het project staat in `kikkerkick-xbox/` op een branch vanaf `captain-frogu-xbox`.
De workflow staat in `.github/workflows/build-kikkerkick.yml`.

## Bouwen

1. Open GitHub → Actions → **Build Kikkerkick Xbox** → **Run workflow**.
2. Download het artifact `kikkerkick-xbox-x64` op de iPhone.
3. Daarin zitten het `.appx`-pakket, de map `Dependencies` en `Kikkerkick.cer`.

De workflow maakt per build een tijdelijk self-signed certificaat met onderwerp `CN=Kikkerkick`. Dat moet exact gelijk zijn aan de Publisher in `Package.appxmanifest`. Het wachtwoord wordt gemaskeerd en niet bewaard.

## Installeren via Device Portal

1. Zet de Xbox in Dev Mode, werk de console bij, en open Dev Home.
2. Zet Device Portal aan.
3. Open op de iPhone, op het eigen thuis-wifi, het adres dat de Xbox toont.
4. Installeer zo nodig eerst `Kikkerkick.cer`.
5. Upload het `.appx`-pakket plus alle bestanden uit `Dependencies`.
6. Zet het app-type eerst op **App**. Op Xbox One kan WebView2 de console laten herstarten als het type **Game** is. Werkt de app, en is er te weinig geheugen, probeer dan **Game** pas nadat de Xbox is bijgewerkt.
7. Start Kikkerkick vanuit Dev Home. Het eerste scherm kan meer dan tien seconden duren.

De Xbox moet WebView2 hebben. Dat zit in de Xbox-update van oktober 2023 of later.

## Besturing in de app

De app leest de controller zelf en geeft die door aan het spel. B is boost en sluit de app niet.

- RT gas, LT rem
- A springen, B boost, X powerslide of air roll
- LB en RB air roll
- Y balcamera, View opnieuw, Menu pauze

## Wat deze build niet opnieuw doet

`kikkerkick-xbox/Web` bevat de al gebouwde browsergame, inclusief `kikkersim.wasm`. Vervang die map alleen als het spel opnieuw is gebouwd. De bestandsnamen in `Kikkerkick.csproj` moeten dan mee veranderen.
