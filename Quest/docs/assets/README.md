# Launcher icons

The Quest/Android launcher icons are generated from `Tools/assets/avatar-grid.png`.
This bundled source keeps the original halftone dot-grid composition; the generator
fits the bust inside the rounded badge, applies relief and framing, and outputs all
Android densities. Pass `avatar-cleaned.png` explicitly only to rebuild the cleaned variant.

Regenerate them on the build machine with:

```sh
python3 Tools/make_launcher_icons.py
# Optional explicit source:
python3 Tools/make_launcher_icons.py /path/to/source-avatar.png
```

Generated resources:

| Density | Square icon | Round icon | Size |
| --- | --- | --- | --- |
| mdpi | `Assets/Plugins/Android/res/mipmap-mdpi/ic_launcher.png` | `Assets/Plugins/Android/res/mipmap-mdpi/ic_launcher_round.png` | 48×48 |
| hdpi | `Assets/Plugins/Android/res/mipmap-hdpi/ic_launcher.png` | `Assets/Plugins/Android/res/mipmap-hdpi/ic_launcher_round.png` | 72×72 |
| xhdpi | `Assets/Plugins/Android/res/mipmap-xhdpi/ic_launcher.png` | `Assets/Plugins/Android/res/mipmap-xhdpi/ic_launcher_round.png` | 96×96 |
| xxhdpi | `Assets/Plugins/Android/res/mipmap-xxhdpi/ic_launcher.png` | `Assets/Plugins/Android/res/mipmap-xxhdpi/ic_launcher_round.png` | 144×144 |
| xxxhdpi | `Assets/Plugins/Android/res/mipmap-xxxhdpi/ic_launcher.png` | `Assets/Plugins/Android/res/mipmap-xxxhdpi/ic_launcher_round.png` | 192×192 |

The 512×512 marketing copy is written to `docs/assets/pinchdrop-icon-512.png`.
