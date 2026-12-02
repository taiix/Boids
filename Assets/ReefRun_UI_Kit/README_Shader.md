# Reef Run painted UI shader

`Shaders/ReefRunUIPainted.shader` ("ReefRun/UI Painted") with `Scripts/ReefRunUIPaint.cs`.
Tested in Unity 6000.6.7f1 (uGUI 2.6.0). Built-in, URP and HDRP all draw UI unlit, so this shader works in each.

## What it does

All the effects are tuned to support the brushwork, not cover it.

| Effect | What you see |
|---|---|
| Bristle relief | Bristle grooves catch a top-left light, so strokes read as thick gouache, not a flat PNG |
| Wet edge | Pigment pools slightly darker just inside each painted edge |
| Paper grain | A dry-brush tile painted in Krita (`Textures/reefrun_grain.png`). It is locked to the element, so it moves with the element and never swims |
| Caustics | Sun ripples drift over the top of the panels. They come from a light net painted in Krita (`Textures/reefrun_caustic.png`), crossed with itself |
| Sheen | A broken sweep of light across hero buttons, and across any element on hover or select |
| Pulse | A slow heartbeat for shark and danger elements: the painted rim warms and a soft halo breathes into the sprite's transparent margin |
| Disabled | The paint turns chalky and grey |

## Setup (about 2 minutes)

1. Copy the `ReefRun_UI_Kit` folder into `Assets/`. Copy `Unity/ReefRunUISpriteImporter.cs` into an `Editor` folder.
2. The kit already ships `ReefRun_UI_Kit/Resources/ReefRunUIPainted.mat`. If it goes missing, run **Tools > Reef Run > Create Painted UI Material** to rebuild it.
3. On any Image that uses a kit sprite: **Add Component > UI > Effects > Reef Run Paint**, then pick a **Look**.

| Look | Use on |
|---|---|
| Panel | HUD panels (also gets caustics) |
| Card | Lobby and results cards (caustics) |
| Button | dark buttons, chips |
| HeroButton | READY UP, ability ready (constant sheen) |
| Key | keycaps |
| Tag | job and amber tags |
| Bar | health pips, hunger and progress bars |
| Badge | round badges and pins |
| Icon | icons, net ring, waterline |
| Danger | "shark can hear you", eaten badge, shark warnings (red pulse) |
| Custom | your own numbers |

Options on the component:
- **Sheen On Hover**: the sheen sweeps while the element is hovered or selected (menus, gamepad focus).
- **Follow Selectable**: the paint greys out when the Button or Toggle on the same object is not interactable.
- **Amber Pulse**: pulses job amber instead of shark red.

## Performance

- Elements with the same settings share one material, so a HUD batches into a handful of draw calls. Hover swaps to another shared material and back.
- Fragment cost is 13 sprite taps plus 1 grain tap. Caustics add 2 taps (Panel and Card only), and the pulse adds 4 (Danger only). The effect branches use per-material uniforms, so elements that don't use an effect skip it.
- Relief and wet edge always sample, even when set to 0. On low-end mobile, use UI/Default (or no Reef Run Paint component) on the biggest panels.
- Animation uses unscaled time (`_ReefRunUITime`), so caustics and the sheen keep moving in pause menus.

## Text

TextMeshPro keeps its own shader. Leave the text unpainted: crisp type on painted plates is the look.

## Preview

`preview/before_after.jpg` shows the same HUD rendered in Unity 6000.6.7f1 with UI/Default (top) and with this shader (bottom). `preview/motion.gif` shows the sheen, caustics and danger pulse.
