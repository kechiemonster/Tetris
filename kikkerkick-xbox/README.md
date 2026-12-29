# Kikkerkick voor Xbox One Dev Mode

Eigen 3D-autovoetbal in een klassieke UWP-host met WinUI 2 WebView2.
De voorbouwde browsergame staat in `Web/`, inclusief `kikkersim.wasm`.

## Bouwen

GitHub Actions-workflow **Build Kikkerkick Xbox** maakt een signed x64
sideload-`.appx`. Artifact: `kikkerkick-xbox-x64`.

Installatie via Device Portal staat in `PLAATSEN.md`. Zet het app-type
eerst op **App**: WebView2 kan de Xbox laten herstarten als het type
**Game** is.

## Licenties

De volledige teksten staan in `licenses/`:

- RocketSim van ZealanL, MIT
- Bullet Physics, zlib
- three.js, MIT (`licenses/threejs-MIT.txt`)
