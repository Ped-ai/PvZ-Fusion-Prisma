# Prisma: mod para Plants vs. Zombies Fusion 4.3

Plantas, fusiones, zombis, un jefe y un modo de juego nuevos. Los textos del mod están en español.

<img src="arte/skin1.png" height="150" alt="Muralla Eterna"> <img src="arte/carta7790.png" height="150" alt="Coloso Colgante de Obsidiana"> <img src="arte/carta7791.png" height="150" alt="Zombi de Garras de Fuego">

## Descargar

**[⬇ Descargar PrismaPea.dll (última versión)](../../releases/latest/download/PrismaPea.dll)**

También puedes ver [todas las versiones](../../releases). El archivo solo no basta: sigue los pasos de [Instalar](#instalar).

**¿Juegas a la 4.2?** Usa la [versión 1.18.1](../../releases/tag/v1.18.1): las nuevas solo sirven para la 4.3.

## Instalar

Necesitas **PvZ Fusion 4.3** para PC. El juego no viene incluido.

1. Haz una copia de la carpeta del juego y de tus partidas (`%USERPROFILE%\AppData\LocalLow\LanPiaoPiao`).
2. Instala el [runtime de .NET 6](https://dotnet.microsoft.com/download/dotnet/6.0) (x64).
3. Instala [MelonLoader 0.7.3](https://github.com/LavaGang/MelonLoader/releases/tag/v0.7.3) en la carpeta del juego.
4. Descarga [CustomizeLib.MelonLoader 4.3.0-ml.2](https://github.com/Hubtech280/CustomizeLib.Melonloader/releases/tag/v4.3.0-ml.2), descomprime el `.zip` y pon `CustomizeLib.MelonLoader.dll` en la carpeta `Mods`.
5. Descarga [`PrismaPea.dll`](../../releases/latest/download/PrismaPea.dll) y ponlo también en `Mods`.
6. Abre el juego. La primera vez tarda más.

Para quitarlo, borra `PrismaPea.dll` de `Mods`.

**Si el juego se cierra solo con la Muralla Eterna en el campo**, ábrelo con la variable de entorno `DOTNET_TieredCompilation=0`. En Linux con Proton hizo falta.

## Plantas

| Planta | Cómo se consigue | Qué hace |
|---|---|---|
| Lanzaguisantes Prisma | Carta, en la pestaña de plantas de mods (二创植物) | Dispara guisantes de fuego, hielo, ajo y hierro |
| Muralla Eterna | Supernuez Mecánica + Nuez Alta de Obsidiana | Recibe los golpes de las demás plantas; tiene 6 modificadores |
| Paraplanta Patapum | Paraplanta + Patatapum | Repele a los zombis con 600 de daño (más lejos sobre una Maceta Paraguas) y explota con 1800 al quedarse sin vida; con una Patata Trébol en su casilla vuelve a enterrarse |
| 9 variantes de paraplanta | Paraplanta Esmeralda + un ingrediente | Tormenta, Petaseta, Infernal, Glacial, Hipnótica, Solar, Coraza, Huracán y Cereza |

El almanaque del juego explica cada una.

## Zombis

- **Coloso Colgante de Obsidiana:** jefe con barra de vida. Sale en la última oleada de algunas rondas y niveles, y cada 25 oleadas en Purgatorio.
- **Zombi de Garras de Fuego:** sale cada 5 oleadas en Viaje y Purgatorio. Si se junta con uno de garras de hielo, se funden en uno de obsidiana.

## Modo Arcoíris

Nivel propio con plantas arcoíris, zombis grises, habilidades especiales y un jefe final.

## Compilar

Con el SDK de .NET 8 o posterior, y MelonLoader y CustomizeLib ya instalados y abiertos una vez en el juego:

```sh
dotnet build -c Release -p:GameDir="ruta/a/la/carpeta/del/juego"
```

## English

Fan mod for **PvZ Fusion 4.3** (in-game text is in Spanish). Back up your game and saves, then install the .NET 6 runtime, MelonLoader 0.7.3 and CustomizeLib.MelonLoader 4.3.0-ml.2 (links above). Put `PrismaPea.dll` from [Releases](../../releases/latest) into the `Mods` folder. For PvZ Fusion 4.2, use [version 1.18.1](../../releases/tag/v1.18.1).

## Créditos

- PvZ Fusion es de LanPiaoPiao y su equipo. Plants vs. Zombies es de PopCap / EA. Este mod es de un fan, gratuito y sin relación con ellos.
- Las imágenes de `arte/` están hechas a partir de gráficos del juego.
- Usa [MelonLoader](https://github.com/LavaGang/MelonLoader) y [CustomizeLib.MelonLoader](https://github.com/Hubtech280/CustomizeLib.Melonloader).
- Programado con ayuda de Claude Code.
