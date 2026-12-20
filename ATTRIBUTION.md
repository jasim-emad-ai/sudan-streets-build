# Third-party assets and data

## 3D vehicle models - Kenney Car Kit 3.1

Files in `Assets/Resources/Models/` come from the Kenney Car Kit 3.1
(https://kenney.nl/assets/car-kit, obtained from
https://opengameart.org/content/car-kit).

Licence: CC0 1.0 Universal (public domain dedication)
https://creativecommons.org/publicdomain/zero/1.0/

The original `License.txt` from the kit is kept at
`Assets/Resources/Models/Kenney-CarKit-License.txt`. Crediting Kenney is not
required under CC0, but it is done here.

Models used: sedan, sedan-sports, suv, taxi, van, delivery, truck, truck-flat,
garbage-truck, wheel-default, wheel-truck.

## Font - Amiri

`Assets/Resources/Amiri-Regular.ttf` - Amiri, SIL Open Font License 1.1.
The licence text is at `Assets/Resources/Amiri-OFL.txt`.

## Khartoum landmarks

The oval banded glass tower with its crescent podium and roundabout, the riverside
institutional complex and the steel truss bridge are built as original procedural
geometry in this repository, modelled by hand from public drone footage of Khartoum
(a one minute city flyover). No third-party model, mesh or texture was used for them,
so no additional licence applies. The suspension bridge over the Nile is the same
original geometry as the rest of the road network.

## Base map

Road and building layout is derived from OpenStreetMap data, (c) OpenStreetMap
contributors, available under the Open Database License 1.0
(https://www.openstreetmap.org/copyright). The extracted data is stored in the
repository; the build makes no network requests at runtime.

## Hero car model

"Muscle Car 3D Model" (FireGTO), by brightretro, from OpenGameArt
https://opengameart.org/content/muscle-car-3d-model
Licensed under Creative Commons Attribution 3.0 (CC-BY 3.0).
https://creativecommons.org/licenses/by/3.0/
Changes: converted to Unity materials at runtime (paint, glass, chrome, lights,
rims, tyres), scaled to the game's car length and given a contact shadow.
The model itself is unmodified.
